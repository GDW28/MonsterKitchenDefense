using System;
using System.Collections.Generic;
using MonsterKitchen.Data;
using MonsterKitchen.Game;
using MonsterKitchen.Player;
using Unity.Netcode;
using UnityEngine;

namespace MonsterKitchen.Kitchen
{
    public enum StationType : byte
    {
        Counter,
        Board,
        Grill,
        Pot,
        Plate,
        Delivery,
        Trash,
        BoxMeat,
        BoxFish,
        BoxVeg,
    }

    /// <summary>
    /// 주방 시설 하나(작업대, 도마, 화로, 냄비, 접시, 납품대, 쓰레기통, 재료 상자).
    /// 올려 둔 물건과 진행도는 호스트가 바꾸고 모두에게 동기화된다(기획서 8.3 조리대 상태).
    /// </summary>
    public class KitchenStation : NetworkBehaviour
    {
        public static readonly List<KitchenStation> All = new();

        /// <summary>(시설, 납품한 요리, 받은 음식 수) — 모든 PC에서 납품 연출에 쓴다.</summary>
        public static event Action<KitchenStation, ItemType, int> Delivered;

        [SerializeField] StationType type;
        [Tooltip("상호작용 판정 기준점(시설 윗면 가운데)")]
        [SerializeField] Vector2 interactOffset = new(0f, 0.32f);

        public readonly NetworkVariable<ItemType> Item = new();
        /// <summary>손질/조리 진행도 0~1. 요리가 다 된 뒤에는 타기까지의 진행도.</summary>
        public readonly NetworkVariable<float> Progress = new();
        /// <summary>접시에 담긴 손질한 채소 수</summary>
        public readonly NetworkVariable<byte> Count = new();

        readonly HashSet<PlayerCarry> m_Choppers = new();

        public StationType Type => type;
        public Vector3 InteractPoint => transform.position + (Vector3)interactOffset;
        public bool IsCooker => type is StationType.Grill or StationType.Pot;

        public bool IsCooking => IsCooker && ItemInfo.IsChopped(Item.Value);
        public bool IsOvercooking => IsCooker && ItemInfo.IsDish(Item.Value);

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        static GameBalance Balance => GameDatabase.Current.balance;

        public static ItemType BoxIngredient(StationType type) => type switch
        {
            StationType.BoxMeat => ItemType.RawMeat,
            StationType.BoxFish => ItemType.RawFish,
            StationType.BoxVeg => ItemType.RawVeg,
            _ => ItemType.None,
        };

        public static string DisplayName(StationType type) => type switch
        {
            StationType.Counter => "작업대",
            StationType.Board => "도마",
            StationType.Grill => "화로",
            StationType.Pot => "냄비",
            StationType.Plate => "접시",
            StationType.Delivery => "납품대",
            StationType.Trash => "쓰레기통",
            StationType.BoxMeat => "고기 상자",
            StationType.BoxFish => "생선 상자",
            StationType.BoxVeg => "채소 상자",
            _ => "시설",
        };

        // ---------------------------------------------------------------- 안내(모든 PC)

