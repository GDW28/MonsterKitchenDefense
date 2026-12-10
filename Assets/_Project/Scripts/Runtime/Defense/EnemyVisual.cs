using MonsterKitchen.Animation;
using MonsterKitchen.Data;
using MonsterKitchen.Effects;
using UnityEngine;

namespace MonsterKitchen.Defense
{
    /// <summary>
    /// 먹보몽의 겉모습: 종류/속성별 그림, 종류마다 다른 걸음걸이, 체력바, 속성 표시, 맞았을 때 반짝임, 감속/묶임 표시.
    /// 걸음은 SpriteMotionRig로 발·팔·몸통을 따로 움직인다(CharacterMotion.Walk).
    /// </summary>
    public class EnemyVisual : MonoBehaviour
    {
        [SerializeField] Enemy enemy;
        [SerializeField] Transform bodyRoot;
        [SerializeField] SpriteRenderer body;
        [SerializeField] Transform hpBarRoot;
        [SerializeField] SpriteRenderer hpFill;
        [SerializeField] SpriteRenderer elementBadge;
        [SerializeField] Sprite[] elementIcons = new Sprite[3];
        [SerializeField] SpriteRenderer vines;
        [SerializeField] float hpBarWidth = 0.8f;

        Vector3 m_LastPosition;
        readonly WalkCycle m_Walk = new();
        readonly MovementFacing m_Facing = new(FacingDirection.Right);
        DirectionalSpriteSet m_Directions;
        Sprite m_BoundsSprite;
        SpriteMotionRig m_Motion;
        /// <summary>위치 변화로 잰 이동 속도(감속되면 발걸음도 느려진다)</summary>
        float m_ObservedSpeed;
        int m_LastStep;
        float m_HitTimer;
        float m_LastHp = -1f;
        int m_AppliedKind = -1;
        int m_AppliedElement = -1;
        float m_ElementPop;
        /// <summary>동굴에서 튀어나오는 연출 진행도(0→1). 1이면 연출 없음.</summary>
        float m_Emerge = 1f;
        bool m_FirstFrame;
        const float EmergeSeconds = 0.4f;
        public FacingDirection Facing => m_Facing.Direction;
        public SpriteRenderer Body => body;

        void OnEnable()
        {
            m_LastPosition = transform.position;
            m_LastHp = -1f;
            m_AppliedKind = m_AppliedElement = -1;
            // 무리가 같은 박자로 걷지 않게 걸음 시작을 섞는다.
            m_Walk.Reset(Random.value * Mathf.PI * 2f);
            m_ObservedSpeed = 0f;
            m_Emerge = 1f;
            m_FirstFrame = true;
            Enemy.AnyFinished += OnFinished;
        }

        void OnDisable()
        {
            Enemy.AnyFinished -= OnFinished;
        }

        void OnFinished(Enemy who, Enemy.Fate fate)
        {
            if (who != enemy)
                return;
            var color = ElementChart.Color(enemy.ElementType.Value);
            if (fate == Enemy.Fate.Defeated)
            {
                FxSystem.Burst(transform.position + Vector3.up * 0.4f, color, 0.9f * Scale);
                FxSystem.Poof(transform.position + Vector3.up * 0.35f, 0.8f * Scale);
            }
            else
            {
                FxSystem.Poof(transform.position + Vector3.up * 0.3f, 0.6f);
            }
        }

        float Scale => enemy.Definition != null ? enemy.Definition.scale : 1f;

        void LateUpdate()
        {
            if (enemy == null || !enemy.IsSpawned)
                return;

            ApplyLook();
            if (m_FirstFrame)
                StartEmergeAtCave();
            // 맞았을 때 색(UpdateHp)을 먼저 정해야 움직이는 몸(UpdateMovement)에 같은 색이 칠해진다.
            UpdateHp();
            UpdateMovement();
            UpdateStatus();
        }

        void ApplyLook()
        {
            int kind = (int)enemy.Kind.Value;
            int element = (int)enemy.ElementType.Value;
            if (kind == m_AppliedKind && element == m_AppliedElement)
                return;
            bool elementChanged = m_AppliedElement >= 0 && element != m_AppliedElement;
            m_AppliedKind = kind;
            m_AppliedElement = element;
            m_Directions = DirectionalSprites.Current != null
                ? DirectionalSprites.Current.Enemy((EnemyKind)kind, (Element)element) : null;

            var definition = enemy.Definition;
            if (definition != null)
            {
                body.sprite = definition.SpriteFor((Element)element);
                transform.localScale = Vector3.one * definition.scale;
            }
            if (elementBadge != null && element < elementIcons.Length)
                elementBadge.sprite = elementIcons[element];
            if (elementChanged)
            {
                m_ElementPop = 1f;
                FxSystem.Burst(transform.position + Vector3.up * 0.8f * Scale, ElementChart.Color((Element)element), 1.3f * Scale);
            }
        }

