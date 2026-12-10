using System;
using MonsterKitchen.Data;
using MonsterKitchen.Kitchen;
using MonsterKitchen.Player;
using MonsterKitchen.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.UI
{
    /// <summary>
    /// 주방 맵 왼쪽 주문서: 세 가지 요리 만드는 법과 보상. 다음 웨이브에 유리한 요리는 "추천"으로 강조한다.
    /// </summary>
    public class KitchenOrderPanel : MonoBehaviour
    {
        [Serializable]
        public class RecipeRow
        {
            public Element element;
            public Image highlight;
            public GameObject recommendTag;
            public TMP_Text stepsText;
        }

        [SerializeField] GameObject root;
        [SerializeField] RecipeRow[] rows = new RecipeRow[3];
        [SerializeField] TMP_Text rushBanner;

        /// <summary>다음 웨이브에서 추천할 속성(웨이브 관리자가 정한다). null이면 추천 없음.</summary>
        public static Func<Element?> RecommendedElement { get; set; }

        bool m_StepsWritten;

        void Update()
        {
            var local = PlayerController.Local;
            bool visible = local != null && local.GetComponent<PlayerTravel>().CurrentMap.Value == MapId.Kitchen;
            if (root.activeSelf != visible)
                root.SetActive(visible);
            if (!visible)
                return;

            if (!m_StepsWritten && GameDatabase.Current != null)
                WriteSteps(GameDatabase.Current.balance);

            var recommended = RecommendedElement?.Invoke();
            foreach (var row in rows)
            {
                bool on = recommended.HasValue && recommended.Value == row.element;
                row.recommendTag.SetActive(on);
                float pulse = on ? 0.55f + Mathf.Sin(Time.unscaledTime * 4f) * 0.25f : 0f;
                row.highlight.color = ElementChart.Color(row.element).WithAlpha(pulse);
            }

            if (rushBanner != null)
                rushBanner.gameObject.SetActive(KitchenRules.RushActive);
        }

        void WriteSteps(GameBalance balance)
        {
            m_StepsWritten = true;
            foreach (var row in rows)
            {
                row.stepsText.text = row.element switch
                {
                    Element.Fire => $"고기 → 도마 손질 {balance.chopMeatSeconds:0.#}초 → 화로 {balance.grillSeconds:0.#}초",
                    Element.Water => $"생선 → 도마 손질 {balance.chopFishSeconds:0.#}초 → 냄비 {balance.potSeconds:0.#}초",
                    _ => $"채소 → 도마 손질 {balance.chopVegSeconds:0.#}초 → 접시에 {balance.saladVegCount}개",
                };
            }
        }
    }
}
