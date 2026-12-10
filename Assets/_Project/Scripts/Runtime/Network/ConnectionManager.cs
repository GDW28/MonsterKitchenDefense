using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace MonsterKitchen.Network
{
    public enum ConnectionState
    {
        Offline,
        Connecting,
        Connected,
    }

    public enum ConnectionMode
    {
        None,
        /// <summary>Unity Relay + Lobby(세션). 참가 코드로 접속하며 서로 다른 네트워크에서도 된다.</summary>
        Relay,
        /// <summary>IP 직접 연결. UGS 연결 없이 같은 PC/같은 네트워크에서 테스트할 때 쓴다.</summary>
        Direct,
    }

    /// <summary>
    /// 방 만들기 / 참가 / 나가기를 담당한다. 호스트(PC A)가 방을 만들고 클라이언트(PC B)가 참가 코드로 들어온다.
    /// </summary>
    [DisallowMultipleComponent]
    public class ConnectionManager : MonoBehaviour
    {
        public const int MaxPlayers = 2;

        /// <summary>상대에게서 이만큼 아무 소식이 없으면 끊긴 것으로 본다(밀리초). 짧을수록 동료가 빨리 돌아올 수 있다.</summary>
        const int DisconnectTimeoutMs = 15000;

        const string RoomFullReason = "방이 가득 찼습니다.";
        const string GameRunningReason = "게임이 이미 진행 중입니다.";

        public static ConnectionManager Instance { get; private set; }

        [SerializeField] NetworkManager networkManager;
        [Tooltip("플레이어 번호(0=A, 1=B)별 처음 생성 위치")]
        [SerializeField] Vector3[] spawnPositions = { new(-1f, 0f, 0f), new(1f, 0f, 0f) };

        public ConnectionState State { get; private set; }
        public ConnectionMode Mode { get; private set; }

        /// <summary>상대에게 알려 줄 참가 코드. 직접 연결이면 "IP:포트".</summary>
        public string JoinCode { get; private set; }

        public bool IsRelayAvailable => UgsAuth.IsProjectLinked;

        /// <summary>호스트가 새 플레이어를 받을 수 있는지 판단한다(null이면 자리만 있으면 받는다).</summary>
        public Func<bool> CanAcceptNewPlayers { get; set; }

        /// <summary>
        /// 들어오는 플레이어(번호)를 세울 위치. 게임 중에 다시 들어온 경우 시작 위치를 돌려준다(null이면 로비 위치).
        /// </summary>
        public Func<int, Vector3?> SpawnPositionProvider { get; set; }

        public event Action StateChanged;

        /// <summary>화면에 띄울 안내 메시지</summary>
        public event Action<string> Notice;

        NetworkManager Net => networkManager;
        UnityTransport Transport => (UnityTransport)Net.NetworkConfig.NetworkTransport;

        ISession m_Session;
        bool m_IsLeaving;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (networkManager == null)
                networkManager = GetComponent<NetworkManager>();
        }

        void Start()
        {
            Transport.DisconnectTimeoutMS = DisconnectTimeoutMs;
            Net.NetworkConfig.ConnectionApproval = true;
            Net.ConnectionApprovalCallback = ApproveConnection;
            Net.OnClientConnectedCallback += HandleClientConnected;
            Net.OnClientDisconnectCallback += HandleClientDisconnected;
            Net.OnTransportFailure += HandleTransportFailure;

            if (!string.IsNullOrEmpty(LaunchArgs.RelayCodeFile))
                _ = AutoRelayAsync(LaunchArgs.RelayCodeFile);
            else if (LaunchArgs.AutoHost)
                HostDirect(LaunchArgs.Port);
            else if (!string.IsNullOrEmpty(LaunchArgs.AutoClientAddress))
                JoinDirect(LaunchArgs.AutoClientAddress, LaunchArgs.Port);
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            if (Net == null)
                return;
            Net.ConnectionApprovalCallback = null;
            Net.OnClientConnectedCallback -= HandleClientConnected;
            Net.OnClientDisconnectCallback -= HandleClientDisconnected;
            Net.OnTransportFailure -= HandleTransportFailure;
        }

        #region Relay (Unity Gaming Services 세션)

        public async Task<bool> HostRelayAsync()
        {
            if (!BeginConnecting())
                return false;
            try
            {
                await EnsureSignedInAsync();
                var options = new SessionOptions { MaxPlayers = MaxPlayers, IsPrivate = true }.WithRelayNetwork();
                m_Session = await MultiplayerService.Instance.CreateSessionAsync(options);
                WatchSession(m_Session);
                Mode = ConnectionMode.Relay;
                JoinCode = m_Session.Code;
                GameLog.Info($"Relay session created. code={JoinCode}");
                SetState(ConnectionState.Connected);
                return true;
            }
            catch (Exception e)
            {
                FailConnecting(DescribeRelayError("방을 만들지 못했습니다. 인터넷 연결을 확인하거나 '직접 연결'을 켜 주세요.", e), e);
                return false;
            }
        }

        public async Task<bool> JoinRelayAsync(string code)
        {
            code = (code ?? string.Empty).Trim().ToUpperInvariant();
            if (code.Length == 0)
            {
                Notice?.Invoke("참가 코드를 입력해 주세요.");
                return false;
            }
            if (!BeginConnecting())
                return false;
            try
            {
                await EnsureSignedInAsync();
                m_Session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
                WatchSession(m_Session);
                Mode = ConnectionMode.Relay;
                JoinCode = m_Session.Code;
                GameLog.Info($"Relay session joined. code={JoinCode}");
                // 실제 접속 완료는 NetworkManager의 연결 콜백에서 처리한다.
                if (Net.IsConnectedClient)
                    SetState(ConnectionState.Connected);
                return true;
            }
            catch (Exception e)
            {
                FailConnecting(DescribeRelayError("방에 참가하지 못했습니다. 코드를 확인해 주세요.", e), e);
                return false;
            }
        }

        static Task EnsureSignedInAsync() => UgsAuth.EnsureSignedInAsync();

        /// <summary>Relay/Lobby 오류를 플레이어가 무엇을 해야 할지 알 수 있는 말로 바꾼다.</summary>
        static string DescribeRelayError(string fallback, Exception e)
        {
            if (Application.internetReachability == NetworkReachability.NotReachable)
                return "인터넷에 연결되어 있지 않습니다.";
            if (e is SessionException { Error: SessionError.RateLimitExceeded })
                return "너무 자주 시도했습니다. 잠시 뒤 다시 시도해 주세요.";
            if (e.Message.IndexOf("full", StringComparison.OrdinalIgnoreCase) >= 0)
                return "방이 가득 찼습니다. 방금 연결이 끊겼다면 20초쯤 뒤에 다시 시도해 주세요.";
            return fallback;
        }

        /// <summary>
        /// 동료 게임이 갑자기 꺼지면(강제 종료, 인터넷 끊김) 로비에는 그 자리가 한동안 남아, 같은 코드로 다시 들어오려 해도 "가득 참"이 된다.
        /// 스스로 나갔을 때 자리가 비는 시간만큼만 기다렸다가, 그때까지 남은 자리는 호스트가 비운다.
        /// </summary>
        async Task FreeSessionSlotAsync(ISession session)
        {
            if (session == null || !session.IsHost)
                return;
            var leftBehind = new List<string>();
            foreach (var player in session.Players)
            {
                if (player.Id != session.CurrentPlayer?.Id)
                    leftBehind.Add(player.Id);
            }
            if (leftBehind.Count == 0)
                return;

            // 그사이 스스로 나간 동료는 빼 준다. 나갔다가 곧바로 다시 들어온 동료를 내보내면 안 된다.
            void Forget(string playerId) => leftBehind.Remove(playerId);
            session.PlayerHasLeft += Forget;
            try
            {
                await Awaitable.WaitForSecondsAsync(3f, destroyCancellationToken);
                if (session != m_Session)
                    return;
                foreach (string playerId in leftBehind.ToArray())
                {
                    await session.AsHost().RemovePlayerAsync(playerId);
                    GameLog.Info("Freed the session slot of the disconnected teammate.");
                }
            }
            catch (OperationCanceledException)
            {
                // 기다리는 동안 게임이 꺼졌다.
            }
            catch (Exception e)
            {
                GameLog.Warn("Freeing the session slot failed: " + e.Message);
            }
            finally
            {
                session.PlayerHasLeft -= Forget;
            }
        }

        /// <summary>
        /// 자동 시험용(-mkd-relay): 호스트는 방을 만들어 참가 코드를 파일에 적고, 참가자는 파일이 생기면 그 코드로 들어간다.
        /// </summary>
        async Task AutoRelayAsync(string codeFile)
        {
            try
            {
                if (LaunchArgs.AutoHost)
                {
                    if (!await HostRelayAsync())
                        return;
                    File.WriteAllText(codeFile + ".tmp", JoinCode);
                    File.Move(codeFile + ".tmp", codeFile);
                    return;
                }
                for (int i = 0; i < 240 && !File.Exists(codeFile); i++)
                    await Awaitable.WaitForSecondsAsync(0.25f, destroyCancellationToken);
                if (!File.Exists(codeFile))
                {
                    GameLog.Warn("Relay code file never appeared: " + codeFile);
                    return;
                }
                // 갑자기 꺼진 게임을 다시 켠 시험에서는 자리가 빌 때까지 거절당할 수 있다.
                string code = File.ReadAllText(codeFile);
                for (int i = 0; i < 30 && !await JoinRelayAsync(code); i++)
                    await Awaitable.WaitForSecondsAsync(5f, destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
                // 기다리는 동안 게임이 꺼졌다.
            }
            catch (Exception e)
            {
                GameLog.Error("Relay auto test failed: " + e);
            }
        }

        void WatchSession(ISession session)
        {
            session.RemovedFromSession += HandleRemovedFromSession;
            session.Deleted += HandleRemovedFromSession;
        }

        void HandleRemovedFromSession()
        {
            if (m_IsLeaving || State == ConnectionState.Offline)
                return;
            Notice?.Invoke("방이 닫혔습니다.");
            _ = LeaveAsync();
        }

        #endregion

        #region Direct IP

        public bool HostDirect(ushort port)
        {
            if (!BeginConnecting())
                return false;
            Transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            if (!Net.StartHost())
            {
                FailConnecting($"{port}번 포트로 방을 열지 못했습니다.", null);
                return false;
            }
            Mode = ConnectionMode.Direct;
            JoinCode = FormatAddress(GetLocalIPv4(), port);
            GameLog.Info($"Direct host started. address={JoinCode}");
            SetState(ConnectionState.Connected);
            return true;
        }

        /// <param name="address">"IP" 또는 "IP:포트"</param>
        public bool JoinDirect(string address, ushort defaultPort)
        {
            if (!TryParseAddress(address, defaultPort, out string ip, out ushort port))
            {
                Notice?.Invoke("주소 형식이 올바르지 않습니다. 예) 192.168.0.10:7777");
                return false;
            }
            if (!BeginConnecting())
                return false;
            Transport.SetConnectionData(ip, port);
            if (!Net.StartClient())
            {
                FailConnecting("접속을 시작하지 못했습니다.", null);
                return false;
            }
            Mode = ConnectionMode.Direct;
            JoinCode = FormatAddress(ip, port);
            GameLog.Info($"Direct client connecting to {JoinCode}");
            return true;
        }

        public static bool TryParseAddress(string text, ushort defaultPort, out string ip, out ushort port)
        {
            ip = null;
            port = defaultPort;
            text = (text ?? string.Empty).Trim();
            if (text.Length == 0)
                return false;

            int colon = text.LastIndexOf(':');
            if (colon > 0)
            {
                if (!ushort.TryParse(text.Substring(colon + 1), out port))
                    return false;
                text = text.Substring(0, colon);
            }
            if (string.Equals(text, "localhost", StringComparison.OrdinalIgnoreCase))
                text = "127.0.0.1";
            if (!IPAddress.TryParse(text, out var parsed) || parsed.AddressFamily != AddressFamily.InterNetwork)
                return false;
            ip = parsed.ToString();
            return true;
        }

        /// <summary>동료가 입력할 주소. 기본 포트면 포트 번호는 빼서 짧게 보여 준다(참가할 때 기본 포트로 접속한다).</summary>
        public static string FormatAddress(string ip, ushort port) =>
            port == LaunchArgs.DefaultPort ? ip : $"{ip}:{port}";

        /// <summary>
        /// 같은 와이파이의 동료가 입력할 이 PC의 IPv4 주소.
        /// 랜카드가 여러 개(WSL·Hyper-V·VirtualBox 같은 가상 랜카드, 블루투스)여도 실제로 밖으로 나가는 랜카드의 주소를 고른다.
        /// UDP 소켓은 Connect로 경로만 정할 뿐 아무것도 보내지 않는다. 인터넷이 없으면 이름으로 찾은 주소 중에서 고른다.
        /// </summary>
        static string GetLocalIPv4()
        {
            try
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.Connect(new IPEndPoint(IPAddress.Parse("8.8.8.8"), 65530));
                if (socket.LocalEndPoint is IPEndPoint local && IsUsable(local.Address))
                    return local.Address.ToString();
            }
            catch (Exception)
            {
                // 네트워크 경로가 없음: 아래에서 이름으로 찾는다.
            }

            try
            {
                foreach (var address in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                {
                    if (address.AddressFamily == AddressFamily.InterNetwork && IsUsable(address))
                        return address.ToString();
                }
            }
            catch (Exception e)
            {
                GameLog.Warn("Could not resolve local IP: " + e.Message);
            }
            return "127.0.0.1";
        }

        /// <summary>자기 자신(127.x)과 자동 할당 주소(169.254.x, 연결이 안 된 랜카드)는 동료가 접속할 수 없다.</summary>
        static bool IsUsable(IPAddress address)
        {
            if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any))
                return false;
            var bytes = address.GetAddressBytes();
            return !(bytes[0] == 169 && bytes[1] == 254);
        }

        #endregion

        public async Task LeaveAsync()
        {
            if (m_IsLeaving)
                return;
            m_IsLeaving = true;
            try
            {
                var session = m_Session;
                m_Session = null;
                if (session != null)
                {
                    session.RemovedFromSession -= HandleRemovedFromSession;
                    session.Deleted -= HandleRemovedFromSession;
                    try
                    {
                        await session.LeaveAsync();
                    }
                    catch (Exception e)
                    {
                        GameLog.Warn("Leaving session failed: " + e.Message);
                    }
                }
                if (Net != null && (Net.IsListening || Net.IsClient || Net.IsServer))
                    Net.Shutdown();
            }
            finally
            {
                Mode = ConnectionMode.None;
                JoinCode = null;
                m_IsLeaving = false;
                SetState(ConnectionState.Offline);
            }
        }

        void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool isHostItself = request.ClientNetworkId == NetworkManager.ServerClientId;
            if (!isHostItself)
            {
                if (Net.ConnectedClientsIds.Count >= MaxPlayers)
                {
                    Reject(response, RoomFullReason);
                    return;
                }
                if (CanAcceptNewPlayers != null && !CanAcceptNewPlayers())
                {
                    Reject(response, GameRunningReason);
                    return;
                }
            }

            int playerIndex = isHostItself ? 0 : 1;
            response.Approved = true;
            response.CreatePlayerObject = true;
            var custom = SpawnPositionProvider?.Invoke(playerIndex);
            response.Position = custom ?? (spawnPositions.Length > playerIndex ? spawnPositions[playerIndex] : Vector3.zero);
            response.Rotation = Quaternion.identity;
        }

        static void Reject(NetworkManager.ConnectionApprovalResponse response, string reason)
        {
            response.Approved = false;
            response.CreatePlayerObject = false;
            response.Reason = reason;
        }

        void HandleClientConnected(ulong clientId)
        {
            if (clientId == Net.LocalClientId)
            {
                SetState(ConnectionState.Connected);
                return;
            }
            if (Net.IsServer)
                Notice?.Invoke("동료가 참가했습니다!");
        }

        void HandleClientDisconnected(ulong clientId)
        {
            // 스스로 나가는 중이거나, 나간 뒤 한 프레임 늦게 오는 끊김 알림은 무시한다.
            if (m_IsLeaving || State == ConnectionState.Offline)
                return;
            if (Net.IsServer && clientId != Net.LocalClientId)
            {
                Notice?.Invoke("동료의 연결이 끊어졌습니다.");
                _ = FreeSessionSlotAsync(m_Session);
                return;
            }

            // 클라이언트 쪽: 거절당했거나 호스트가 나간 경우.
            // 우리가 직접 넣은 거절 사유만 보여 준다(Netcode가 넣는 사유는 영어로 된 내부 메시지다).
            string reason = Net.DisconnectReason;
            bool wasConnected = State == ConnectionState.Connected;
            Notice?.Invoke(reason is RoomFullReason or GameRunningReason ? reason
                : wasConnected ? "호스트와의 연결이 끊어졌습니다." : "호스트에 접속하지 못했습니다.");
            _ = LeaveAsync();
        }

        void HandleTransportFailure()
        {
            Notice?.Invoke("네트워크 오류로 연결이 끊어졌습니다.");
            _ = LeaveAsync();
        }

        bool BeginConnecting()
        {
            if (State != ConnectionState.Offline || Net.IsListening)
            {
                GameLog.Warn("Already connecting or connected.");
                return false;
            }
            SetState(ConnectionState.Connecting);
            return true;
        }

        void FailConnecting(string message, Exception e)
        {
            string detail = e is InvalidOperationException ? e.Message : null;
            GameLog.Warn($"{message} {e}");
            Notice?.Invoke(detail != null ? $"{message}\n{detail}" : message);
            _ = LeaveAsync();
        }

        void SetState(ConnectionState state)
        {
            if (State == state)
                return;
            State = state;
            GameLog.Info($"Connection state: {state}");
            StateChanged?.Invoke();
        }
    }
}