        void UpdateMovement()
        {
            Vector3 position = transform.position;
            Vector3 delta = position - m_LastPosition;
            m_LastPosition = position;
            float speed = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
            bool rooted = (enemy.Status.Value & Enemy.StatusFlags.Rooted) != 0;

            if (!rooted && Time.deltaTime > 0f) m_Facing.Update((Vector2)delta / Time.deltaTime);
            if (m_Directions != null)
                m_Directions.Apply(body, m_Facing.Direction);
            else
                body.flipX = m_Facing.Direction == FacingDirection.Right;
            UpdateBodyBounds();

            // 순간이동(스폰 직후 등)처럼 너무 빠른 움직임은 걸음으로 치지 않는다.
            m_ObservedSpeed = speed > 18f ? 0f : Mathf.Lerp(m_ObservedSpeed, speed, 1f - Mathf.Exp(-14f * Time.deltaTime));
            var style = enemy.Kind.Value switch
            {
                EnemyKind.Rusher => WalkStyle.Rusher,
                EnemyKind.Tank => WalkStyle.Tank,
                EnemyKind.Boss => WalkStyle.Boss,
                _ => WalkStyle.Normal,
            };
            var pose = m_Walk.Advance(m_ObservedSpeed, Time.deltaTime, style, Time.time, rooted,
                m_Directions != null ? m_Facing.View : WalkView.Side);
            if (m_Motion == null)
                m_Motion = SpriteMotionRig.Attach(body);
            m_Motion.RenderPose(pose);

            // 발이 땅에 닿을 때마다 먼지(일반형은 작아서 생략)
            int step = Mathf.FloorToInt(m_Walk.Phase / Mathf.PI);
            if (step != m_LastStep && m_Walk.Weight > 0.6f && !rooted && style != WalkStyle.Normal)
                FxSystem.Footstep(transform.position, delta.normalized, style == WalkStyle.Boss ? 0.4f : style == WalkStyle.Tank ? 0.28f : 0.17f);
            m_LastStep = step;

            m_HitTimer = Mathf.Max(0f, m_HitTimer - Time.deltaTime);
            m_ElementPop = Mathf.Max(0f, m_ElementPop - Time.deltaTime * 3f);
            float punch = 1f + m_HitTimer * 0.9f + m_ElementPop * 0.25f;

            m_Emerge = Mathf.Min(1f, m_Emerge + Time.deltaTime / EmergeSeconds);
            bodyRoot.localScale = new Vector3(punch, 2f - punch, 1f) * EmergeScale(m_Emerge);
        }

        /// <summary>
        /// 동굴 입구(길의 시작점)에서 막 나온 적만 작게 시작해 튀어나오듯 커지고 먼지가 인다.
        /// 중간에 다시 들어온 플레이어 화면처럼 이미 길 위에 있던 적은 바로 보인다.
        /// </summary>
        void StartEmergeAtCave()
        {
            m_FirstFrame = false;
            var route = PathRoute.Main;
            if (route == null || ((Vector2)(transform.position - route.Start)).sqrMagnitude > 0.6f * 0.6f)
                return;
            m_Emerge = 0f;
            FxSystem.Poof(transform.position + Vector3.up * 0.3f, 0.55f * Scale);
        }

        /// <summary>0.35배에서 시작해 1을 살짝 넘었다가 돌아온다.</summary>
        static float EmergeScale(float t)
        {
            if (t >= 1f)
                return 1f;
            float back = 1f + 2.7f * Mathf.Pow(t - 1f, 3f) + 1.7f * Mathf.Pow(t - 1f, 2f);
            return Mathf.LerpUnclamped(0.35f, 1f, back);
        }

        void UpdateHp()
        {
            float hp = enemy.Hp.Value;
            if (m_LastHp >= 0f && hp < m_LastHp)
                m_HitTimer = 0.12f;
            m_LastHp = hp;

            var tint = m_HitTimer > 0f ? new Color(1f, 0.55f, 0.55f) : Color.white;
            if ((enemy.Status.Value & Enemy.StatusFlags.Slowed) != 0)
                tint *= new Color(0.7f, 0.85f, 1.2f);
            body.color = tint;

            float ratio = enemy.HpRatio;
            bool show = ratio < 0.999f || enemy.Kind.Value == EnemyKind.Boss;
            hpBarRoot.gameObject.SetActive(show);
            if (!show)
                return;
            hpFill.size = new Vector2(Mathf.Max(0.02f, hpBarWidth * ratio), hpFill.size.y);
            hpFill.transform.localPosition = new Vector3(-hpBarWidth * (1f - ratio) * 0.5f, 0f, 0f);
            hpFill.color = ratio > 0.5f ? Color.Lerp(HpMid, Palette.Good, (ratio - 0.5f) * 2f)
                : Color.Lerp(Palette.Bad, HpMid, ratio * 2f);
        }

        void UpdateBodyBounds()
        {
            if (body.sprite == null || body.sprite == m_BoundsSprite) return;
            m_BoundsSprite = body.sprite;
            // 돌격형처럼 방향에 따라 높이·폭이 달라져도 체력바와 묶임 표시가 몸에 맞게 따라간다.
            var bounds = body.sprite.bounds;
            hpBarRoot.localPosition = new Vector3(0f, bounds.max.y + 0.12f, 0f);
            if (vines != null)
                vines.transform.localScale = Vector3.one * Mathf.Max(0.8f, bounds.size.x);
        }

        static readonly Color HpMid = new(1f, 0.82f, 0.4f);

        void UpdateStatus()
        {
            if (vines == null)
                return;
            bool rooted = (enemy.Status.Value & Enemy.StatusFlags.Rooted) != 0;
            vines.enabled = rooted;
        }
    }
}
