using System;
using MonsterKitchen.Data;
using MonsterKitchen.Defense;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MonsterKitchen.UI
{
    /// <summary>몬스터 상점의 카드 한 장(소환 / 강화 / 회수 선택지). 마우스를 올리면 그 선택지의 사거리를 미리 보여 준다.</summary>
    public class ShopOptionCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] Button button;
        [SerializeField] Image background;
        [SerializeField] Image portrait;
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text description;
        [SerializeField] Image costIcon;
        [SerializeField] TMP_Text costText;
        [SerializeField] TMP_Text keyHint;
        [SerializeField] CanvasGroup group;

        Action m_OnClick;
        float m_PreviewRange;
        Element m_PreviewElement;
        bool m_Hovered;

        void Awake()
        {
            button.onClick.AddListener(() => m_OnClick?.Invoke());
        }

        void OnDisable()
        {
            if (m_Hovered)
                SlotVisual.ClearPreview();
            m_Hovered = false;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            m_Hovered = true;
            if (m_PreviewRange > 0f)
                SlotVisual.SetPreview(m_PreviewRange, m_PreviewElement);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            m_Hovered = false;
            SlotVisual.ClearPreview();
        }

        /// <param name="previewRange">마우스를 올렸을 때 보여 줄 사거리(0이면 표시 안 함)</param>
        /// <param name="body">설명(비우면 몬스터 설명)</param>
        /// <param name="portraitLevel">그림으로 보여 줄 레벨(0이면 그 모습의 첫 레벨) — 강화 후 모습을 미리 보여 준다</param>
        public void Show(AllyDefinition ally, string header, int cost, Sprite elementIcon, string key, bool affordable, bool interactable,
            Action onClick, float previewRange = 0f, string body = null, int portraitLevel = 0)
        {
            gameObject.SetActive(true);
            portrait.sprite = portraitLevel > 0 ? ally.SpriteAt(portraitLevel) : ally.sprite;
            portrait.preserveAspect = true;
            title.text = header;
            title.color = ElementChart.Color(ally.element) * 0.75f + Palette.Ink * 0.25f;
            description.text = body ?? ally.description;
            m_PreviewRange = previewRange;
            m_PreviewElement = ally.element;
            if (m_Hovered && previewRange > 0f)
                SlotVisual.SetPreview(previewRange, ally.element);
            costIcon.sprite = elementIcon;
            costIcon.gameObject.SetActive(cost > 0);
            costText.text = cost > 0 ? $"× {cost}" : "MAX";
            costText.color = affordable ? Palette.Ink : Palette.Bad;
            keyHint.text = key;
            keyHint.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(key));
            button.interactable = interactable;
            group.alpha = interactable && affordable ? 1f : 0.7f;
            background.color = Color.Lerp(Palette.Paper, ElementChart.Color(ally.element), 0.12f);
            m_OnClick = onClick;
        }

        /// <summary>몬스터가 아닌 행동(회수 등) 카드</summary>
        public void ShowAction(Sprite sprite, string header, string body, string costLabel, string key, Color tint, Action onClick)
        {
            gameObject.SetActive(true);
            portrait.sprite = sprite;
            portrait.preserveAspect = true;
            title.text = header;
            title.color = Palette.Ink;
            description.text = body;
            costIcon.gameObject.SetActive(false);
            m_PreviewRange = 0f;
            costText.text = costLabel;
            costText.color = Palette.InkSoft;
            keyHint.text = key;
            keyHint.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(key));
            button.interactable = true;
            group.alpha = 1f;
            background.color = Color.Lerp(Palette.Paper, tint, 0.12f);
            m_OnClick = onClick;
        }

        public void Hide()
        {
            gameObject.SetActive(false);
            m_OnClick = null;
        }
    }
}
