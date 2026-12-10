using MonsterKitchen.Defense;
using MonsterKitchen.Game;
using MonsterKitchen.Network;
using MonsterKitchen.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.UI
{
    /// <summary>
    /// 게임 중 메뉴(Esc 또는 오른쪽 아래 버튼). 온라인 게임이라 시간은 멈추지 않는다.
    /// Esc는 배치 칸을 고르고 있으면 먼저 선택을 해제한다.
    /// </summary>
    public class GameMenu : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] Button openButton;
        [SerializeField] Button resumeButton;
        [SerializeField] Button settingsButton;
        [SerializeField] Button helpButton;
        [SerializeField] Button lobbyButton;
        [SerializeField] Button leaveButton;
        [SerializeField] UIManager manager;
        [SerializeField] GameObject help;

        void Awake()
        {
            openButton.onClick.AddListener(() => SetOpen(true));
            resumeButton.onClick.AddListener(() => SetOpen(false));
            settingsButton.onClick.AddListener(() => manager.SetSettingsOpen(true));
            helpButton.onClick.AddListener(() => help.SetActive(true));
            lobbyButton.onClick.AddListener(() =>
            {
                SetOpen(false);
                GameManager.Instance?.RequestReturnToLobbyRpc();
            });
            leaveButton.onClick.AddListener(async () =>
            {
                SetOpen(false);
                if (ConnectionManager.Instance != null)
                    await ConnectionManager.Instance.LeaveAsync();
            });
            panel.SetActive(false);
        }

        void OnDisable() => panel.SetActive(false);

        void SetOpen(bool open)
        {
            panel.SetActive(open);
            bool isHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;
            lobbyButton.gameObject.SetActive(isHost);
        }

        void Update()
        {
            if (PlayerInputReader.IsTyping || !EscapeKey.PressedThisFrame)
                return;
            if (manager.SettingsOpen || help.activeSelf)
                return; // 설정/도움말 창이 스스로 닫는다.
            if (!EscapeKey.TryConsume())
                return;
            if (DefenseController.Selected != null)
            {
                DefenseController.Select(null);
                return;
            }
            SetOpen(!panel.activeSelf);
        }
    }
}
