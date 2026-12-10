using System;
using MonsterKitchen.Defense;
using MonsterKitchen.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.UI
{
    /// <summary>
    /// 방어 맵 오른쪽 아래 스킬 버튼(Q 응원하기, E 다 같이 힘내!)과 재사용 시간 표시.
    /// 버튼에 마우스를 올리면 위에 설명 풍선(효과, 쓰는 법, 재사용 시간, 지금 쓸 수 있는지)을 띄운다.
    /// </summary>
    public class SkillBar : MonoBehaviour
    {
        [Serializable]
        public class SkillButton
        {
            public SkillKind kind;
            public Button button;
            public Image cooldownFill;
            public TMP_Text cooldownText;
            public CanvasGroup group;
            public PointerHover hover;
        }

        [SerializeField] GameObject root;
        [SerializeField] SkillButton[] buttons = new SkillButton[2];

        [Header("설명 풍선")]
        [SerializeField] GameObject tooltip;
        [SerializeField] TMP_Text tooltipTitle;
        [SerializeField] TMP_Text tooltipBody;
        [SerializeField] TMP_Text tooltipFooter;

        static readonly string HintColor = "#" + ColorUtility.ToHtmlStringRGB(Palette.CreamDark * 0.82f);
        static readonly string KeyColor = "#" + ColorUtility.ToHtmlStringRGB(Palette.Accent);
        static readonly string ReadyColor = "#" + ColorUtility.ToHtmlStringRGB(Palette.Good);
        static readonly string WaitColor = "#" + ColorUtility.ToHtmlStringRGB(Palette.Bad);

        void Awake()
        {
            foreach (var entry in buttons)
            {
                var kind = entry.kind;
                entry.button.onClick.AddListener(() =>
                {
                    var local = PlayerController.Local;
                    if (local != null && local.TryGetComponent(out PlayerSkills skills))
                        skills.TryUse(kind);
                });
            }
        }

        void Update()
        {
            bool visible = DefenseController.LocalPlayerInDefense;
            if (root.activeSelf != visible)
                root.SetActive(visible);
            if (!visible)
                return;

            var local = PlayerController.Local;
            if (local == null || !local.TryGetComponent(out PlayerSkills skills) || !skills.IsSpawned)
            {
                tooltip.SetActive(false);
                return;
            }

            SkillButton hovered = null;
            foreach (var entry in buttons)
            {
                float wait = skills.SecondsUntilReady(entry.kind);
                float cooldown = Mathf.Max(0.01f, skills.Cooldown(entry.kind));
                bool ready = wait <= 0.05f;
                entry.cooldownFill.fillAmount = ready ? 0f : Mathf.Clamp01(wait / cooldown);
                entry.cooldownText.text = ready ? string.Empty : Mathf.CeilToInt(wait).ToString();
                bool needsTarget = NeedsTarget(entry.kind);
                entry.group.alpha = ready && !needsTarget ? 1f : 0.75f;
                float pulse = ready && !needsTarget ? 1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.03f : 1f;
                entry.button.transform.localScale = new Vector3(pulse, pulse, 1f);
                if (entry.hover != null && entry.hover.IsOver)
                    hovered = entry;
            }

            tooltip.SetActive(hovered != null);
            if (hovered != null)
                FillTooltip(hovered.kind, skills);
        }

        static bool NeedsTarget(SkillKind kind) =>
            kind == SkillKind.Focus && (DefenseController.Selected == null || DefenseController.Selected.IsEmpty);

        /// <summary>설명 풍선 내용. 숫자는 밸런스 값에서 바로 읽어서 밸런스를 바꿔도 설명이 맞게 유지된다.</summary>
        void FillTooltip(SkillKind kind, PlayerSkills skills)
        {
            var balance = Data.GameDatabase.Current.balance;
            if (kind == SkillKind.Focus)
            {
                tooltipTitle.text = $"<color={KeyColor}>Q</color>  응원하기";
                tooltipBody.text = $"선택한 칸의 몬스터 공격력이 {balance.focusSeconds:0.#}초 동안 {balance.focusDamageMultiplier:0.#}배가 돼요.\n"
                    + $"<color={HintColor}>몬스터가 있는 칸을 먼저 클릭한 뒤 쓰세요.</color>";
            }
            else
            {
                tooltipTitle.text = $"<color={KeyColor}>E</color>  다 같이 힘내!";
                tooltipBody.text = $"내 주변 몬스터들의 공격 속도가 {balance.rallySeconds:0.#}초 동안 {balance.rallyAttackSpeedBonus * 100f:0}% 빨라져요.\n"
                    + $"<color={HintColor}>몬스터 가까이 가서 쓰세요. 주변에 몬스터가 없으면 쓸 수 없어요.</color>";
            }

            float wait = skills.SecondsUntilReady(kind);
            string state = wait > 0.05f ? $"<color={WaitColor}>{Mathf.CeilToInt(wait)}초 뒤에 쓸 수 있어요</color>"
                : NeedsTarget(kind) ? $"<color={KeyColor}>응원할 칸을 먼저 골라 주세요</color>"
                : $"<color={ReadyColor}>지금 쓸 수 있어요</color>";
            tooltipFooter.text = $"재사용 {skills.Cooldown(kind):0.#}초 · 방어 맵에서만 · {state}";
        }
    }
}
