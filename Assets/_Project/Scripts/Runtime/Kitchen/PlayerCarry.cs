using System;
using MonsterKitchen.Game;
using MonsterKitchen.Player;
using MonsterKitchen.UI;
using MonsterKitchen.World;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace MonsterKitchen.Kitchen
{
    /// <summary>
    /// 요리사가 손에 든 물건과 주방 시설 조작(Space 집기/놓기, E 누르고 있기 손질).
    /// 내 PC에서 가장 가까운 시설을 고르고, 실제 처리는 호스트에게 요청한다.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerCarry : NetworkBehaviour
    {
        const string ChopLock = "chop";
        const float ReachFromHand = 1.0f;
        const float ServerReach = 1.9f;

        public readonly NetworkVariable<ItemType> Held = new();

        /// <summary>내 PC에서 지금 조작 대상이 되는 시설(강조 표시에 쓴다)</summary>
        public static KitchenStation LocalTarget { get; private set; }
        public static event Action<PlayerCarry, ItemType> HeldChanged;

        PlayerController m_Player;
        PlayerTravel m_Travel;
        Vector2 m_Facing = Vector2.down;
        KitchenStation m_RequestedChop;

        public PlayerController Player => m_Player;
        /// <summary>호스트 쪽에서 이 플레이어가 손질하겠다고 한 도마</summary>
        public KitchenStation ChopTarget { get; private set; }

        void Awake()
        {
            m_Player = GetComponent<PlayerController>();
            m_Travel = GetComponent<PlayerTravel>();
        }

        public override void OnNetworkSpawn()
        {
            Held.OnValueChanged += OnHeldChanged;
            if (IsOwner)
                m_Travel.BlockReason = () => Held.Value != ItemType.None ? "손에 든 것을 내려놓고 이동해 주세요." : null;
        }

        public override void OnNetworkDespawn()
        {
            Held.OnValueChanged -= OnHeldChanged;
            if (IsOwner)
            {
                LocalTarget = null;
                m_Player.SetMoveLock(ChopLock, false);
            }
        }

        void OnHeldChanged(ItemType previous, ItemType current) => HeldChanged?.Invoke(this, current);

        // ---------------------------------------------------------------- 내 PC

        void Update()
        {
            if (!IsSpawned || !IsOwner)
                return;

            var move = m_Player.Input.Move;
            if (move.sqrMagnitude > 0.01f)
                m_Facing = move.normalized;

            bool canAct = GameManager.Instance != null && GameManager.Instance.CurrentPhase == GamePhase.Playing
                && !m_Travel.IsTraveling.Value && m_Travel.CurrentMap.Value == MapId.Kitchen;
            LocalTarget = canAct ? FindTarget() : null;

            if (canAct && m_Player.Input.InteractPressed && LocalTarget != null)
                InteractRpc(LocalTarget.NetworkObject);

            // E를 누르고 있는 동안 손질할 수 있는 도마 앞이면 멈춰서 손질한다.
            var chop = canAct && m_Player.Input.ChopHeld && LocalTarget != null && LocalTarget.CanChop ? LocalTarget : null;
            m_Player.SetMoveLock(ChopLock, chop != null);
            if (chop != m_RequestedChop)
            {
                m_RequestedChop = chop;
                SetChopTargetRpc(chop != null ? chop.NetworkObject : default, chop != null);
            }
        }

        /// <summary>손 앞쪽에 가장 가까운 시설</summary>
        KitchenStation FindTarget()
        {
            Vector2 hand = (Vector2)transform.position + new Vector2(0f, 0.25f) + m_Facing * 0.5f;
            KitchenStation best = null;
            float bestDistance = ReachFromHand;
            foreach (var station in KitchenStation.All)
            {
                float distance = Vector2.Distance(hand, station.InteractPoint);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = station;
                }
            }
            return best;
        }

        // ---------------------------------------------------------------- 호스트

        public bool ServerCanReach(KitchenStation station)
        {
            if (m_Travel.IsTraveling.Value || m_Travel.CurrentMap.Value != MapId.Kitchen)
                return false;
            return Vector2.Distance(transform.position, station.InteractPoint) <= ServerReach;
        }

        public void ServerSetHeld(ItemType item)
        {
            if (IsServer)
                Held.Value = item;
        }

        [Rpc(SendTo.Server)]
        void InteractRpc(NetworkObjectReference stationRef)
        {
            if (!stationRef.TryGet(out var stationObject) || !stationObject.TryGetComponent(out KitchenStation station))
                return;
            var game = GameManager.Instance;
            if (game == null || game.CurrentPhase != GamePhase.Playing || !ServerCanReach(station))
                return;
            string problem = station.ServerInteract(this);
            if (!string.IsNullOrEmpty(problem))
                NoticeRpc(problem);
        }

        [Rpc(SendTo.Server)]
        void SetChopTargetRpc(NetworkObjectReference stationRef, bool chopping)
        {
            if (ChopTarget != null)
                ChopTarget.ServerSetChopping(this, false);
            ChopTarget = null;
            if (!chopping || !stationRef.TryGet(out var stationObject) || !stationObject.TryGetComponent(out KitchenStation station))
                return;
            if (!ServerCanReach(station))
                return;
            ChopTarget = station;
            station.ServerSetChopping(this, true);
        }

        [Rpc(SendTo.Owner)]
        void NoticeRpc(FixedString128Bytes message)
        {
            ToastPanel.PostError(message.ToString());
        }
    }
}