        /// <summary>
        /// 지금 Space를 누르면 무엇을 하게 되는지(화면 안내용). 할 수 없으면 allowed=false와 이유를 돌려준다.
        /// 실제 판정(<see cref="ServerInteract"/>)과 같은 규칙을 따른다.
        /// </summary>
        public string DescribeAction(ItemType held, out bool allowed)
        {
            var onTop = Item.Value;
            allowed = true;
            switch (type)
            {
                case StationType.BoxMeat:
                case StationType.BoxFish:
                case StationType.BoxVeg:
                    if (held == ItemType.None)
                        return $"{ItemInfo.Name(BoxIngredient(type))} 꺼내기";
                    allowed = false;
                    return "손이 비어 있어야 꺼낼 수 있어요";
                case StationType.Trash:
                    allowed = held != ItemType.None;
                    return allowed ? $"{ItemInfo.Name(held)} 버리기" : "버릴 것이 없어요";
                case StationType.Delivery:
                    allowed = ItemInfo.IsDish(held);
                    if (allowed)
                        return KitchenRules.RushActive ? "납품하기 (러시 보상 2배!)" : "납품하기";
                    return held == ItemType.Burnt ? "탄 음식은 쓰레기통에 버려요" : "완성한 요리만 납품할 수 있어요";
                case StationType.Board:
                    if (held == ItemType.None)
                    {
                        allowed = onTop != ItemType.None;
                        return allowed ? $"{ItemInfo.Name(onTop)} 집기" : "재료를 들고 오세요";
                    }
                    allowed = onTop == ItemType.None && ItemInfo.IsRaw(held);
                    return allowed ? "도마에 올리기" : onTop != ItemType.None ? "도마에 이미 재료가 있어요" : "손질할 재료만 올릴 수 있어요";
                case StationType.Grill:
                case StationType.Pot:
                {
                    var accepts = type == StationType.Grill ? ItemType.ChoppedMeat : ItemType.ChoppedFish;
                    if (held == ItemType.None)
                    {
                        allowed = onTop != ItemType.None;
                        if (!allowed)
                            return type == StationType.Grill ? "손질한 고기를 올려요" : "손질한 생선을 넣어요";
                        return IsCooking ? $"{ItemInfo.Name(onTop)} 꺼내기 (조리 취소)" : $"{ItemInfo.Name(onTop)} 꺼내기";
                    }
                    allowed = onTop == ItemType.None && held == accepts;
                    if (allowed)
                        return type == StationType.Grill ? "화로에 굽기" : "냄비에 끓이기";
                    return onTop != ItemType.None ? "이미 조리 중이에요" : type == StationType.Grill ? "화로에는 손질한 고기만" : "냄비에는 손질한 생선만";
                }
                case StationType.Plate:
                    if (held == ItemType.None)
                    {
                        allowed = onTop != ItemType.None;
                        return onTop == ItemType.Salad ? "샐러드 집기" : allowed ? "채소 다시 집기" : "손질한 채소를 담아요";
                    }
                    allowed = held == ItemType.ChoppedVeg && onTop != ItemType.Salad;
                    if (allowed)
                        return $"채소 담기 ({Count.Value + 1}/{Balance.saladVegCount})";
                    return onTop == ItemType.Salad ? "완성된 샐러드를 먼저 가져가세요" : "손질한 채소만 담을 수 있어요";
                default:
                    if (held == ItemType.None)
                    {
                        allowed = onTop != ItemType.None;
                        return allowed ? $"{ItemInfo.Name(onTop)} 집기" : "작업대가 비어 있어요";
                    }
                    allowed = onTop == ItemType.None;
                    return allowed ? "내려놓기" : "작업대에 이미 물건이 있어요";
            }
        }

        // ---------------------------------------------------------------- 호스트: Space 상호작용

        /// <summary>플레이어가 Space를 눌렀을 때. 할 수 없으면 이유를 돌려준다.</summary>
        public string ServerInteract(PlayerCarry carry)
        {
            var held = carry.Held.Value;
            var onTop = Item.Value;
            switch (type)
            {
                case StationType.BoxMeat:
                case StationType.BoxFish:
                case StationType.BoxVeg:
                    if (held != ItemType.None)
                        return "손이 비어 있어야 재료를 꺼낼 수 있어요.";
                    carry.ServerSetHeld(BoxIngredient(type));
                    return null;

                case StationType.Trash:
                    if (held == ItemType.None)
                        return "버릴 것이 없어요.";
                    carry.ServerSetHeld(ItemType.None);
                    return null;

                case StationType.Delivery:
                    return ServerDeliver(carry, held);

                case StationType.Board:
                    if (held == ItemType.None)
                        return TakeFromTop(carry, "도마가 비어 있어요.");
                    if (onTop != ItemType.None)
                        return "도마에 이미 재료가 있어요.";
                    if (!ItemInfo.IsRaw(held))
                        return "도마에는 손질할 재료만 올릴 수 있어요.";
                    Place(carry, held);
                    return null;

                case StationType.Grill:
                case StationType.Pot:
                {
                    var accepts = type == StationType.Grill ? ItemType.ChoppedMeat : ItemType.ChoppedFish;
                    if (held == ItemType.None)
                        return TakeFromTop(carry, type == StationType.Grill ? "화로가 비어 있어요." : "냄비가 비어 있어요.");
                    if (onTop != ItemType.None)
                        return "이미 조리 중이에요.";
                    if (held != accepts)
                        return type == StationType.Grill ? "화로에는 손질한 고기를 올려요." : "냄비에는 손질한 생선을 넣어요.";
                    Place(carry, held);
                    return null;
                }

                case StationType.Plate:
                    if (held == ItemType.None)
                    {
                        if (onTop == ItemType.Salad)
                        {
                            carry.ServerSetHeld(ItemType.Salad);
                            Item.Value = ItemType.None;
                            Count.Value = 0;
                            return null;
                        }
                        if (onTop == ItemType.ChoppedVeg && Count.Value > 0)
                        {
                            carry.ServerSetHeld(ItemType.ChoppedVeg);
                            Count.Value--;
                            if (Count.Value == 0)
                                Item.Value = ItemType.None;
                            return null;
                        }
                        return "접시가 비어 있어요.";
                    }
                    if (held != ItemType.ChoppedVeg)
                        return "접시에는 손질한 채소를 담아요.";
                    if (onTop == ItemType.Salad)
                        return "샐러드가 완성되어 있어요. 먼저 가져가세요.";
                    carry.ServerSetHeld(ItemType.None);
                    Count.Value++;
                    Item.Value = Count.Value >= Balance.saladVegCount ? ItemType.Salad : ItemType.ChoppedVeg;
                    return null;

                default: // 작업대
                    if (held == ItemType.None)
                        return TakeFromTop(carry, "작업대가 비어 있어요.");
                    if (onTop != ItemType.None)
                        return "작업대에 이미 물건이 있어요.";
                    Place(carry, held);
                    return null;
            }
        }

