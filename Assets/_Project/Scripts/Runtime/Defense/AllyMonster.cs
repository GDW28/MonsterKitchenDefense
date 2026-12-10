using System;
using System.Collections.Generic;
using MonsterKitchen.Animation;
using MonsterKitchen.Data;
using MonsterKitchen.Game;
using Unity.Netcode;
using UnityEngine;

namespace MonsterKitchen.Defense
{
    /// <summary>
    /// 배치 칸에 소환된 아군 몬스터. 호스트가 사거리 안에서 식당에 가장 가까운 적을 골라 자동으로 공격한다.
    /// 레벨 1~5로 강화되고(레벨 3에서 진화), 플레이어 스킬로 잠시 강해질 수 있다.
    /// </summary>
    public class AllyMonster : NetworkBehaviour
    {
        [Flags]
        public enum BuffFlags : byte
        {
            None = 0,
            /// <summary>Q 응원하기: 공격력 증가</summary>
            Focus = 1 << 0,
            /// <summary>E 다 같이 힘내!: 공격 속도 증가</summary>
            Rally = 1 << 1,
        }

        public static readonly List<AllyMonster> Active = new();

        public readonly NetworkVariable<Element> ElementType = new();
        public readonly NetworkVariable<AllyTier> Tier = new(AllyTier.Basic);
        public readonly NetworkVariable<byte> Level = new(1);
        public readonly NetworkVariable<int> SlotIndex = new(-1);
        public readonly NetworkVariable<BuffFlags> Buffs = new();

        /// <summary>(공격 대상, 비행 시간, 준비 동작 시간) — 모든 PC에서 같은 공격 연출을 재생한다.</summary>
        public event Action<Enemy, float, float> Attacked;
        public event Action Evolved;
        /// <summary>진화가 아닌 강화(레벨 2, 4, 5)</summary>
        public event Action Upgraded;

        float m_Cooldown;
        float m_FocusUntil;
        float m_RallyUntil;

        public AllyDefinition Definition => GameDatabase.Current != null ? GameDatabase.Current.Ally(ElementType.Value, Tier.Value) : null;
        static GameBalance Balance => GameDatabase.Current.balance;

        /// <summary>레벨과 버프를 반영한 한 번 공격 피해(상성 전)</summary>
        public float CurrentDamage
        {
            get
            {
                var definition = Definition;
                if (definition == null)
                    return 0f;
                float damage = definition.damage * Balance.DamageAt(Level.Value);
                if ((Buffs.Value & BuffFlags.Focus) != 0)
                    damage *= Balance.focusDamageMultiplier;
                return damage;
            }
        }

        public float CurrentRange => Definition != null ? Definition.range * Balance.RangeAt(Level.Value) : 0f;

        public float CurrentInterval
        {
            get
            {
                var definition = Definition;
                if (definition == null)
                    return 1f;
                float interval = definition.attackInterval;
                if ((Buffs.Value & BuffFlags.Rally) != 0)
                    interval /= 1f + Balance.rallyAttackSpeedBonus;
                return interval;
            }
        }

        public void ServerInit(Element element, int slotIndex)
        {
            ElementType.Value = element;
            Level.Value = 1;
            Tier.Value = AllyTier.Basic;
            SlotIndex.Value = slotIndex;
            m_Cooldown = 0.4f;
        }

        public override void OnNetworkSpawn() => Active.Add(this);
        public override void OnNetworkDespawn() => Active.Remove(this);

        /// <summary>한 단계 강화한다. 레벨 3이 되면 진화형으로 바뀐다.</summary>
        public void ServerSetLevel(int level)
        {
            if (!IsServer)
                return;
            level = Mathf.Clamp(level, 1, GameBalance.MaxLevel);
            var previousTier = Tier.Value;
            Level.Value = (byte)level;
            Tier.Value = GameBalance.TierOf(level);
            m_Cooldown = Mathf.Min(m_Cooldown, 0.3f);
            if (Tier.Value != previousTier)
                EvolvedRpc();
            else
                UpgradedRpc();
        }

        // ---------------------------------------------------------------- 플레이어 스킬(호스트)

        public void ServerApplyFocus(float seconds)
        {
            m_FocusUntil = Mathf.Max(m_FocusUntil, Time.time + seconds);
            UpdateBuffFlags();
        }

        public void ServerApplyRally(float seconds)
        {
            m_RallyUntil = Mathf.Max(m_RallyUntil, Time.time + seconds);
            UpdateBuffFlags();
        }

        void UpdateBuffFlags()
        {
            var flags = BuffFlags.None;
            if (Time.time < m_FocusUntil)
                flags |= BuffFlags.Focus;
            if (Time.time < m_RallyUntil)
                flags |= BuffFlags.Rally;
            if (Buffs.Value != flags)
                Buffs.Value = flags;
        }

        void Update()
        {
            if (!IsServer || !IsSpawned)
                return;
            UpdateBuffFlags();
            var game = GameManager.Instance;
            if (game == null || game.CurrentPhase != GamePhase.Playing)
                return;

            m_Cooldown -= Time.deltaTime;
            if (m_Cooldown > 0f)
                return;

            var definition = Definition;
            if (definition == null)
                return;
            var target = FindTarget(CurrentRange);
            if (target == null)
            {
                m_Cooldown = 0.1f;
                return;
            }

            float distance = Vector2.Distance(AimPoint, target.transform.position);
            float flight = Mathf.Clamp(distance / definition.projectileSpeed, 0.06f, 0.6f);
            // 힘을 모으는 동작(windup) 뒤에 발사하므로, 피해도 투사체가 실제로 닿는 순간에 준다.
            float windup = CharacterMotion.WindupSeconds(definition.element, CurrentInterval);
            CombatSystem.ScheduleHit(definition, CurrentDamage, target, windup + flight);
            AttackRpc(target.NetworkObject, flight, windup);
            m_Cooldown = CurrentInterval;
        }

        Vector3 AimPoint => transform.position + Vector3.up * 0.35f;

        /// <summary>사거리 안의 적 중 길을 가장 많이 간(식당에 가장 가까운) 적</summary>
        Enemy FindTarget(float range)
        {
            Enemy best = null;
            float bestDistance = -1f;
            float rangeSq = range * range;
            Vector2 origin = transform.position;
            foreach (var enemy in Enemy.Active)
            {
                if (!enemy.IsAlive)
                    continue;
                if (((Vector2)enemy.transform.position - origin).sqrMagnitude > rangeSq)
                    continue;
                if (enemy.Distance > bestDistance)
                {
                    bestDistance = enemy.Distance;
                    best = enemy;
                }
            }
            return best;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void AttackRpc(NetworkObjectReference targetRef, float flight, float windup)
        {
            if (targetRef.TryGet(out var targetObject) && targetObject.TryGetComponent(out Enemy target))
                Attacked?.Invoke(target, flight, windup);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void EvolvedRpc() => Evolved?.Invoke();

        [Rpc(SendTo.ClientsAndHost)]
        void UpgradedRpc() => Upgraded?.Invoke();
    }
}
