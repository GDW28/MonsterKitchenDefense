using MonsterKitchen.Data;
using MonsterKitchen.Defense;
using MonsterKitchen.Game;
using TMPro;
using UnityEngine;

namespace MonsterKitchen.UI
{
    /// <summary>
    /// 방어 맵 오른쪽 몬스터 상점: 선택한 배치 칸에 소환하거나(빈 칸) 진화시킨다(기본형).
    /// </summary>
    public class DefenseShopPanel : MonoBehaviour
    {
        [SerializeField] GameObject root;
        [SerializeField] TMP_Text slotTitle;
        [Tooltip("배치 칸을 고르기 전 안내(상성 설명)")]
        [SerializeField] TMP_Text guide;
        [SerializeField] TMP_Text hint;
        [SerializeField] ShopOptionCard[] cards = new ShopOptionCard[3];
        [Tooltip("속성 순서: 불, 물, 풀")]
        [SerializeField] Sprite[] elementIcons = new Sprite[3];

        PlacementSlot m_Shown;
        int m_ShownState = -1;
        FoodStock m_ShownStock;

        void Update()
        {
            bool visible = DefenseController.LocalPlayerInDefense;
            if (root.activeSelf != visible)
                root.SetActive(visible);
            if (!visible)
                return;

            var slot = DefenseController.Selected;
            int state = slot == null ? -1 : slot.Level.Value * 10 + (int)slot.ElementType.Value;
            var stock = TeamResources.Instance != null ? TeamResources.Instance.CurrentStock : default;
            if (slot == m_Shown && state == m_ShownState && stock.Equals(m_ShownStock))
                return;
            m_Shown = slot;
            m_ShownState = state;
            m_ShownStock = stock;
            Refresh(slot, stock);
        }

        void Refresh(PlacementSlot slot, FoodStock stock)
        {
            var database = GameDatabase.Current;
            var balance = database.balance;

            guide.gameObject.SetActive(slot == null);
            if (slot == null)
            {
                slotTitle.text = "배치 칸을 선택하세요";
                guide.text = "길 옆의 둥근 칸을 클릭하면\n몬스터를 소환할 수 있어요.\n\n"
                    + "<size=32><color=#FF6B3D>불</color> ▶ <color=#4CC25A>풀</color> ▶ <color=#3DA5FF>물</color> ▶ <color=#FF6B3D>불</color></size>\n"
                    + "화살표 방향으로 <b>2배</b> 피해!\n반대 방향은 절반이에요.\n\n"
                    + "단축키 <b>1</b> 불 · <b>2</b> 물 · <b>3</b> 풀\n(같은 속성 키로 강화, <b>R</b> 회수)";
                hint.text = "";
                foreach (var card in cards)
                    card.Hide();
                return;
            }

            if (slot.IsEmpty)
            {
                slotTitle.text = $"배치 칸 {slot.Index + 1}";
                hint.text = "소환할 몬스터를 고르세요. 카드에 마우스를 올리면 사거리가 보여요.";
                for (int i = 0; i < 3; i++)
                {
                    var element = (Element)i;
                    var ally = database.Ally(element, AllyTier.Basic);
                    bool affordable = stock[element] >= balance.SummonCost;
                    cards[i].Show(ally, $"{ally.displayName} 소환", balance.SummonCost, elementIcons[i], (i + 1).ToString(),
                        affordable, true, () => DefenseController.RequestSummon(element), ally.range * balance.RangeAt(1));
                }
                return;
            }

            var current = slot.CurrentAlly;
            int level = slot.Level.Value;
            var slotElement = slot.ElementType.Value;
            int key = (int)slotElement + 1;
            slotTitle.text = $"배치 칸 {slot.Index + 1} · Lv.{level} {current.displayName}";

            if (!slot.IsMaxLevel)
            {
                int next = level + 1;
                int cost = balance.CostToReach(next);
                bool affordable = stock[slotElement] >= cost;
                var nextForm = database.Ally(slotElement, GameBalance.TierOf(next));
                float nextRange = nextForm.range * balance.RangeAt(next);
                if (GameBalance.TierOf(next) != slot.Tier.Value)
                {
                    cards[0].Show(nextForm, $"{nextForm.displayName}으로 진화", cost, elementIcons[(int)slotElement], key.ToString(),
                        affordable, true, DefenseController.RequestUpgrade, nextRange, $"Lv.{next} · {nextForm.description}", next);
                }
                else
                {
                    float damageUp = balance.DamageAt(next) / Mathf.Max(0.01f, balance.DamageAt(level)) - 1f;
                    float rangeUp = balance.RangeAt(next) / Mathf.Max(0.01f, balance.RangeAt(level)) - 1f;
                    string body = $"공격력 +{Mathf.RoundToInt(damageUp * 100)}%" + (rangeUp > 0.001f ? $" · 사거리 +{Mathf.RoundToInt(rangeUp * 100)}%" : "");
                    string header = next == GameBalance.MaxLevel ? $"최대 강화 Lv.{next}" : $"강화 Lv.{next}";
                    cards[0].Show(nextForm, header, cost, elementIcons[(int)slotElement], key.ToString(), affordable, true,
                        DefenseController.RequestUpgrade, nextRange, body, next);
                }
                hint.text = $"같은 속성 음식으로 Lv.{GameBalance.MaxLevel}까지 강화할 수 있어요 (Lv.{GameBalance.EvolveLevel}에서 진화).";
            }
            else
            {
                cards[0].Show(current, $"Lv.{level} {current.displayName}", 0, elementIcons[(int)slotElement], null, true, false, null,
                    slot.CurrentRange, "최고 레벨이에요!", level);
                hint.text = "최고 레벨! 다음 웨이브 속성에 안 맞으면 회수하고 바꿔 보세요.";
            }
            // 다음 웨이브 속성에 맞춰 바꾸고 싶을 때(음식은 돌려받지 못한다)
            cards[1].ShowAction(current.SpriteAt(level), "회수하기", "칸을 비워요\n음식은 돌려받지 못해요", "무료", "R",
                Palette.Disabled, DefenseController.RequestRecall);
            cards[2].Hide();
        }
    }
}
