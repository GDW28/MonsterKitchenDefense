using MonsterKitchen.Data;
using MonsterKitchen.Game;
using MonsterKitchen.Player;
using MonsterKitchen.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.UI
{
    /// <summary>
    /// 위쪽 가운데: 현재 웨이브와 정비 시간(또는 남은 적). 위쪽 오른쪽: 다음 웨이브 속성 예고와 동료 위치(기획서 7.2).
    /// </summary>
    public class WaveHud : MonoBehaviour
    {
        [Header("가운데")]
        [SerializeField] TMP_Text waveText;
        [SerializeField] TMP_Text stateText;
        [SerializeField] Image waveBackground;
        [SerializeField] Button skipButton;
        [SerializeField] TMP_Text skipLabel;

        [Header("오른쪽: 다음 웨이브")]
        [SerializeField] RectTransform previewRoot;
        [SerializeField] TMP_Text previewTitle;
        [SerializeField] GameObject[] elementGroups = new GameObject[3];
        [SerializeField] TMP_Text[] elementCounts = new TMP_Text[3];
        [SerializeField] GameObject bossGroup;
        [SerializeField] TMP_Text recommendText;

        [Header("오른쪽: 동료 위치")]
        [SerializeField] TMP_Text teammateText;
        [SerializeField] Image teammateIcon;
        [Tooltip("요리사 A, B 그림")]
        [SerializeField] Sprite[] chefSprites = new Sprite[2];

        static readonly Color NormalColor = new(0.17f, 0.11f, 0.13f, 0.86f);
        static readonly Color RushColor = new(0.72f, 0.18f, 0.16f, 0.92f);

        WavePreview m_ShownPreview;
        bool m_HasShownPreview;

        void Awake()
        {
            skipButton.onClick.AddListener(() =>
            {
                if (WaveManager.Instance != null)
                    WaveManager.Instance.RequestSkipPrepRpc();
            });
        }

        void Update()
        {
            var waves = WaveManager.Instance;
            if (waves == null || !waves.IsSpawned)
                return;

            int total = waves.TotalWaves;
            bool prep = waves.State.Value == WaveState.Prep;
            int shownWave = prep ? waves.CurrentWave.Value + 1 : waves.CurrentWave.Value;
            waveText.text = $"웨이브 {Mathf.Clamp(shownWave, 1, total)} / {total}";

            if (prep)
            {
                int seconds = Mathf.CeilToInt(waves.PrepSecondsLeft);
                stateText.text = $"정비 시간 {seconds}초";
                stateText.color = seconds <= 5 ? Palette.Hex("FFD166") : Palette.Cream;
            }
            else
            {
                stateText.text = waves.IsRush.Value ? $"러시! 남은 적 {waves.EnemiesLeft.Value}" : $"남은 적 {waves.EnemiesLeft.Value}";
                stateText.color = Palette.Cream;
            }
            float pulse = waves.IsRush.Value ? 0.75f + Mathf.Sin(Time.unscaledTime * 6f) * 0.25f : 0f;
            waveBackground.color = Color.Lerp(NormalColor, RushColor, pulse);

            skipButton.gameObject.SetActive(prep);
            if (prep)
            {
                int votes = CountBits(waves.SkipVotes.Value);
                int players = Mathf.Max(1, PlayerController.All.Count);
                var local = PlayerController.Local;
                bool voted = local != null && (waves.SkipVotes.Value & (1 << local.PlayerIndex.Value)) != 0;
                skipLabel.text = voted ? $"기다리는 중 {votes}/{players}" : players > 1 ? $"바로 시작 {votes}/{players}" : "바로 시작";
                skipButton.interactable = !voted;
            }

            UpdatePreview(waves, prep);
            UpdateTeammate();
        }

        void UpdatePreview(WaveManager waves, bool prep)
        {
            var preview = waves.Next.Value;
            bool visible = preview.Wave > 0;
            previewRoot.gameObject.SetActive(visible);
            if (!visible)
                return;

            string label = prep ? "다음 웨이브" : "이번 웨이브";
            string tag = preview.Type switch
            {
                WaveType.Rush => " <color=#FF6B5A>러시!</color>",
                WaveType.Boss => " <color=#FFD166>보스!</color>",
                _ => "",
            };
            previewTitle.text = label + tag;

            if (!m_HasShownPreview || !preview.Equals(m_ShownPreview))
            {
                m_HasShownPreview = true;
                m_ShownPreview = preview;
                for (int i = 0; i < 3; i++)
                {
                    int count = preview[(Element)i];
                    elementGroups[i].SetActive(count > 0);
                    elementCounts[i].text = $"×{count}";
                }
                bossGroup.SetActive(preview.HasBoss);
                var recommended = waves.RecommendedElement;
                recommendText.text = recommended.HasValue
                    ? $"추천: <color=#{ColorUtility.ToHtmlStringRGB(ElementChart.Color(recommended.Value))}>{ElementChart.Name(recommended.Value)}</color> 몬스터"
                    : "";
            }
        }

        void UpdateTeammate()
        {
            var local = PlayerController.Local;
            PlayerController mate = null;
            foreach (var player in PlayerController.All)
            {
                if (player != local)
                    mate = player;
            }
            if (teammateIcon != null)
            {
                teammateIcon.gameObject.SetActive(mate != null);
                if (mate != null && mate.PlayerIndex.Value < chefSprites.Length)
                    teammateIcon.sprite = chefSprites[mate.PlayerIndex.Value];
            }
            if (mate == null)
            {
                teammateText.text = "동료: 없음 (혼자 플레이)";
                return;
            }
            var travel = mate.GetComponent<PlayerTravel>();
            var map = travel.IsTraveling.Value ? MapId.None : travel.CurrentMap.Value;
            string where = map == MapId.Defense ? "<color=#8FE38F>방어 맵</color>"
                : map == MapId.Kitchen ? "<color=#FFB86B>주방 맵</color>" : "이동 중…";
            teammateText.text = $"동료({mate.DisplayName}): {where}";
        }

        static int CountBits(byte value)
        {
            int count = 0;
            for (; value != 0; value >>= 1)
                count += value & 1;
            return count;
        }
    }
}
