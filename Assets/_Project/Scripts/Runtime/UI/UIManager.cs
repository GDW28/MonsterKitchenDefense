using MonsterKitchen.Game;
using MonsterKitchen.Network;
using MonsterKitchen.Player;
using UnityEngine;

namespace MonsterKitchen.UI
{
    /// <summary>
    /// 접속 상태와 게임 단계에 따라 어떤 화면(타이틀 / 로비 / 인게임 HUD / 결과)을 보여 줄지 정한다(기획서 7.1).
    /// 설정과 게임 방법은 어느 화면에서나 위에 겹쳐 연다.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        enum Screen
        {
            None,
            Title,
            Lobby,
            InGame,
            GameOver,
        }

        [SerializeField] TitleScreen titleScreen;
        [SerializeField] LobbyScreen lobbyScreen;
        [SerializeField] GameObject inGameRoot;
        [SerializeField] GameObject gameOverRoot;
        [SerializeField] GameObject settingsRoot;
        [SerializeField] GameObject helpRoot;

        Screen m_Current;
        bool m_WantsLobby;

        public bool SettingsOpen => settingsRoot != null && settingsRoot.activeSelf;

        void Awake()
        {
            titleScreen.StartRequested += () => m_WantsLobby = true;
            titleScreen.SettingsRequested += () => SetSettingsOpen(true);
            titleScreen.HelpRequested += () => SetHelpOpen(true);
            lobbyScreen.BackRequested += () => m_WantsLobby = false;

            // 실행 인자로 바로 접속하는 경우 타이틀을 건너뛴다.
            if (LaunchArgs.AutoHost || !string.IsNullOrEmpty(LaunchArgs.AutoClientAddress))
                m_WantsLobby = true;

            Apply(Screen.Title);
            if (settingsRoot != null)
                settingsRoot.SetActive(false);
            if (helpRoot != null)
                helpRoot.SetActive(false);
        }

        public void SetSettingsOpen(bool open)
        {
            if (settingsRoot != null)
                settingsRoot.SetActive(open);
            titleScreen.SetCovered(SettingsOpen || HelpOpen);
        }

        public void SetHelpOpen(bool open)
        {
            if (helpRoot != null)
                helpRoot.SetActive(open);
            titleScreen.SetCovered(SettingsOpen || HelpOpen);
        }

        public bool HelpOpen => helpRoot != null && helpRoot.activeSelf;

        void Update()
        {
            var desired = Decide();
            if (desired != m_Current)
                Apply(desired);
            // 창이 자기 닫기 버튼으로 닫혀도 제목이 다시 보이게 매 프레임 맞춘다.
            titleScreen.SetCovered(SettingsOpen || HelpOpen);
        }

        Screen Decide()
        {
            var connection = ConnectionManager.Instance;
            bool online = connection != null && connection.State != ConnectionState.Offline;
            if (!online)
                return m_WantsLobby ? Screen.Lobby : Screen.Title;

            // 접속 후에는 로비에서 나가면 타이틀이 아닌 접속 화면으로 돌아오도록 유지한다.
            m_WantsLobby = true;
            var game = GameManager.Instance;
            if (game == null || !game.IsSpawned || PlayerController.Local == null)
                return Screen.Lobby;

            return game.CurrentPhase switch
            {
                GamePhase.Playing => Screen.InGame,
                GamePhase.GameOver => Screen.GameOver,
                _ => Screen.Lobby,
            };
        }

        void Apply(Screen screen)
        {
            m_Current = screen;
            titleScreen.gameObject.SetActive(screen == Screen.Title);
            lobbyScreen.gameObject.SetActive(screen == Screen.Lobby);
            if (inGameRoot != null)
                inGameRoot.SetActive(screen == Screen.InGame);
            if (gameOverRoot != null)
                gameOverRoot.SetActive(screen == Screen.GameOver);
        }
    }
}
