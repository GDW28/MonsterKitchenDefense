using MonsterKitchen.Data;
using MonsterKitchen.Kitchen;
using MonsterKitchen.Player;
using MonsterKitchen.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.UI
{
    /// <summary>주방에서 내가 들고 있는 것과 지금 조작할 수 있는 시설을 알려 준다.</summary>
    public class HeldItemPanel : MonoBehaviour
    {
        [SerializeField] GameObject root;
        [SerializeField] Image icon;
        [SerializeField] TMP_Text label;
        [SerializeField] TMP_Text actionHint;

        ItemType m_Shown = (ItemType)255;
        KitchenStation m_ShownTarget;
        int m_ShownTargetState = -1;

        void Update()
        {
            var local = PlayerController.Local;
            bool visible = local != null && local.GetComponent<PlayerTravel>().CurrentMap.Value == MapId.Kitchen;
            if (root.activeSelf != visible)
                root.SetActive(visible);
            if (!visible)
                return;

            var carry = local.GetComponent<PlayerCarry>();
            var held = carry.Held.Value;
            if (held != m_Shown)
            {
                m_Shown = held;
                var catalog = GameDatabase.Current.items;
                icon.sprite = catalog.Icon(held);
                icon.enabled = held != ItemType.None;
                label.text = held == ItemType.None ? "들고 있는 것: 없음" : $"들고 있는 것: {ItemInfo.Name(held)}";
                label.color = held == ItemType.Burnt ? Palette.Bad : Palette.Cream;
            }

            var target = PlayerCarry.LocalTarget;
            int state = target == null ? -1 : ((int)target.Item.Value * 16 + (int)held) * 16 + target.Count.Value + (target.CanChop ? 1000 : 0);
            if (target != m_ShownTarget || state != m_ShownTargetState)
            {
                m_ShownTarget = target;
                m_ShownTargetState = state;
                actionHint.text = Hint(target, held);
            }
        }

        static string Hint(KitchenStation target, ItemType held)
        {
            if (target == null)
                return held == ItemType.None ? "재료 상자 앞에서 <b>Space</b>로 재료를 꺼내세요." : "시설 앞에서 <b>Space</b>로 내려놓으세요.";
            string name = KitchenStation.DisplayName(target.Type);
            if (target.CanChop && held == ItemType.None)
                return $"{name}: <b>E</b>를 누르고 있으면 손질 · <b>Space</b> 집기";
            string action = target.DescribeAction(held, out bool allowed);
            return allowed ? $"{name}: <b>Space</b> {action}" : $"{name}: <color=#FFB3A8>{action}</color>";
        }
    }
}
