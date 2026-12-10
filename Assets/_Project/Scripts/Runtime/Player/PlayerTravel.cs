using System;
using System.Collections;
using MonsterKitchen.UI;
using MonsterKitchen.World;
using Unity.Netcode;
using UnityEngine;

namespace MonsterKitchen.Player
{
    /// <summary>
    /// 지금 어느 맵에 있는지 알리고, 포털로 맵 사이를 이동한다.
    /// 이동하는 동안에는 다른 행동을 할 수 없다.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerTravel : NetworkBehaviour
    {
        const string MoveLockReason = "portal";

        [SerializeField] float vanishSeconds = 0.4f;
        [SerializeField] float appearSeconds = 0.3f;

        /// <summary>지금 있는 맵(이동 중이면 None). 동료 위치 표시에 쓴다.</summary>
        public readonly NetworkVariable<MapId> CurrentMap = new(MapId.None,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public readonly NetworkVariable<bool> IsTraveling = new(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>포털을 탈 수 있는지 판단한다(예: 손에 재료를 들고 있으면 안 됨). false면 이유를 돌려준다.</summary>
        public Func<string> BlockReason { get; set; }

        public static event Action<PlayerTravel> TravelStarted;
        public static event Action<PlayerTravel> TravelFinished;

        PlayerController m_Player;
        Coroutine m_Routine;

        public bool IsBusy => m_Routine != null;
        public PlayerController Player => m_Player;

        void Awake()
        {
            m_Player = GetComponent<PlayerController>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
            {
                IsTraveling.Value = false;
                CurrentMap.Value = MapArea.At(transform.position);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (m_Routine != null)
            {
                StopCoroutine(m_Routine);
                m_Routine = null;
            }
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner)
                return;

            if (m_Routine == null)
            {
                var map = MapArea.At(transform.position);
                if (map != MapId.None && map != CurrentMap.Value)
                    CurrentMap.Value = map;

                if (m_Player.Input.PortalPressed)
                    TryUsePortal();
            }
        }

        public bool TryUsePortal()
        {
            if (m_Routine != null || m_Player.IsMoveLocked)
                return false;
            var portal = Portal.FindInRange(transform.position);
            if (portal == null)
                return false;
            string reason = BlockReason?.Invoke();
            if (!string.IsNullOrEmpty(reason))
            {
                ToastPanel.PostError(reason);
                return false;
            }
            m_Routine = StartCoroutine(TravelRoutine(portal.Destination));
            return true;
        }

        /// <summary>게임 시작/재시작 때 호스트가 위치를 정해 줄 때도 이동 상태를 깨끗하게 만든다.</summary>
        public void CancelTravel()
        {
            if (m_Routine != null)
            {
                StopCoroutine(m_Routine);
                m_Routine = null;
            }
            m_Player.SetMoveLock(MoveLockReason, false);
            if (IsOwner && IsSpawned)
                IsTraveling.Value = false;
            ScreenFader.FadeIn(0.2f);
        }

        IEnumerator TravelRoutine(Portal destination)
        {
            m_Player.SetMoveLock(MoveLockReason, true);
            IsTraveling.Value = true;
            CurrentMap.Value = MapId.None;
            TravelStarted?.Invoke(this);

            ScreenFader.FadeOut(vanishSeconds);
            yield return new WaitForSeconds(vanishSeconds);

            m_Player.TeleportLocal(destination.ExitPosition);
            if (CameraController.Instance != null)
                CameraController.Instance.SnapNextFrame();
            yield return null;

            IsTraveling.Value = false;
            CurrentMap.Value = destination.Map;
            ScreenFader.FadeIn(appearSeconds);
            TravelFinished?.Invoke(this);
            yield return new WaitForSeconds(appearSeconds);

            m_Player.SetMoveLock(MoveLockReason, false);
            m_Routine = null;
        }
    }
}
