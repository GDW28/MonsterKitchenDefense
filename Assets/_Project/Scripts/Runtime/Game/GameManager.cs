using System;
using MonsterKitchen.Data;
using MonsterKitchen.Defense;
using MonsterKitchen.Network;
using MonsterKitchen.Player;
using Unity.Netcode;
using UnityEngine;

namespace MonsterKitchen.Game
{
    /// <summary>
    /// 게임 전체 진행 상태(로비 → 플레이 → 결과)를 호스트가 관리하고 모두에게 동기화한다.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(TeamResources), typeof(MatchStats))]
    public class GameManager : NetworkBehaviour
    {
        public static GameManager Instance { get; private set; }

        public static event Action<GamePhase> PhaseChanged;
        /// <summary>호스트에서 새 게임을 시작하기 직전(각 시스템이 상태를 초기화한다)</summary>
        public static event Action ServerGameStarting;
        /// <summary>(클리어 여부) 모든 PC에서 불린다.</summary>
        public static event Action<bool> GameEnded;

        [SerializeField] GameDatabase database;
        [Tooltip("게임 시작 시 플레이어 A, B가 서 있을 위치")]
        [SerializeField] Transform[] startPoints;

        public readonly NetworkVariable<GamePhase> Phase = new(GamePhase.Lobby);
        public readonly NetworkVariable<bool> Victory = new();

        public GamePhase CurrentPhase => IsSpawned ? Phase.Value : GamePhase.Lobby;
        public GameDatabase Database => database;
        public TeamResources Team { get; private set; }
        public MatchStats Stats { get; private set; }

        void Awake()
        {
            Instance = this;
            GameDatabase.Current = database;
            Team = GetComponent<TeamResources>();
            Stats = GetComponent<MatchStats>();
        }

        public override void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            Phase.OnValueChanged += HandlePhaseChanged;
            if (IsServer)
            {
                Phase.Value = GamePhase.Lobby;
                Team.ServerReset(database.balance);
                if (ConnectionManager.Instance != null)
                {
                    // 게임 중에 연결이 끊긴 동료도 같은 코드/주소로 다시 들어와 이어서 할 수 있다(기록은 그대로).
                    ConnectionManager.Instance.CanAcceptNewPlayers = null;
                    ConnectionManager.Instance.SpawnPositionProvider = ServerSpawnPositionFor;
                }
                TeamResources.RestaurantHpChanged += ServerOnRestaurantHpChanged;
            }
            PhaseChanged?.Invoke(Phase.Value);
        }

        public override void OnNetworkDespawn()
        {
            Phase.OnValueChanged -= HandlePhaseChanged;
            if (IsServer)
            {
                TeamResources.RestaurantHpChanged -= ServerOnRestaurantHpChanged;
                if (ConnectionManager.Instance != null)
                {
                    ConnectionManager.Instance.CanAcceptNewPlayers = null;
                    ConnectionManager.Instance.SpawnPositionProvider = null;
                }
            }
            PhaseChanged?.Invoke(GamePhase.Lobby);
        }

        void HandlePhaseChanged(GamePhase previous, GamePhase current)
        {
            GameLog.Info($"Phase {previous} -> {current}");
            PhaseChanged?.Invoke(current);
        }

        /// <summary>게임 중에 들어온 플레이어는 자기 시작 위치(A=방어 맵, B=주방 맵)에 세운다.</summary>
        Vector3? ServerSpawnPositionFor(int playerIndex)
        {
            if (Phase.Value != GamePhase.Playing || startPoints == null || playerIndex >= startPoints.Length || startPoints[playerIndex] == null)
                return null;
            return startPoints[playerIndex].position;
        }

        /// <summary>방에 있는 모든 플레이어가 준비했는지</summary>
        public static bool AreAllPlayersReady()
        {
            if (PlayerController.All.Count == 0)
                return false;
            foreach (var player in PlayerController.All)
            {
                if (!player.IsReady.Value)
                    return false;
            }
            return true;
        }

        // ---------------------------------------------------------------- 요청

        [Rpc(SendTo.Server)]
        public void RequestStartGameRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId)
                return; // 게임 시작은 호스트만 할 수 있다.
            if (Phase.Value != GamePhase.Lobby || !AreAllPlayersReady())
                return;
            ServerStartGame();
        }

        /// <summary>결과 화면의 "다시 하기": 같은 두 사람이 바로 새 게임을 시작한다.</summary>
        [Rpc(SendTo.Server)]
        public void RequestRestartRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId || Phase.Value != GamePhase.GameOver)
                return;
            ServerStartGame();
        }

        [Rpc(SendTo.Server)]
        public void RequestReturnToLobbyRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId)
                return;
            ServerReturnToLobby();
        }

        // ---------------------------------------------------------------- 호스트 전용

        void ServerResetWorld()
        {
            DefenseDirector.Instance.ServerResetAll();
            if (Kitchen.KitchenDirector.Instance != null)
                Kitchen.KitchenDirector.Instance.ServerResetAll();
        }

        void ServerStartGame()
        {
            ServerResetWorld();
            Team.ServerReset(database.balance);
            Stats.ServerBegin();
            Victory.Value = false;
            ServerGameStarting?.Invoke();

            foreach (var player in PlayerController.All)
            {
                int index = player.PlayerIndex.Value;
                if (startPoints != null && index < startPoints.Length && startPoints[index] != null)
                    player.TeleportRpc(startPoints[index].position);
            }
            Phase.Value = GamePhase.Playing;
        }

        void ServerReturnToLobby()
        {
            ServerResetWorld();
            foreach (var player in PlayerController.All)
                player.ResetReadyRpc();
            Phase.Value = GamePhase.Lobby;
        }

        void ServerOnRestaurantHpChanged(int previous, int current)
        {
            if (current <= 0 && Phase.Value == GamePhase.Playing)
                ServerEndGame(false);
        }

        /// <summary>게임을 끝내고 결과를 두 플레이어에게 알린다(기획서 8.3: 게임 종료 결과는 ClientRpc).</summary>
        public void ServerEndGame(bool victory)
        {
            if (!IsServer || Phase.Value != GamePhase.Playing)
                return;
            Stats.ServerEnd();
            Victory.Value = victory;
            Phase.Value = GamePhase.GameOver;
            GameEndedRpc(victory);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void GameEndedRpc(bool victory)
        {
            GameLog.Info(victory ? "GAME CLEAR" : "GAME OVER");
            GameEnded?.Invoke(victory);
        }
    }
}