        void Place(PlayerCarry carry, ItemType item)
        {
            carry.ServerSetHeld(ItemType.None);
            Item.Value = item;
            Progress.Value = 0f;
        }

        string TakeFromTop(PlayerCarry carry, string emptyMessage)
        {
            var onTop = Item.Value;
            if (onTop == ItemType.None)
                return emptyMessage;
            carry.ServerSetHeld(onTop);
            Item.Value = ItemType.None;
            Progress.Value = 0f;
            return null;
        }

        string ServerDeliver(PlayerCarry carry, ItemType held)
        {
            if (held == ItemType.None)
                return "완성한 요리를 들고 와 주세요.";
            if (held == ItemType.Burnt)
                return "탄 음식은 납품할 수 없어요. 쓰레기통에 버려 주세요.";
            if (!ItemInfo.IsDish(held))
                return "완성된 요리만 납품할 수 있어요.";

            var game = GameManager.Instance;
            if (game == null || game.CurrentPhase != GamePhase.Playing)
                return "지금은 납품할 수 없어요.";

            int reward = Balance.deliveryReward * KitchenRules.DeliveryMultiplier;
            carry.ServerSetHeld(ItemType.None);
            TeamResources.Instance.ServerAdd(ItemInfo.DishElement(held), reward);
            MatchStats.Instance.ServerAddDish(carry.Player.PlayerIndex.Value);
            DeliveredRpc(held, reward);
            return null;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void DeliveredRpc(ItemType dish, int reward)
        {
            Delivered?.Invoke(this, dish, reward);
        }

        // ---------------------------------------------------------------- 호스트: 손질(E 누르고 있기)

        public bool CanChop => type == StationType.Board && ItemInfo.IsRaw(Item.Value);

        public void ServerSetChopping(PlayerCarry carry, bool chopping)
        {
            if (chopping)
                m_Choppers.Add(carry);
            else
                m_Choppers.Remove(carry);
        }

        // ---------------------------------------------------------------- 호스트: 시간 진행

        void Update()
        {
            if (!IsServer || !IsSpawned)
                return;
            var game = GameManager.Instance;
            if (game == null || game.CurrentPhase != GamePhase.Playing)
                return;

            float dt = Time.deltaTime;
            if (type == StationType.Board)
                UpdateChopping(dt);
            else if (IsCooker)
                UpdateCooking(dt);
        }

        void UpdateChopping(float dt)
        {
            if (m_Choppers.Count == 0)
                return;
            m_Choppers.RemoveWhere(c => c == null || !c.IsSpawned || !c.ServerCanReach(this) || c.ChopTarget != this);
            if (m_Choppers.Count == 0 || !CanChop)
                return;

            float seconds = Balance.ChopSeconds(Item.Value);
            float progress = Progress.Value + dt / seconds;
            if (progress >= 1f)
            {
                Item.Value = ItemInfo.Chopped(Item.Value);
                Progress.Value = 0f;
                m_Choppers.Clear();
                return;
            }
            Progress.Value = progress;
        }

        void UpdateCooking(float dt)
        {
            var item = Item.Value;
            if (ItemInfo.IsChopped(item))
            {
                float seconds = type == StationType.Grill ? Balance.grillSeconds : Balance.potSeconds;
                float progress = Progress.Value + dt / seconds;
                if (progress >= 1f)
                {
                    Item.Value = type == StationType.Grill ? ItemType.Skewer : ItemType.Soup;
                    Progress.Value = 0f;
                }
                else
                {
                    Progress.Value = progress;
                }
            }
            else if (ItemInfo.IsDish(item))
            {
                // 다 된 뒤 오래 두면 탄다(기획서 6.4).
                float progress = Progress.Value + dt / Balance.burnSeconds;
                if (progress >= 1f)
                {
                    Item.Value = ItemType.Burnt;
                    Progress.Value = 0f;
                }
                else
                {
                    Progress.Value = progress;
                }
            }
        }

        public void ServerClear()
        {
            Item.Value = ItemType.None;
            Progress.Value = 0f;
            Count.Value = 0;
            m_Choppers.Clear();
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f);
            Gizmos.DrawWireSphere(InteractPoint, 0.2f);
        }
    }
}
