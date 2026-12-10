using System;
using MonsterKitchen.Data;
using MonsterKitchen.Game;
using MonsterKitchen.Player;
using MonsterKitchen.UI;
using MonsterKitchen.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace MonsterKitchen.Defense
{
    /// <summary>
    /// 내 화면에서 배치 칸을 마우스로 고르고 소환/진화를 요청한다(방어 맵에 있을 때만).
    /// 단축키: 1=불, 2=물, 3=풀 소환(이미 있으면 같은 속성 키로 강화), R=회수, Esc=선택 해제.
    /// </summary>
    public class DefenseController : MonoBehaviour
    {
        public static PlacementSlot Selected { get; private set; }
        public static PlacementSlot Hovered { get; private set; }
        public static event Action SelectionChanged;

        [SerializeField] LayerMask slotMask = 1 << Layers.SlotIndex;

        Camera m_Camera;

        public static bool LocalPlayerInDefense
        {
            get
            {
                var local = PlayerController.Local;
                if (local == null)
                    return false;
                var travel = local.GetComponent<PlayerTravel>();
                return !travel.IsTraveling.Value && travel.CurrentMap.Value == MapId.Defense;
            }
        }

        void Awake()
        {
            m_Camera = Camera.main;
        }

        public static void Select(PlacementSlot slot)
        {
            if (Selected == slot)
                return;
            Selected = slot;
            SelectionChanged?.Invoke();
        }

        void Update()
        {
            var game = GameManager.Instance;
            bool active = game != null && game.CurrentPhase == GamePhase.Playing && LocalPlayerInDefense;
            if (!active)
            {
                Hovered = null;
                if (Selected != null)
                    Select(null);
                return;
            }

            var mouse = Mouse.current;
            bool pointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            Hovered = null;
            if (mouse != null && !pointerOverUI)
            {
                Vector2 world = m_Camera.ScreenToWorldPoint(mouse.position.ReadValue());
                var hit = Physics2D.OverlapPoint(world, slotMask);
                if (hit != null)
                    Hovered = hit.GetComponentInParent<PlacementSlot>();
                if (mouse.leftButton.wasPressedThisFrame)
                    Select(Hovered);
                if (mouse.rightButton.wasPressedThisFrame)
                    Select(null);
            }

            var keyboard = Keyboard.current;
            if (keyboard == null || PlayerInputReader.IsTyping)
                return;
            if (keyboard.digit1Key.wasPressedThisFrame) UseElement(Element.Fire);
            if (keyboard.digit2Key.wasPressedThisFrame) UseElement(Element.Water);
            if (keyboard.digit3Key.wasPressedThisFrame) UseElement(Element.Grass);
            if (keyboard.rKey.wasPressedThisFrame && Selected != null && !Selected.IsEmpty) RequestRecall();
        }

        /// <summary>선택한 칸이 비어 있으면 그 속성으로 소환, 같은 속성 몬스터가 있으면 한 단계 강화한다.</summary>
        public static void UseElement(Element element)
        {
            var slot = Selected;
            if (slot == null)
            {
                ToastPanel.PostError("먼저 배치 칸을 클릭해 주세요.");
                return;
            }
            if (slot.IsEmpty)
                RequestSummon(element);
            else if (slot.ElementType.Value == element)
                RequestUpgrade();
            else
                ToastPanel.PostError("이 칸에는 다른 속성 몬스터가 있어요.");
        }

        public static void RequestSummon(Element element)
        {
            if (Selected == null)
                return;
            if (TeamResources.Instance != null && TeamResources.Instance.CurrentStock[element] < GameDatabase.Current.balance.SummonCost)
            {
                ToastPanel.PostError($"{ElementChart.Name(element)} 음식이 부족해요! 주방에서 요리해 주세요.");
                return;
            }
            Selected.RequestSummonRpc(element);
        }

        public static void RequestRecall()
        {
            if (Selected != null && !Selected.IsEmpty)
                Selected.RequestRecallRpc();
        }

        public static void RequestUpgrade()
        {
            var slot = Selected;
            if (slot == null || slot.IsEmpty)
                return;
            if (slot.IsMaxLevel)
            {
                ToastPanel.PostError("이미 최고 레벨이에요.");
                return;
            }
            int cost = GameDatabase.Current.balance.CostToReach(slot.Level.Value + 1);
            if (TeamResources.Instance != null && TeamResources.Instance.CurrentStock[slot.ElementType.Value] < cost)
            {
                ToastPanel.PostError($"강화하려면 {ElementChart.Name(slot.ElementType.Value)} 음식 {cost}개가 필요해요.");
                return;
            }
            slot.RequestUpgradeRpc();
        }
    }
}
