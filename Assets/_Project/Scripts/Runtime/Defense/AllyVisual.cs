using System.Collections;
using MonsterKitchen.Animation;
using MonsterKitchen.Data;
using MonsterKitchen.Effects;
using UnityEngine;

namespace MonsterKitchen.Defense
{
    /// <summary>
    /// 아군 몬스터의 겉모습: 등장/진화 연출, 숨쉬는 움직임, 공격 동작(힘 모으기 → 발사)과 속성 투사체, 맞은 곳 효과와 상성 글자.
    /// 몸은 SpriteMotionRig로 팔·몸통을 따로 움직인다(CharacterMotion.Attack).
    /// </summary>
    public class AllyVisual : MonoBehaviour
    {
        [SerializeField] AllyMonster ally;
        [SerializeField] Transform bodyRoot;
        [SerializeField] SpriteRenderer body;
        [Tooltip("속성 순서: 불, 물, 풀")]
        [SerializeField] Sprite[] projectiles = new Sprite[3];
        [Tooltip("응원하기(공격력 증가) 중 발밑에 빛나는 원")]
        [SerializeField] SpriteRenderer focusAura;
        [Tooltip("다 같이 힘내!(공격 속도 증가) 중 도는 고리")]
        [SerializeField] SpriteRenderer rallyRing;

        /// <summary>(공격한 몬스터 정보, 발사 위치) — 효과음에 쓴다.</summary>
        public static event System.Action<AllyDefinition, Vector3> Fired;
        /// <summary>(공격한 몬스터 정보, 맞은 위치, 상성 배율)</summary>
        public static event System.Action<AllyDefinition, Vector3, float> Impacted;
        public static event System.Action<AllyMonster> Appeared;
        public static event System.Action<AllyMonster> EvolvedVisual;

        float m_Appear;
        SpriteMotionRig m_Motion;
        // 마지막 공격 동작(LateUpdate에서 자세를 계산한다)
        float m_AttackStart = -100f;
        float m_Windup;
        float m_AttackDuration;
        Vector2 m_Aim = Vector2.left;
        Element m_AttackElement;
        int m_AttackLevel;
        float m_EvolvePop;
        int m_AppliedLevel = -1;
        int m_AppliedElement = -1;

        void OnEnable()
        {
            m_Appear = 0f;
            m_AppliedLevel = m_AppliedElement = -1;
            m_AttackStart = -100f;
            Appeared?.Invoke(ally);
            ally.Attacked += OnAttacked;
            ally.Evolved += OnEvolved;
            ally.Upgraded += OnUpgraded;
        }

        void OnDisable()
        {
            StopAllCoroutines();
            ally.Attacked -= OnAttacked;
            ally.Evolved -= OnEvolved;
            ally.Upgraded -= OnUpgraded;
        }

        void OnAttacked(Enemy target, float flight, float windup)
        {
            var definition = ally.Definition;
            if (definition == null || target == null)
                return;
            m_AttackStart = Time.time;
            m_Windup = windup;
            m_AttackDuration = CharacterMotion.AttackDuration(ally.CurrentInterval, windup);
            m_Aim = (target.transform.position - transform.position).normalized;
            m_AttackElement = definition.element;
            m_AttackLevel = ally.Level.Value;
            FxSystem.Charge(definition.element, Muzzle(definition), windup, m_AttackLevel);
            StartCoroutine(ReleaseAttack(definition, target, target.transform.position + Vector3.up * 0.35f,
                flight, windup, m_AttackLevel, m_AttackStart));
        }

        Vector3 Muzzle(AllyDefinition definition)
            => transform.position + Vector3.up * (definition.tier == AllyTier.Evolved ? 0.75f : 0.55f);

