using MonsterKitchen.Animation;
using MonsterKitchen.Effects;
using TMPro;
using UnityEngine;

namespace MonsterKitchen.Player
{
    /// <summary>
    /// 요리사의 겉모습: 플레이어 색(파랑/빨강), 네 방향에 맞는 걸음과 그림, 머리 위 이름표, 포털 이동 연출.
    /// </summary>
    public class PlayerVisual : MonoBehaviour
    {
        [SerializeField] PlayerController player;
        [SerializeField] PlayerTravel travel;
        [Tooltip("그림자, 몸, 이름표를 모두 담은 부모(포털 이동 때 통째로 작아진다)")]
        [SerializeField] Transform visualRoot;
        [SerializeField] Transform bodyRoot;
        [SerializeField] SpriteRenderer body;
        [Tooltip("플레이어 번호별 몸 스프라이트 (0=A 파랑, 1=B 빨강)")]
        [SerializeField] Sprite[] bodySprites;
        [SerializeField] TMP_Text nameLabel;

        readonly WalkCycle m_Walk = new();
        readonly MovementFacing m_Facing = new();
        DirectionalSpriteSet m_Directions;
        SpriteMotionRig m_Motion;
        int m_LastStep;
        float m_LabelLift;
        Vector3 m_LabelBase;
        bool m_LabelBaseSet;
        int m_AppliedIndex = -1;
        float m_Presence = 1f;

        public SpriteRenderer Body => body;
        public bool FacingLeft => m_Facing.Direction == FacingDirection.Left;
        public FacingDirection Facing => m_Facing.Direction;

        void LateUpdate()
        {
            if (player == null || !player.IsSpawned)
                return;

            int index = player.PlayerIndex.Value;
            if (index != m_AppliedIndex)
            {
                m_AppliedIndex = index;
                m_Directions = DirectionalSprites.Current != null ? DirectionalSprites.Current.Chef(index) : null;
                if (bodySprites != null && index < bodySprites.Length)
                    body.sprite = bodySprites[index];
                if (nameLabel != null)
                {
                    nameLabel.text = player.IsOwner ? $"{player.DisplayName} (나)" : player.DisplayName;
                    nameLabel.color = Palette.PlayerColor(index);
                }
            }

            UpdateWalk();
            UpdateTravel();
            UpdateLabel();
        }

        /// <summary>두 요리사가 붙어 있으면 B의 이름표를 조금 올려 겹치지 않게 한다.</summary>
        void UpdateLabel()
        {
            if (nameLabel == null)
                return;
            if (!m_LabelBaseSet)
            {
                m_LabelBase = nameLabel.transform.localPosition;
                m_LabelBaseSet = true;
            }
            bool crowded = false;
            if (player.PlayerIndex.Value == 1)
            {
                foreach (var other in PlayerController.All)
                {
                    if (other != player && Vector2.Distance(other.transform.position, player.transform.position) < 1.4f)
                        crowded = true;
                }
            }
            m_LabelLift = Mathf.MoveTowards(m_LabelLift, crowded ? 0.38f : 0f, Time.deltaTime * 3f);
            nameLabel.transform.localPosition = m_LabelBase + new Vector3(0f, m_LabelLift, 0f);
        }

        void UpdateWalk()
        {
            Vector2 velocity = player.Velocity;
            // 포털 이동 중에는 걷지 않는다(빙글 도는 연출만).
            bool traveling = travel != null && travel.IsTraveling.Value;
            if (!traveling) m_Facing.Update(velocity);
            if (m_Directions != null)
                m_Directions.Apply(body, m_Facing.Direction);
            else if (Mathf.Abs(velocity.x) > 0.05f && !traveling)
                body.flipX = velocity.x < 0f;
            if (m_Motion == null)
                m_Motion = SpriteMotionRig.Attach(body);
            // 멈추면 두 발을 땅에 붙이고 숨쉬는 자세로 돌아간다.
            var pose = m_Walk.Advance(traveling ? 0f : velocity.magnitude, Time.deltaTime, WalkStyle.Chef, Time.time,
                view: m_Directions != null ? m_Facing.View : WalkView.Side);
            m_Motion.RenderPose(pose);

            int step = Mathf.FloorToInt(m_Walk.Phase / Mathf.PI);
            if (step != m_LastStep && m_Walk.Weight > 0.6f && !traveling)
                FxSystem.Footstep(transform.position, velocity, 0.14f);
            m_LastStep = step;
        }

        void UpdateTravel()
        {
            if (travel == null || visualRoot == null)
                return;
            bool gone = travel.IsTraveling.Value;
            m_Presence = Mathf.MoveTowards(m_Presence, gone ? 0f : 1f, Time.deltaTime * (gone ? 2.8f : 3.6f));
            // 사라질 때는 빙글 돌며 작아지고, 나타날 때는 톡 튀어나온다.
            float scale = gone ? m_Presence * m_Presence : EaseOutBack(m_Presence);
            visualRoot.localScale = new Vector3(scale, scale, 1f);
            visualRoot.localRotation = Quaternion.Euler(0f, 0f, gone ? (1f - m_Presence) * 540f : 0f);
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
