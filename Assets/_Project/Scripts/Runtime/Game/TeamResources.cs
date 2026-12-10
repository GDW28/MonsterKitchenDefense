using System;
using MonsterKitchen.Data;
using Unity.Netcode;
using UnityEngine;

namespace MonsterKitchen.Game
{
    /// <summary>
    /// 두 플레이어가 공유하는 자원: 식당 체력과 음식 재고. 값은 호스트만 바꾸고 모두에게 동기화된다.
    /// </summary>
    public class TeamResources : NetworkBehaviour
    {
        public static TeamResources Instance { get; private set; }

        /// <summary>(이전 값, 새 값)</summary>
        public static event Action<int, int> RestaurantHpChanged;
        public static event Action<FoodStock, FoodStock> StockChanged;

        public readonly NetworkVariable<int> RestaurantHp = new(20);
        public readonly NetworkVariable<int> RestaurantMaxHp = new(20);
        public readonly NetworkVariable<FoodStock> Stock = new();

        public FoodStock CurrentStock => IsSpawned ? Stock.Value : default;

        void Awake()
        {
            Instance = this;
        }

        public override void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            RestaurantHp.OnValueChanged += OnHpChanged;
            Stock.OnValueChanged += OnStockChanged;
        }

        public override void OnNetworkDespawn()
        {
            RestaurantHp.OnValueChanged -= OnHpChanged;
            Stock.OnValueChanged -= OnStockChanged;
        }

        static void OnHpChanged(int previous, int current) => RestaurantHpChanged?.Invoke(previous, current);
        static void OnStockChanged(FoodStock previous, FoodStock current) => StockChanged?.Invoke(previous, current);

        // ---------------------------------------------------------------- 호스트 전용

        public void ServerReset(GameBalance balance)
        {
            RestaurantMaxHp.Value = balance.restaurantMaxHp;
            RestaurantHp.Value = balance.restaurantMaxHp;
            Stock.Value = new FoodStock(balance.startingFood.x, balance.startingFood.y, balance.startingFood.z);
        }

        public void ServerDamageRestaurant(int amount)
        {
            if (!IsServer || amount <= 0)
                return;
            RestaurantHp.Value = Mathf.Max(0, RestaurantHp.Value - amount);
        }

        public bool ServerTrySpend(Element element, int amount)
        {
            if (!IsServer)
                return false;
            var stock = Stock.Value;
            if (stock[element] < amount)
                return false;
            stock[element] -= amount;
            Stock.Value = stock;
            return true;
        }

        public void ServerAdd(Element element, int amount)
        {
            if (!IsServer || amount <= 0)
                return;
            var stock = Stock.Value;
            stock[element] += amount;
            Stock.Value = stock;
        }
    }
}