        /// <summary>
        /// 힘을 모은 뒤(windup) 투사체를 쏜다. 호스트도 windup + flight 뒤에 피해를 주므로 맞는 순간이 맞아떨어진다.
        /// </summary>
        IEnumerator ReleaseAttack(AllyDefinition definition, Enemy target, Vector3 fallback, float flight,
            float windup, int level, float started)
        {
            yield return new WaitForSeconds(windup);
            var element = definition.element;
            Vector3 from = Muzzle(definition);
            // 화산몽은 높이 던지고, 풀 씨앗은 거의 곧게 날아간다.
            float arc = element == Element.Fire && definition.style == AttackStyle.Splash ? 0.6f : element == Element.Grass ? 0.08f : 0.19f;
            var sprite = projectiles[(int)element];
            float multiplier = target != null ? ElementChart.Multiplier(element, target.ElementType.Value) : 1f;
            var targetTransform = target != null && target.IsSpawned ? target.transform : null;
            // 프레임이 늦게 와도 도착 시각은 호스트 피해 시각에 맞춘다.
            float remainingFlight = Mathf.Max(0.02f, flight - Mathf.Max(0f, Time.time - started - windup));
            Fired?.Invoke(definition, from);
            FxSystem.Release(element, from, m_Aim, level);
            FxSystem.ShootElement(sprite, element, level, from, targetTransform, fallback, remainingFlight, arc, point =>
            {
                Impacted?.Invoke(definition, point, multiplier);
                FxSystem.ElementImpact(element, point, level, definition.style == AttackStyle.Splash ? definition.splashRadius : 0f,
                    definition.rootSeconds > 0f ? definition.rootRadius : 0f);

                // 상성을 바로 알 수 있도록 유리/불리할 때 글자를 띄운다.
                if (multiplier > 1f)
                    FxSystem.Text(point + Vector3.up * 0.6f, "2배!", Palette.Hex("FFD166"), 3.2f);
                else if (multiplier < 1f)
                    FxSystem.Text(point + Vector3.up * 0.6f, "0.5배", new Color(0.85f, 0.85f, 0.9f), 2.4f);
            });
        }

        void OnEvolved()
        {
            m_EvolvePop = 1f;
            EvolvedVisual?.Invoke(ally);
            var color = ElementChart.Color(ally.ElementType.Value);
            FxSystem.Burst(transform.position + Vector3.up * 0.6f, color, 1.6f);
            FxSystem.Ring(transform.position + Vector3.up * 0.3f, color, 1.4f);
            FxSystem.Text(transform.position + Vector3.up * 1.6f, "진화!", color, 3.6f, 1.1f);
        }

        void OnUpgraded()
        {
            m_EvolvePop = 0.6f;
            var color = ElementChart.Color(ally.ElementType.Value);
            FxSystem.Burst(transform.position + Vector3.up * 0.5f, color, 1.1f);
            FxSystem.Text(transform.position + Vector3.up * 1.5f, $"강화! Lv.{ally.Level.Value}", Palette.Hex("FFD166"), 3.2f, 1f);
            UpgradedVisual?.Invoke(ally);
        }

        public static event System.Action<AllyMonster> UpgradedVisual;

        void LateUpdate()
        {
            if (!ally.IsSpawned)
                return;

            // 강화할 때마다 모습이 바뀐다(레벨별 그림).
            int level = ally.Level.Value;
            int element = (int)ally.ElementType.Value;
            if (level != m_AppliedLevel || element != m_AppliedElement)
            {
                m_AppliedLevel = level;
                m_AppliedElement = element;
                var definition = ally.Definition;
                if (definition != null)
                    body.sprite = definition.SpriteAt(level);
            }

            float dt = Time.deltaTime;
            m_Appear = Mathf.MoveTowards(m_Appear, 1f, dt * 3.2f);
            m_EvolvePop = Mathf.MoveTowards(m_EvolvePop, 0f, dt * 2.2f);

            float appear = EaseOutBack(m_Appear);
            float pop = 1f + Mathf.Sin(m_EvolvePop * Mathf.PI) * 0.35f;

            var buffs = ally.Buffs.Value;
            bool focused = (buffs & AllyMonster.BuffFlags.Focus) != 0;
            bool rallied = (buffs & AllyMonster.BuffFlags.Rally) != 0;
            if (focusAura != null)
            {
                focusAura.enabled = focused;
                focusAura.color = new Color(1f, 0.45f, 0.2f, 0.45f + Mathf.Sin(Time.time * 8f) * 0.15f);
                focusAura.transform.localScale = Vector3.one * (1.25f + Mathf.Sin(Time.time * 8f) * 0.08f);
            }
            if (rallyRing != null)
            {
                rallyRing.enabled = rallied;
                float ringPulse = 1.05f + Mathf.Sin(Time.time * 6f) * 0.07f;
                rallyRing.transform.localScale = new Vector3(ringPulse, ringPulse * 0.62f, 1f);
            }
            float buffScale = focused ? 1.08f : 1f;

            bodyRoot.localScale = Vector3.one * (appear * pop * buffScale);
            // 아군 그림은 정면을 보므로 뒤집지 않고, 공격 방향은 팔·몸통 움직임(m_Aim)으로 보여 준다.
            body.flipX = false;
            if (m_Motion == null)
                m_Motion = SpriteMotionRig.Attach(body);
            m_Motion.RenderPose(CharacterMotion.Attack(m_AttackElement, m_AttackLevel, Time.time - m_AttackStart,
                m_Windup, m_AttackDuration, m_Aim, Time.time + transform.position.x));
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float x = t - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }
    }
}
