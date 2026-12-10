using MonsterKitchen.Game;
using MonsterKitchen.Network;
using MonsterKitchen.Player;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.UI
{
    /// <summary>
    /// 게임 종료 화면(기획서 7.3): 결과, 도달 웨이브, 처치한 적, 플레이 시간, 남은 식당 체력, 플레이어별 기록.
    /// 두 플레이어에게 같은 결과가 보인다(호스트가 집계한 값).
    /// </summary>
    public class GameOverScreen : MonoBehaviour
    {
        [SerializeField] Image ribbon;
        [SerializeField] TMP_Text resultTitle;
        [SerializeField] TMP_Text resultSubtitle;
        [SerializeField] GameObject clearArt;
        [SerializeField] GameObject overArt;
        [SerializeField] TMP_Text waveValue;
        [SerializeField] TMP_Text killsValue;
        [SerializeField] TMP_Text timeValue;
        [SerializeField] TMP_Text hpValue;
        [SerializeField] TMP_Text[] playerRecords = new TMP_Text[2];
        [SerializeField] Button restartButton;
        [SerializeField] Button lobbyButton;
        [SerializeField] Button leaveButton;
        [SerializeField] TMP_Text waitingText;

        float m_Shown;

        void Awake()
        {
            restartButton.onClick.AddListener(() => GameManager.Instance?.RequestRestartRpc());
            lobbyButton.onClick.AddListener(() => GameManager.Instance?.RequestReturnToLobbyRpc());
            leaveButton.onClick.AddListener(async () =>
            {
                if (ConnectionManager.Instance != null)
                    await ConnectionManager.Instance.LeaveAsync();
            });
        }

        void OnEnable()
        {
            m_Shown = 0f;
            Refresh();
        }

        void Update()
        {
            // 결과 값은 호스트에서 넘어오므로 잠시 동안 계속 새로 고친다.
            m_Shown += Time.unscaledDeltaTime;
            if (m_Shown < 2f)
                Refresh();
            float pop = Mathf.Clamp01(m_Shown / 0.35f);
            ribbon.rectTransform.localScale = Vector3.one * (0.8f + 0.2f * (1f - (1f - pop) * (1f - pop)));
        }

        void Refresh()
        {
            var game = GameManager.Instance;
            var stats = MatchStats.Instance;
            var team = TeamResources.Instance;
            var waves = WaveManager.Instance;
            if (game == null || stats == null || team == null || waves == null || !game.IsSpawned)
                return;

            bool victory = game.Victory.Value;
            ribbon.color = victory ? Palette.Good : Palette.Bad;
            resultTitle.text = victory ? "GAME CLEAR" : "GAME OVER";
            resultSubtitle.text = victory ? "대식가 킹까지 막아 내고 식당을 지켰어요!" : "식당이 먹보몽에게 점령당했어요…";
            clearArt.SetActive(victory);
            overArt.SetActive(!victory);

            int total = waves.TotalWaves;
            int reached = victory ? total : Mathf.Max(1, waves.CurrentWave.Value);
            waveValue.text = $"{reached} / {total} 웨이브";
            killsValue.text = $"{stats.EnemiesKilled.Value}마리";
            int seconds = Mathf.FloorToInt((float)stats.PlaySeconds);
            timeValue.text = $"{seconds / 60}분 {seconds % 60:00}초";
            hpValue.text = $"{team.RestaurantHp.Value} / {team.RestaurantMaxHp.Value}";

            for (int i = 0; i < playerRecords.Length; i++)
            {
                var record = stats.Record(i);
                bool present = PlayerController.FindByIndex(i) != null;
                string name = i == 0 ? "요리사 A" : "요리사 B";
                playerRecords[i].text = present || record.Dishes + record.Summons > 0
                    ? $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.PlayerColor(i))}>{name}</color>   요리 {record.Dishes}개 · 소환 {record.Summons} · 강화 {record.Evolves}"
                    : $"{name}   (참가하지 않음)";
            }

            bool isHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;
            restartButton.gameObject.SetActive(isHost);
            lobbyButton.gameObject.SetActive(isHost);
            waitingText.gameObject.SetActive(!isHost);
            waitingText.text = "호스트가 다시 하기 / 로비를 고르기를 기다리는 중…";
        }
    }
}
