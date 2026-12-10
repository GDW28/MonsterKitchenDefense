using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace MonsterKitchen.Player
{
    /// <summary>
    /// 요리사 캐릭터. 이동은 소유자(자기 PC)가 직접 처리하고 NetworkTransform으로 상대에게 전달한다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(NetworkTransform), typeof(PlayerInputReader))]
    public class PlayerController : NetworkBehaviour
    {
        public static PlayerController Local { get; private set; }
        public static readonly List<PlayerController> All = new();

        public static event Action<PlayerController> AnySpawned;
        public static event Action<PlayerController> AnyDespawned;

        [SerializeField] float moveSpeed = 5f;

        /// <summary>0 = 요리사 A(호스트, 파랑), 1 = 요리사 B(클라이언트, 빨강)</summary>
        public readonly NetworkVariable<byte> PlayerIndex = new();

        public readonly NetworkVariable<bool> IsReady = new(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public PlayerInputReader Input { get; private set; }
        public Rigidbody2D Body { get; private set; }
        public Vector2 Velocity => IsOwner ? Body.linearVelocity : m_ObservedVelocity;
        public string DisplayName => PlayerIndex.Value == 0 ? "요리사 A" : "요리사 B";

        /// <summary>
        /// 이동을 막는 이유가 하나라도 있으면 멈춘다(포털 이동 중, 손질 중 등).
        /// </summary>
        readonly HashSet<string> m_MoveLocks = new();

        NetworkTransform m_NetworkTransform;
        Vector3 m_LastPosition;
        Vector2 m_ObservedVelocity;

        void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            Input = GetComponent<PlayerInputReader>();
            m_NetworkTransform = GetComponent<NetworkTransform>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
                PlayerIndex.Value = (byte)(OwnerClientId == NetworkManager.ServerClientId ? 0 : 1);

            Input.enabled = IsOwner;
            if (IsOwner)
            {
                Local = this;
                IsReady.Value = false;
            }
            All.Add(this);
            All.Sort((a, b) => a.PlayerIndex.Value.CompareTo(b.PlayerIndex.Value));
            m_LastPosition = transform.position;
            GameLog.Info($"Player spawned: client={OwnerClientId} owner={IsOwner}");
            AnySpawned?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            if (Local == this)
                Local = null;
            m_MoveLocks.Clear();
            AnyDespawned?.Invoke(this);
        }

        public static PlayerController FindByIndex(int index)
        {
            foreach (var player in All)
            {
                if (player.PlayerIndex.Value == index)
                    return player;
            }
            return null;
        }

        public static PlayerController FindByClient(ulong clientId)
        {
            foreach (var player in All)
            {
                if (player.OwnerClientId == clientId)
                    return player;
            }
            return null;
        }

        public void SetMoveLock(string reason, bool locked)
        {
            if (locked)
                m_MoveLocks.Add(reason);
            else
                m_MoveLocks.Remove(reason);
        }

        public bool IsMoveLocked => m_MoveLocks.Count > 0;

        void FixedUpdate()
        {
            if (!IsSpawned || !IsOwner)
                return;
            Vector2 move = IsMoveLocked ? Vector2.zero : Input.Move;
            float speed = Data.GameDatabase.Current != null ? Data.GameDatabase.Current.balance.playerMoveSpeed : moveSpeed;
            Body.linearVelocity = move * speed;
        }

        void Update()
        {
            if (IsOwner || Time.deltaTime <= 0f)
                return;
            // 상대 캐릭터는 동기화된 위치 변화로 걷는 애니메이션 속도를 추정한다.
            var position = transform.position;
            var velocity = (Vector2)(position - m_LastPosition) / Time.deltaTime;
            m_ObservedVelocity = Vector2.Lerp(m_ObservedVelocity, velocity, 0.25f);
            m_LastPosition = position;
        }

        /// <summary>소유자 쪽에서 호출해야 한다(소유자가 이동 권한을 가진다).</summary>
        public void TeleportLocal(Vector3 position)
        {
            if (!IsOwner)
            {
                TeleportRpc(position);
                return;
            }
            position.z = transform.position.z;
            Body.position = position;
            Body.linearVelocity = Vector2.zero;
            transform.position = position;
            m_NetworkTransform.Teleport(position, transform.rotation, transform.localScale);
        }

        /// <summary>호스트가 플레이어를 시작 위치로 옮길 때 소유자에게 요청한다.</summary>
        [Rpc(SendTo.Owner)]
        public void TeleportRpc(Vector3 position)
        {
            if (TryGetComponent(out PlayerTravel travel))
                travel.CancelTravel();
            TeleportLocal(position);
            if (World.CameraController.Instance != null)
                World.CameraController.Instance.SnapNextFrame();
        }

        [Rpc(SendTo.Owner)]
        public void ResetReadyRpc()
        {
            IsReady.Value = false;
        }
    }
}
