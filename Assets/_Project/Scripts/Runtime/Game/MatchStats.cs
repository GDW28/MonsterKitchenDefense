using System;
using Unity.Netcode;

namespace MonsterKitchen.Game
{
    /// <summary>플레이어 한 명의 기록(게임 종료 화면에 표시)</summary>
    [Serializable]
    public struct PlayerRecord : INetworkSerializable, IEquatable<PlayerRecord>
    {
        public int Dishes;
        public int Summons;
        public int Evolves;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Dishes);
            serializer.SerializeValue(ref Summons);
            serializer.SerializeValue(ref Evolves);
        }

        public bool Equals(PlayerRecord other) => Dishes == other.Dishes && Summons == other.Summons && Evolves == other.Evolves;
        public override bool Equals(object obj) => obj is PlayerRecord other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Dishes, Summons, Evolves);
    }

    /// <summary>
    /// 처치한 적 수, 플레이 시간, 플레이어별 기록. 호스트가 집계해 두 플레이어에게 전달한다(기획서 7.3, 8.3).
    /// </summary>
    public class MatchStats : NetworkBehaviour
    {
        public static MatchStats Instance { get; private set; }

        public readonly NetworkVariable<int> EnemiesKilled = new();
        public readonly NetworkVariable<double> StartTime = new();
        public readonly NetworkVariable<double> EndTime = new();
        public readonly NetworkVariable<PlayerRecord> RecordA = new();
        public readonly NetworkVariable<PlayerRecord> RecordB = new();

        void Awake()
        {
            Instance = this;
        }

        public override void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            base.OnDestroy();
        }

        public PlayerRecord Record(int playerIndex) => playerIndex == 0 ? RecordA.Value : RecordB.Value;

        /// <summary>지금까지의 플레이 시간(초). 게임이 끝났으면 끝난 시점까지.</summary>
        public double PlaySeconds
        {
            get
            {
                if (!IsSpawned || StartTime.Value <= 0)
                    return 0;
                double end = EndTime.Value > 0 ? EndTime.Value : NetworkManager.ServerTime.Time;
                return Math.Max(0, end - StartTime.Value);
            }
        }

        // ---------------------------------------------------------------- 호스트 전용

        public void ServerBegin()
        {
            EnemiesKilled.Value = 0;
            RecordA.Value = default;
            RecordB.Value = default;
            StartTime.Value = NetworkManager.ServerTime.Time;
            EndTime.Value = 0;
        }

        public void ServerEnd()
        {
            if (EndTime.Value <= 0)
                EndTime.Value = NetworkManager.ServerTime.Time;
        }

        public void ServerAddKill()
        {
            if (IsServer)
                EnemiesKilled.Value++;
        }

        public void ServerAddDish(int playerIndex) => Modify(playerIndex, (ref PlayerRecord r) => r.Dishes++);
        public void ServerAddSummon(int playerIndex) => Modify(playerIndex, (ref PlayerRecord r) => r.Summons++);
        public void ServerAddEvolve(int playerIndex) => Modify(playerIndex, (ref PlayerRecord r) => r.Evolves++);

        delegate void RecordChange(ref PlayerRecord record);

        void Modify(int playerIndex, RecordChange change)
        {
            if (!IsServer)
                return;
            var variable = playerIndex == 0 ? RecordA : RecordB;
            var record = variable.Value;
            change(ref record);
            variable.Value = record;
        }
    }
}
