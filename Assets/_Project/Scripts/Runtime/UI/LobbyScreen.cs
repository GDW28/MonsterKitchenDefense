using System;
using MonsterKitchen.Game;
using MonsterKitchen.Network;
using MonsterKitchen.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.UI
{
    /// <summary>
    /// 로비: 방 만들기 / 참가 코드 입력(접속 전), 두 플레이어 준비 상태와 게임 시작(접속 후).
    /// </summary>
    public class LobbyScreen : MonoBehaviour
    {
        [Header("접속 전")]
        [SerializeField] GameObject connectPanel;
        [SerializeField] Button createButton;
        [SerializeField] TMP_InputField codeInput;
        [SerializeField] Button joinButton;
        [SerializeField] Toggle directToggle;
        [SerializeField] TMP_Text connectHint;
        [SerializeField] TMP_Text statusText;
        [SerializeField] Button backButton;

        [Header("접속 후")]
        [SerializeField] GameObject roomPanel;
        [SerializeField] TMP_Text codeLabel;
        [SerializeField] TMP_Text codeValue;
        [SerializeField] Button copyButton;
        [SerializeField] TMP_Text[] slotNames;
        [SerializeField] TMP_Text[] slotStates;
        [SerializeField] Image[] slotBackgrounds;
        [SerializeField] Button readyButton;
        [SerializeField] TMP_Text readyButtonLabel;
        [SerializeField] Button startButton;
        [SerializeField] TMP_Text roomHint;
        [SerializeField] Button leaveButton;

        [Header("색")]
        [SerializeField] Color readyColor = new(0.36f, 0.75f, 0.36f);
        [SerializeField] Color waitingColor = new(0.55f, 0.52f, 0.5f);
        [SerializeField] Color emptyColor = new(0.8f, 0.78f, 0.75f);

        public event Action BackRequested;

        static ConnectionManager Connection => ConnectionManager.Instance;

        void Awake()
        {
            createButton.onClick.AddListener(OnCreateClicked);
            joinButton.onClick.AddListener(OnJoinClicked);
            codeInput.onSubmit.AddListener(_ => OnJoinClicked());
            backButton.onClick.AddListener(() => BackRequested?.Invoke());
            copyButton.onClick.AddListener(OnCopyClicked);
            readyButton.onClick.AddListener(OnReadyClicked);
            startButton.onClick.AddListener(OnStartClicked);
            leaveButton.onClick.AddListener(OnLeaveClicked);
            directToggle.onValueChanged.AddListener(direct =>
            {
                RefreshConnectHint();
                codeInput.text = PlayerPrefs.GetString(direct ? LastDirectKey : LastRelayKey, string.Empty);
            });
        }

        const string LastRelayKey = "mkd.lastJoin.relay";
        const string LastDirectKey = "mkd.lastJoin.direct";

        void OnEnable()
        {
            // UGS(Relay)가 연결되어 있지 않으면 직접 연결을 기본으로 켠다.
            if (Connection != null && !Connection.IsRelayAvailable)
                directToggle.isOn = true;
            RefreshConnectHint();
            // 연결이 끊겼을 때 같은 방에 바로 다시 들어갈 수 있도록 마지막으로 입력한 코드/주소를 채워 둔다.
            if (string.IsNullOrEmpty(codeInput.text))
                codeInput.text = PlayerPrefs.GetString(directToggle.isOn ? LastDirectKey : LastRelayKey, string.Empty);
        }

        void RefreshConnectHint()
        {
            bool direct = directToggle.isOn;
            ((TMP_Text)codeInput.placeholder).text = direct ? "호스트 IP (예: 192.168.0.10)" : "참가 코드 (예: K7Q2XM)";
            codeInput.characterLimit = direct ? 21 : 12;
            connectHint.text = direct
                ? "같은 PC 또는 같은 와이파이에서 IP로 연결합니다."
                : "Unity Relay로 연결합니다. 서로 다른 와이파이에서도 참가 코드로 접속할 수 있어요.";
        }

        async void OnCreateClicked()
        {
            if (Connection == null)
                return;
            if (directToggle.isOn)
                Connection.HostDirect(LaunchArgs.Port);
            else
                await Connection.HostRelayAsync();
        }

        async void OnJoinClicked()
        {
            if (Connection == null || Connection.State != ConnectionState.Offline)
                return;
            PlayerPrefs.SetString(directToggle.isOn ? LastDirectKey : LastRelayKey, codeInput.text.Trim());
            PlayerPrefs.Save();
            if (directToggle.isOn)
                Connection.JoinDirect(codeInput.text, LaunchArgs.Port);
            else
                await Connection.JoinRelayAsync(codeInput.text);
        }

        void OnCopyClicked()
        {
            if (Connection == null || string.IsNullOrEmpty(Connection.JoinCode))
                return;
            GUIUtility.systemCopyBuffer = Connection.JoinCode;
            ToastPanel.Post(Connection.Mode == ConnectionMode.Direct ? "호스트 주소를 복사했습니다." : "참가 코드를 복사했습니다.");
        }

        void OnReadyClicked()
        {
            var local = PlayerController.Local;
            if (local != null)
                local.IsReady.Value = !local.IsReady.Value;
        }

        void OnStartClicked()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.RequestStartGameRpc();
        }

        async void OnLeaveClicked()
        {
            if (Connection != null)
                await Connection.LeaveAsync();
        }

        void Update()
        {
            if (Connection == null)
                return;

            var state = Connection.State;
            bool inRoom = state == ConnectionState.Connected && PlayerController.Local != null;
            connectPanel.SetActive(!inRoom);
            roomPanel.SetActive(inRoom);

            if (!inRoom)
                UpdateConnectPanel(state);
            else
                UpdateRoomPanel();
        }

        void UpdateConnectPanel(ConnectionState state)
        {
            bool idle = state == ConnectionState.Offline;
            createButton.interactable = idle;
            joinButton.interactable = idle;
            codeInput.interactable = idle;
            directToggle.interactable = idle;
            backButton.interactable = idle;
            statusText.text = state == ConnectionState.Connecting
                ? "접속하는 중" + new string('.', 1 + (int)(Time.unscaledTime * 3f) % 3)
                : string.Empty;
        }

        void UpdateRoomPanel()
        {
            bool isHost = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsHost;
            bool direct = Connection.Mode == ConnectionMode.Direct;
            codeLabel.text = direct ? "호스트 주소" : "참가 코드";
            // 여섯 글자 참가 코드는 띄어 읽기 좋게 넓게, 긴 IP 주소는 촘촘하게 쓴다.
            codeValue.characterSpacing = direct ? 2f : 12f;
            codeValue.text = Connection.JoinCode ?? "-";

            for (int i = 0; i < slotNames.Length; i++)
            {
                var player = PlayerController.FindByIndex(i);
                string name = i == 0 ? "요리사 A" : "요리사 B";
                if (player == null)
                {
                    slotNames[i].text = name;
                    slotStates[i].text = "기다리는 중…";
                    slotBackgrounds[i].color = emptyColor;
                    continue;
                }
                slotNames[i].text = player.IsOwner ? name + " (나)" : name;
                bool ready = player.IsReady.Value;
                slotStates[i].text = ready ? "준비 완료" : "준비 중…";
                slotBackgrounds[i].color = ready ? readyColor : waitingColor;
            }

            var local = PlayerController.Local;
            bool localReady = local != null && local.IsReady.Value;
            readyButtonLabel.text = localReady ? "준비 취소" : "준비";

            bool allReady = GameManager.AreAllPlayersReady();
            startButton.gameObject.SetActive(isHost);
            startButton.interactable = allReady && GameManager.Instance != null && GameManager.Instance.IsSpawned;

            int count = PlayerController.All.Count;
            if (isHost)
            {
                roomHint.text = !allReady ? "두 플레이어가 모두 준비하면 게임을 시작할 수 있어요."
                    : count < ConnectionManager.MaxPlayers ? "혼자서도 시작할 수 있지만, 둘이 해야 훨씬 재미있어요!"
                    : "모두 준비 완료! 게임을 시작하세요.";
            }
            else
            {
                roomHint.text = allReady ? "호스트가 게임을 시작하기를 기다리는 중…" : "준비 버튼을 눌러 주세요.";
            }
        }
    }
}
