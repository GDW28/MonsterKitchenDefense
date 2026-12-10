using System;
using System.Collections;
using MonsterKitchen.Data;
using MonsterKitchen.Defense;
using MonsterKitchen.Kitchen;
using MonsterKitchen.Player;
using MonsterKitchen.UI;
using Unity.Netcode;
using UnityEngine;

namespace MonsterKitchen.Game
{
    public enum WaveState : byte
    {
        /// <summary>정비 시간: 다음 웨이브 속성이 공개되고 몬스터를 배치한다.</summary>
        Prep,
        /// <summary>적이 나오고 있거나 남아 있는 중</summary>
        Active,
    }

    public enum Announcement : byte
    {
        WaveStart,
        RushWarning,
        RushStart,
        BossStart,
        WaveCleared,
    }

    /// <summary>다음 웨이브 미리 보기(정비 시간에 공개)</summary>
    [Serializable]
    public struct WavePreview : INetworkSerializable, IEquatable<WavePreview>
    {
        public int Wave;
        public WaveType Type;
        public int Fire;
        public int Water;
        public int Grass;
        public bool HasBoss;

        public int this[Element element] => element switch
        {
            Element.Fire => Fire,
            Element.Water => Water,
            _ => Grass,
        };

        public int Total => Fire + Water + Grass + (HasBoss ? 1 : 0);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Wave);
            serializer.SerializeValue(ref Type);
            serializer.SerializeValue(ref Fire);
            serializer.SerializeValue(ref Water);
            serializer.SerializeValue(ref Grass);
            serializer.SerializeValue(ref HasBoss);
        }

        public bool Equals(WavePreview o) => Wave == o.Wave && Type == o.Type && Fire == o.Fire && Water == o.Water && Grass == o.Grass && HasBoss == o.HasBoss;
        public override bool Equals(object obj) => obj is WavePreview other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Wave, Type, Fire, Water, Grass, HasBoss);
    }

    /// <summary>
    /// 20웨이브 진행(기획서 5.3): 정비 시간 → 웨이브 → 정비 시간 … 호스트가 적을 내보내고 모두에게 상태를 동기화한다.
    /// </summary>
    [RequireComponent(typeof(GameManager))]
    public class WaveManager : NetworkBehaviour
    {
        public static WaveManager Instance { get; private set; }

        /// <summary>(종류, 웨이브 번호) — 모든 PC에서 화면 알림에 쓴다.</summary>
        public static event Action<Announcement, int> Announced;

        [SerializeField] WaveTable table;

        /// <summary>진행 중이거나 막 끝난 웨이브 번호(시작 전 0)</summary>
        public readonly NetworkVariable<int> CurrentWave = new();
        public readonly NetworkVariable<WaveState> State = new();
        /// <summary>정비 시간이 끝나는 서버 시각</summary>
        public readonly NetworkVariable<double> PrepEndTime = new();
        public readonly NetworkVariable<bool> IsRush = new();
        public readonly NetworkVariable<WavePreview> Next = new();
        public readonly NetworkVariable<int> EnemiesLeft = new();
        /// <summary>정비 시간을 건너뛰자고 누른 플레이어(비트: 0=A, 1=B)</summary>
        public readonly NetworkVariable<byte> SkipVotes = new();

        GameManager m_Game;
        Coroutine m_Spawning;
        int m_ToSpawn;

        public WaveTable Table => table;
        float CountScale => m_Game.Database.balance.enemyCountScale;
        public int TotalWaves => table != null ? table.Count : 20;

        public float PrepSecondsLeft => IsSpawned && State.Value == WaveState.Prep
            ? Mathf.Max(0f, (float)(PrepEndTime.Value - NetworkManager.ServerTime.Time)) : 0f;

        /// <summary>주문서에 추천할 요리 속성: 다음(또는 지금) 웨이브에서 가장 많은 적을 이기는 속성</summary>
        public Element? RecommendedElement
        {
            get
            {
                if (!IsSpawned || m_Game.CurrentPhase != GamePhase.Playing)
                    return null;
                var preview = Next.Value;
                if (preview.Total == 0)
                    return null;
                var most = Element.Fire;
                foreach (Element e in new[] { Element.Water, Element.Grass })
                {
                    if (preview[e] > preview[most])
                        most = e;
                }
                return ElementChart.CounterOf(most);
            }
        }

        void Awake()
        {
            Instance = this;
            m_Game = GetComponent<GameManager>();
        }

        public override void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            KitchenRules.IsRushActive = () => IsSpawned && IsRush.Value && State.Value == WaveState.Active;
            KitchenOrderPanel.RecommendedElement = () => RecommendedElement;
            if (IsServer)
            {
                GameManager.ServerGameStarting += ServerBeginGame;
                Enemy.AnyFinished += ServerOnEnemyFinished;
            }
        }

        public override void OnNetworkDespawn()
        {
            KitchenRules.IsRushActive = null;
            KitchenOrderPanel.RecommendedElement = null;
            GameManager.ServerGameStarting -= ServerBeginGame;
            Enemy.AnyFinished -= ServerOnEnemyFinished;
            StopSpawning();
        }

        // ---------------------------------------------------------------- 요청

        /// <summary>정비 시간 "바로 시작": 방에 있는 모든 플레이어가 누르면 정비 시간을 끝낸다.</summary>
        [Rpc(SendTo.Server)]
        public void RequestSkipPrepRpc(RpcParams rpcParams = default)
        {
            if (State.Value != WaveState.Prep || m_Game.CurrentPhase != GamePhase.Playing)
                return;
            var player = PlayerController.FindByClient(rpcParams.Receive.SenderClientId);
            if (player == null)
                return;
            SkipVotes.Value |= (byte)(1 << player.PlayerIndex.Value);
            byte everyone = 0;
            foreach (var p in PlayerController.All)
                everyone |= (byte)(1 << p.PlayerIndex.Value);
            if ((SkipVotes.Value & everyone) == everyone)
                PrepEndTime.Value = NetworkManager.ServerTime.Time;
        }

        // ---------------------------------------------------------------- 호스트

        void ServerBeginGame()
        {
            StopSpawning();
            CurrentWave.Value = 0;
            IsRush.Value = false;
            EnemiesLeft.Value = 0;
            ServerEnterPrep(m_Game.Database.balance.firstPrepSeconds);
        }

        void ServerEnterPrep(float seconds)
        {
            State.Value = WaveState.Prep;
            IsRush.Value = false;
            SkipVotes.Value = 0;
            PrepEndTime.Value = NetworkManager.ServerTime.Time + seconds;
            int nextNumber = CurrentWave.Value + 1;
            var next = table.Get(nextNumber);
            Next.Value = next == null ? default : new WavePreview
            {
                Wave = nextNumber,
                Type = next.type,
                Fire = next.CountOf(Element.Fire, CountScale),
                Water = next.CountOf(Element.Water, CountScale),
                Grass = next.CountOf(Element.Grass, CountScale),
                HasBoss = next.HasBoss,
            };
            // 러시 웨이브 한 웨이브 전(정비 시간)에 경보를 울린다(기획서 5.3).
            if (next != null && next.type == WaveType.Rush)
                AnnounceRpc(Announcement.RushWarning, nextNumber);
        }

        void Update()
        {
            if (!IsServer || !IsSpawned || m_Game.CurrentPhase != GamePhase.Playing)
                return;

            if (State.Value == WaveState.Prep)
            {
                if (NetworkManager.ServerTime.Time >= PrepEndTime.Value)
                    ServerStartWave();
                return;
            }

            // 다 나왔고 남은 적이 없으면 웨이브 끝
            if (m_Spawning == null && m_ToSpawn == 0 && Enemy.Active.Count == 0)
                ServerFinishWave();
        }

        void ServerStartWave()
        {
            int number = CurrentWave.Value + 1;
            var wave = table.Get(number);
            if (wave == null)
            {
                m_Game.ServerEndGame(true);
                return;
            }
            CurrentWave.Value = number;
            State.Value = WaveState.Active;
            IsRush.Value = wave.type == WaveType.Rush;
            m_ToSpawn = wave.EnemyCount(CountScale);
            EnemiesLeft.Value = m_ToSpawn;
            AnnounceRpc(wave.type switch
            {
                WaveType.Rush => Announcement.RushStart,
                WaveType.Boss => Announcement.BossStart,
                _ => Announcement.WaveStart,
            }, number);
            m_Spawning = StartCoroutine(SpawnWave(wave, number));
        }

        IEnumerator SpawnWave(WaveDefinition wave, int number)
        {
            // 모든 묶음을 시간 순서대로 섞어서 내보낸다.
            var schedule = new System.Collections.Generic.List<(float time, SpawnGroup group)>();
            foreach (var group in wave.groups)
            {
                int count = WaveDefinition.ScaledCount(group, CountScale);
                for (int i = 0; i < count; i++)
                    schedule.Add((group.startDelay + i * group.interval, group));
            }
            schedule.Sort((a, b) => a.time.CompareTo(b.time));

            float elapsed = 0f;
            foreach (var (time, group) in schedule)
            {
                while (elapsed < time)
                {
                    yield return null;
                    if (m_Game.CurrentPhase == GamePhase.Playing)
                        elapsed += Time.deltaTime;
                }
                if (m_Game.CurrentPhase != GamePhase.Playing)
                    break;
                DefenseDirector.Instance.ServerSpawnEnemy(group.kind, group.element, number);
                m_ToSpawn--;
            }
            m_ToSpawn = 0;
            m_Spawning = null;
        }

        void ServerFinishWave()
        {
            IsRush.Value = false;
            if (CurrentWave.Value >= table.Count)
            {
                // 마지막(보스) 웨이브까지 막아 내면 클리어(기획서 3.8)
                m_Game.ServerEndGame(true);
                return;
            }
            AnnounceRpc(Announcement.WaveCleared, CurrentWave.Value);
            ServerEnterPrep(m_Game.Database.balance.prepSeconds);
        }

        void ServerOnEnemyFinished(Enemy enemy, Enemy.Fate fate)
        {
            if (IsServer && State.Value == WaveState.Active)
                EnemiesLeft.Value = Mathf.Max(0, EnemiesLeft.Value - 1);
        }

        // ---------------------------------------------------------------- 개발/자동 테스트용

        /// <summary>개발용: 남은 적을 없애고 지정한 웨이브의 정비 시간으로 건너뛴다.</summary>
        public void ServerDebugJumpToWave(int wave, float prepSeconds)
        {
            if (!IsServer)
                return;
            StopSpawning();
            for (int i = Enemy.Active.Count - 1; i >= 0; i--)
                Enemy.Active[i].ServerRemoveSilently();
            CurrentWave.Value = Mathf.Clamp(wave - 1, 0, table.Count - 1);
            ServerEnterPrep(prepSeconds);
        }

        /// <summary>개발용: 지금 있는 적을 모두 쓰러뜨린다.</summary>
        public static void ServerDebugDefeatAll()
        {
            for (int i = Enemy.Active.Count - 1; i >= 0; i--)
                Enemy.Active[i].ServerTakeDamage(float.MaxValue);
        }

        void StopSpawning()
        {
            if (m_Spawning != null)
            {
                StopCoroutine(m_Spawning);
                m_Spawning = null;
            }
            m_ToSpawn = 0;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void AnnounceRpc(Announcement type, int wave)
        {
            GameLog.Info($"Announcement {type} wave={wave}");
            Announced?.Invoke(type, wave);
        }
    }
}
