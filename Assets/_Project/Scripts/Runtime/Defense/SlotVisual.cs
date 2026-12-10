using MonsterKitchen.Data;
using UnityEngine;

namespace MonsterKitchen.Defense
{
    /// <summary>
    /// 배치 칸 표시: 마우스를 올리면 밝아지고, 선택하면 빛나는 테두리와 사거리 원이 보인다.
    /// 몬스터 레벨은 칸 아래 별(1~5)로, 상점 카드에 마우스를 올리면 그 선택지의 사거리를 미리 보여 준다.
    /// </summary>
    public class SlotVisual : MonoBehaviour
    {
        /// <summary>상점 카드에 마우스를 올렸을 때 미리 볼 사거리(선택한 칸에 표시)</summary>
        public static bool PreviewActive { get; private set; }
        static float s_PreviewRange;
        static Element s_PreviewElement;

        public static void SetPreview(float range, Element element)
        {
            PreviewActive = true;
            s_PreviewRange = range;
            s_PreviewElement = element;
        }

        public static void ClearPreview() => PreviewActive = false;

        [SerializeField] PlacementSlot slot;
        [SerializeField] SpriteRenderer pad;
        [SerializeField] SpriteRenderer glow;
        [SerializeField] SpriteRenderer rangeRing;
        [Tooltip("레벨 표시 별(왼쪽부터 1~5)")]
        [SerializeField] SpriteRenderer[] levelPips = new SpriteRenderer[5];

        static readonly Color PipOn = new(1f, 0.82f, 0.25f, 1f);
        static readonly Color PipOff = new(1f, 1f, 1f, 0.28f);

        float m_Highlight;
        int m_LastLevel;
        float m_PipPop;

        void LateUpdate()
        {
            int level = slot.IsSpawned ? slot.Level.Value : 0;
            if (level != m_LastLevel)
            {
                // 몬스터가 회수되면 연기를 피운다.
                if (level == 0 && m_LastLevel > 0)
                    Effects.FxSystem.Poof(transform.position + Vector3.up * 0.4f, 0.9f);
                if (level > m_LastLevel)
                    m_PipPop = 1f;
                m_LastLevel = level;
            }
            UpdatePips(level);

            bool selected = DefenseController.Selected == slot;
            bool hovered = DefenseController.Hovered == slot;
            float target = selected ? 1f : hovered ? 0.55f : 0f;
            m_Highlight = Mathf.MoveTowards(m_Highlight, target, Time.deltaTime * 6f);

            float pulse = 0.85f + Mathf.Sin(Time.time * 5f) * 0.15f;
            glow.enabled = m_Highlight > 0.01f;
            glow.color = (selected ? Palette.Accent : Color.white).WithAlpha(m_Highlight * pulse);
            pad.color = Color.Lerp(Color.white, new Color(1.08f, 1.08f, 1f), m_Highlight);

            // fx_range 스프라이트는 지름 2유닛이므로 사거리(반지름)를 그대로 배율로 쓴다.
            float range = 0f;
            Color color = Color.white;
            if (selected && PreviewActive)
            {
                range = s_PreviewRange;
                color = ElementChart.Color(s_PreviewElement);
            }
            else if (selected && level > 0 && slot.CurrentAlly != null)
            {
                range = slot.CurrentRange;
                color = ElementChart.Color(slot.ElementType.Value);
            }
            rangeRing.enabled = range > 0f;
            if (range > 0f)
            {
                rangeRing.transform.localScale = Vector3.one * range;
                rangeRing.color = color.WithAlpha(0.55f * pulse);
            }
        }

        void UpdatePips(int level)
        {
            m_PipPop = Mathf.MoveTowards(m_PipPop, 0f, Time.deltaTime * 3f);
            for (int i = 0; i < levelPips.Length; i++)
            {
                var pip = levelPips[i];
                if (pip == null)
                    continue;
                pip.enabled = level > 0;
                pip.color = i < level ? PipOn : PipOff;
                float pop = i == level - 1 ? 1f + Mathf.Sin(m_PipPop * Mathf.PI) * 0.8f : 1f;
                pip.transform.localScale = Vector3.one * 0.42f * pop;
            }
        }
    }
}
