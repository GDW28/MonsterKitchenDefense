using System.Collections.Generic;
using MonsterKitchen.Data;
using Unity.Netcode;
using UnityEngine;

namespace MonsterKitchen.Defense
{
    /// <summary>
    /// 아군 공격이 맞는 순간(투사체가 날아가는 시간 뒤)에 피해와 상성 배율, 감속/묶기를 적용한다. 호스트에서만 동작한다.
    /// </summary>
    public class CombatSystem : MonoBehaviour
    {
        struct PendingHit
        {
            public AllyDefinition Attacker;
            /// <summary>레벨·버프가 반영된 피해(상성 전)</summary>
            public float Damage;
            public Enemy Target;
            public Vector3 LastKnownPosition;
            public float ImpactTime;
        }

        static CombatSystem s_Instance;
        readonly List<PendingHit> m_Pending = new();
        readonly List<Enemy> m_Scratch = new();

        void Awake() => s_Instance = this;

        public static void ScheduleHit(AllyDefinition attacker, float damage, Enemy target, float delay)
        {
            if (s_Instance == null)
                return;
            s_Instance.m_Pending.Add(new PendingHit
            {
                Attacker = attacker,
                Damage = damage,
                Target = target,
                LastKnownPosition = target.transform.position,
                ImpactTime = Time.time + delay,
            });
        }

        public static void Clear()
        {
            if (s_Instance != null)
                s_Instance.m_Pending.Clear();
        }

        /// <summary>이 공격이 이 적에게 주는 피해(상성 포함)</summary>
        public static float DamageAgainst(AllyDefinition attacker, float damage, Enemy enemy)
            => damage * ElementChart.Multiplier(attacker.element, enemy.ElementType.Value);

        void Update()
        {
            var net = NetworkManager.Singleton;
            if (net == null || !net.IsServer)
            {
                m_Pending.Clear();
                return;
            }

            float now = Time.time;
            for (int i = m_Pending.Count - 1; i >= 0; i--)
            {
                var hit = m_Pending[i];
                if (hit.Target != null && hit.Target.IsAlive)
                    hit.LastKnownPosition = hit.Target.transform.position;
                if (now < hit.ImpactTime)
                {
                    m_Pending[i] = hit;
                    continue;
                }
                m_Pending.RemoveAt(i);
                Resolve(hit);
            }
        }

        void Resolve(PendingHit hit)
        {
            var attacker = hit.Attacker;
            Vector3 point = hit.LastKnownPosition;

            m_Scratch.Clear();
            if (attacker.style == AttackStyle.Splash && attacker.splashRadius > 0f)
                CollectInRadius(point, attacker.splashRadius, m_Scratch);
            else if (hit.Target != null && hit.Target.IsAlive)
                m_Scratch.Add(hit.Target);

            foreach (var enemy in m_Scratch)
            {
                if (attacker.slowSeconds > 0f)
                    enemy.ServerApplySlow(attacker.slowAmount, attacker.slowSeconds);
                enemy.ServerTakeDamage(DamageAgainst(attacker, hit.Damage, enemy));
            }

            if (attacker.rootSeconds > 0f)
            {
                m_Scratch.Clear();
                if (attacker.rootRadius > 0f)
                    CollectInRadius(point, attacker.rootRadius, m_Scratch);
                else if (hit.Target != null && hit.Target.IsAlive)
                    m_Scratch.Add(hit.Target);
                foreach (var enemy in m_Scratch)
                    enemy.ServerApplyRoot(attacker.rootSeconds);
            }
        }

        static void CollectInRadius(Vector3 point, float radius, List<Enemy> results)
        {
            float radiusSq = radius * radius;
            foreach (var enemy in Enemy.Active)
            {
                if (enemy.IsAlive && ((Vector2)(enemy.transform.position - point)).sqrMagnitude <= radiusSq)
                    results.Add(enemy);
            }
        }
    }
}
