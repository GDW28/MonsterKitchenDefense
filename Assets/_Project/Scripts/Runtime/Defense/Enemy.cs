using System;
using System.Collections.Generic;
using MonsterKitchen.Data;
using MonsterKitchen.Game;
using Unity.Netcode;
using UnityEngine;

namespace MonsterKitchen.Defense
{
    /// <summary>
    /// 적 먹보몽. 호스트가 생성·이동·피해 계산을 하고, 위치/체력/상태만 모두에게 동기화된다.
    /// </summary>
    public class Enemy : NetworkBehaviour
    {
        [Flags]
        public enum StatusFlags : byte
        {
            None = 0,
            Slowed = 1 << 0,
            Rooted = 1 << 1,
        }

        public enum Fate : byte
        {
            Defeated,
            ReachedRestaurant,
        }

        /// <summary>지금 살아 있는 적 전부(호스트/클라이언트 모두)</summary>
        public static readonly List<Enemy> Active = new();

        public static event Action<Enemy> AnySpawned;
        /// <summary>적이 사라질 때(쓰러짐 또는 식당 도착). 모든 PC에서 불린다.</summary>
        public static event Action<Enemy, Fate> AnyFinished;

        public readonly NetworkVariable<EnemyKind> Kind = new();
        public readonly NetworkVariable<Element> ElementType = new();
        public readonly NetworkVariable<float> Hp = new();
        public readonly NetworkVariable<float> MaxHp = new();
        public readonly NetworkVariable<StatusFlags> Status = new();

        EnemyDefinition m_Definition;
        PathRoute m_Route;
        float m_Distance;
        /// <summary>길 가운데에서 옆으로 비켜 걷는 거리(호스트만 씀). 위치는 NetworkTransform으로 모두에게 간다.</summary>
        float m_Lane;
        static int s_LaneCounter;
        float m_SlowUntil;
        float m_SlowAmount;
        float m_RootUntil;
        float m_ElementTimer;
        bool m_Finished;

        public EnemyDefinition Definition => m_Definition != null ? m_Definition
            : m_Definition = GameDatabase.Current != null ? GameDatabase.Current.Enemy(Kind.Value) : null;

        /// <summary>호스트에서만 의미 있음: 길을 따라 얼마나 왔는지</summary>
        public float Distance => m_Distance;
        public bool IsAlive => IsSpawned && !m_Finished && Hp.Value > 0f;
        public float HpRatio => MaxHp.Value > 0f ? Mathf.Clamp01(Hp.Value / MaxHp.Value) : 0f;

        /// <summary>Spawn 전에 호스트가 호출한다(네트워크 변수 초기값이 생성 메시지와 함께 전달된다).</summary>
        public void ServerInit(EnemyDefinition definition, Element element, float hp, PathRoute route)
        {
            m_Definition = definition;
            m_Route = route;
            m_Distance = 0f;
            // 큰 보스는 길 가운데로, 나머지는 나오는 순서대로 줄을 바꿔 걸어 한 줄로 겹치지 않게 한다.
            m_Lane = definition.kind == EnemyKind.Boss ? 0f : NextLane() * PathRoute.MaxLane;
            Kind.Value = definition.kind;
            ElementType.Value = element;
            MaxHp.Value = hp;
            Hp.Value = hp;
            Status.Value = StatusFlags.None;
            transform.position = route.Start;
        }

        public override void OnNetworkSpawn()
        {
            Active.Add(this);
            m_Finished = false;
            AnySpawned?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            Active.Remove(this);
        }

        void Update()
        {
            if (!IsServer || !IsSpawned || m_Finished || m_Route == null)
                return;
            var game = GameManager.Instance;
            if (game == null || game.CurrentPhase != GamePhase.Playing)
                return;

            float now = Time.time;
            UpdateStatus(now);
            UpdateElementCycle();

            if (now >= m_RootUntil)
            {
                float speed = Definition.speed * (now < m_SlowUntil ? 1f - m_SlowAmount : 1f);
                m_Distance += speed * Time.deltaTime;
                transform.position = m_Route.PositionAt(m_Distance, m_Lane);
                if (m_Distance >= m_Route.Length)
                    ReachRestaurant();
            }
        }

        /// <summary>
        /// -1~1 사이의 줄 번호. 황금비 수열이라 바로 앞뒤에 나온 적과 줄이 잘 겹치지 않고 고르게 퍼진다.
        /// </summary>
        static float NextLane()
        {
            s_LaneCounter = (s_LaneCounter + 1) % 100000;
            return Mathf.Repeat(s_LaneCounter * 0.618034f, 1f) * 2f - 1f;
        }

        void UpdateStatus(float now)
        {
            var flags = StatusFlags.None;
            if (now < m_SlowUntil)
                flags |= StatusFlags.Slowed;
            if (now < m_RootUntil)
                flags |= StatusFlags.Rooted;
            if (Status.Value != flags)
                Status.Value = flags;
        }

        void UpdateElementCycle()
        {
            float cycle = Definition.elementCycleSeconds;
            if (cycle <= 0f)
                return;
            m_ElementTimer += Time.deltaTime;
            if (m_ElementTimer >= cycle)
            {
                m_ElementTimer = 0f;
                ElementType.Value = (Element)(((int)ElementType.Value + 1) % ElementChart.Count);
            }
        }

        // ---------------------------------------------------------------- 호스트 전용

        /// <summary>상성 배율까지 계산된 피해를 받는다.</summary>
        public void ServerTakeDamage(float amount)
        {
            if (!IsServer || !IsAlive)
                return;
            Hp.Value = Mathf.Max(0f, Hp.Value - amount);
            if (Hp.Value <= 0f)
                Defeat();
        }

        public void ServerApplySlow(float amount, float seconds)
        {
            if (!IsAlive || seconds <= 0f)
                return;
            float resist = 1f - Definition.crowdControlResist;
            m_SlowAmount = Mathf.Max(Time.time < m_SlowUntil ? m_SlowAmount : 0f, amount * resist);
            m_SlowUntil = Mathf.Max(m_SlowUntil, Time.time + seconds);
        }

        public void ServerApplyRoot(float seconds)
        {
            if (!IsAlive || seconds <= 0f)
                return;
            float resist = 1f - Definition.crowdControlResist;
            m_RootUntil = Mathf.Max(m_RootUntil, Time.time + seconds * resist);
        }

        void Defeat()
        {
            m_Finished = true;
            if (MatchStats.Instance != null)
                MatchStats.Instance.ServerAddKill();
            FinishRpc(Fate.Defeated, transform.position);
            NetworkObject.Despawn();
        }

        void ReachRestaurant()
        {
            m_Finished = true;
            if (TeamResources.Instance != null)
                TeamResources.Instance.ServerDamageRestaurant(Definition.restaurantDamage);
            FinishRpc(Fate.ReachedRestaurant, transform.position);
            NetworkObject.Despawn();
        }

        /// <summary>호스트가 게임을 정리할 때(재시작 등) 조용히 없앤다.</summary>
        public void ServerRemoveSilently()
        {
            m_Finished = true;
            NetworkObject.Despawn();
        }

        [Rpc(SendTo.ClientsAndHost)]
        void FinishRpc(Fate fate, Vector3 position)
        {
            m_Finished = true;
            transform.position = position;
            AnyFinished?.Invoke(this, fate);
        }
    }
}
