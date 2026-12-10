using MonsterKitchen.Defense;
using MonsterKitchen.Game;
using MonsterKitchen.Player;
using MonsterKitchen.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.UI
{
    /// <summary>
    /// 주방에 있을 때 방어 맵 상황을 작은 화면으로 보여 준다(따로 비추는 카메라 → 텍스처).
    /// 남은 적, 식당 체력, 식당이 공격받으면 테두리가 빨갛게 깜빡인다.
    /// </summary>
    public class MinimapView : MonoBehaviour
    {
        [SerializeField] GameObject root;
        [SerializeField] RawImage view;
        [SerializeField] Camera minimapCamera;
        [SerializeField] Image frame;
        [SerializeField] TMP_Text status;
        [SerializeField] Vector2Int resolution = new(576, 324);

        RenderTexture m_Texture;
        float m_HitFlash;

        void Awake()
        {
            m_Texture = new RenderTexture(resolution.x, resolution.y, 16, RenderTextureFormat.ARGB32) { name = "Minimap" };
            minimapCamera.targetTexture = m_Texture;
            minimapCamera.enabled = false;
            view.texture = m_Texture;
            var defense = MapArea.Find(MapId.Defense);
            if (defense != null)
                minimapCamera.transform.position = defense.transform.position + new Vector3(0f, 0f, -10f);
        }

        void OnDestroy()
        {
            if (m_Texture != null)
                m_Texture.Release();
        }

        void OnEnable() => TeamResources.RestaurantHpChanged += OnHp;
        void OnDisable()
        {
            TeamResources.RestaurantHpChanged -= OnHp;
            if (minimapCamera != null)
                minimapCamera.enabled = false;
        }

        void OnHp(int previous, int current)
        {
            if (current < previous)
                m_HitFlash = 1f;
        }

        void Update()
        {
            var local = PlayerController.Local;
            var game = GameManager.Instance;
            bool visible = local != null && game != null && game.CurrentPhase == GamePhase.Playing
                && local.GetComponent<PlayerTravel>().CurrentMap.Value == MapId.Kitchen;
            if (root.activeSelf != visible)
                root.SetActive(visible);
            // 보이지 않을 때는 카메라를 꺼서 그리는 비용을 아낀다.
            minimapCamera.enabled = visible;
            if (!visible)
                return;

            var team = TeamResources.Instance;
            var waves = WaveManager.Instance;
            int hp = team != null ? team.RestaurantHp.Value : 0;
            int enemies = Enemy.Active.Count;
            string waveState = waves != null && waves.State.Value == WaveState.Prep
                ? $"정비 시간 {Mathf.CeilToInt(waves.PrepSecondsLeft)}초"
                : $"적 {enemies}마리";
            status.text = $"방어 맵  ·  {waveState}  ·  식당 {hp}/{(team != null ? team.RestaurantMaxHp.Value : 0)}";

            m_HitFlash = Mathf.MoveTowards(m_HitFlash, 0f, Time.unscaledDeltaTime * 0.8f);
            float blink = m_HitFlash > 0f ? Mathf.Abs(Mathf.Sin(Time.unscaledTime * 10f)) * m_HitFlash : 0f;
            frame.color = Color.Lerp(new Color(0.17f, 0.11f, 0.13f, 0.92f), Palette.Bad, blink);
        }
    }
}
