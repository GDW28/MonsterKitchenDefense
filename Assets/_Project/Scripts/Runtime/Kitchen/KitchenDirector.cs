using MonsterKitchen.Player;
using Unity.Netcode;
using UnityEngine;

namespace MonsterKitchen.Kitchen
{
    /// <summary>호스트에서 새 게임을 시작할 때 주방(시설 위 물건, 손에 든 물건)을 비운다.</summary>
    public class KitchenDirector : MonoBehaviour
    {
        public static KitchenDirector Instance { get; private set; }

        void Awake()
        {
            Instance = this;
        }

        public void ServerResetAll()
        {
            var net = NetworkManager.Singleton;
            if (net == null || !net.IsServer)
                return;
            foreach (var station in KitchenStation.All)
            {
                if (station.IsSpawned)
                    station.ServerClear();
            }
            foreach (var player in PlayerController.All)
            {
                if (player.TryGetComponent(out PlayerCarry carry) && carry.IsSpawned)
                    carry.ServerSetHeld(ItemType.None);
            }
        }
    }
}
