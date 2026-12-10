using MonsterKitchen.Data;
using MonsterKitchen.Defense;
using MonsterKitchen.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.UI
{
    /// <summary>
    /// 보스(대식가 킹)가 나오면 화면 위쪽에 큰 체력바, 지금 속성, 다음 속성까지 남은 시간을 보여 준다.
    /// 보스는 웨이브 중간(적이 길에 가득할 때) 나오므로, 가운데 알림 대신 이 체력바가 크게 튀어나오며
    /// "등장!"을 보여 주고 화면을 흔든다(싸움을 가리지 않게).
    /// </summary>
    public class BossBar : MonoBehaviour
    {
        [SerializeField] GameObject root;
        [SerializeField] RectTransform fill;
        [SerializeField] Image fillImage;
        [SerializeField] Image elementIcon;
        [SerializeField] TMP_Text nameText;
        [SerializeField] TMP_Text cycleText;
        [Tooltip("속성 순서: 불, 물, 풀")]
        [SerializeField] Sprite[] elementIcons = new Sprite[3];
        [Tooltip("처음 나올 때 이름 자리에 '등장!'을 보여 주는 시간")]
        [SerializeField] float introSeconds = 2.6f;

        static readonly Color NameColor = Palette.Hex("FFD166");

        Enemy m_Boss;

        public bool IsShowing => root.activeSelf;
        int m_ShownElement = -1;
        float m_ElementChangedAt;
        float m_ShownRatio = 1f;
        string m_Name = "대식가 킹";
        float m_IntroTimer = -1f;

        void OnEnable()
        {
            Enemy.AnySpawned += OnEnemySpawned;
            root.SetActive(false);
        }

        void OnDisable() => Enemy.AnySpawned -= OnEnemySpawned;

        void OnEnemySpawned(Enemy enemy)
        {
            if (enemy.Kind.Value != EnemyKind.Boss)
                return;
            m_Boss = enemy;
            m_ShownElement = -1;
            m_ShownRatio = 1f;
            // 동굴에서 막 나왔을 때만 등장 연출을 한다(게임 중간에 다시 들어온 사람에게는 체력바만 보인다).
            var route = PathRoute.Main;
            bool fresh = route == null || ((Vector2)(enemy.transform.position - route.Start)).sqrMagnitude < 1f;
            m_IntroTimer = fresh ? 0f : -1f;
            root.transform.localScale = Vector3.one;
            if (fresh && CameraController.Instance != null && DefenseController.LocalPlayerInDefense)
                CameraController.Instance.Shake(0.6f);
        }

        void Update()
        {
            bool alive = m_Boss != null && m_Boss.IsSpawned;
            if (root.activeSelf != alive)
                root.SetActive(alive);
            if (!alive)
                return;

            int element = (int)m_Boss.ElementType.Value;
            if (element != m_ShownElement)
            {
                m_ShownElement = element;
                m_ElementChangedAt = Time.time;
                elementIcon.sprite = elementIcons[element];
                fillImage.color = ElementChart.Color((Element)element);
                var definition = m_Boss.Definition;
                m_Name = definition != null ? definition.displayName : "대식가 킹";
            }
            UpdateIntro();

            m_ShownRatio = Mathf.Lerp(m_ShownRatio, m_Boss.HpRatio, 1f - Mathf.Exp(-8f * Time.deltaTime));
            fill.anchorMax = new Vector2(Mathf.Max(0.001f, m_ShownRatio), 1f);

            var def = m_Boss.Definition;
            if (def != null && def.elementCycleSeconds > 0f)
            {
                float left = Mathf.Max(0f, def.elementCycleSeconds - (Time.time - m_ElementChangedAt));
                var next = (Element)((element + 1) % ElementChart.Count);
                var counter = ElementChart.CounterOf((Element)element);
                cycleText.text = $"지금 <color=#{Hex((Element)element)}>{ElementChart.Name((Element)element)}</color> → 유리: <color=#{Hex(counter)}>{ElementChart.Name(counter)}</color>   ·   {Mathf.CeilToInt(left)}초 뒤 {ElementChart.Name(next)}";
            }
        }

        /// <summary>체력바가 0.6배에서 1.15배로 튀어나왔다 제자리로 오고, 이름 자리에 "○○ 등장!"이 깜빡인다.</summary>
        void UpdateIntro()
        {
            if (m_IntroTimer < 0f)
            {
                nameText.text = m_Name;
                nameText.color = NameColor;
                return;
            }
            m_IntroTimer += Time.unscaledDeltaTime;
            float t = m_IntroTimer;
            float scale = t < 0.18f ? Mathf.Lerp(0.6f, 1.15f, t / 0.18f)
                : t < 0.4f ? Mathf.Lerp(1.15f, 1f, (t - 0.18f) / 0.22f) : 1f;
            root.transform.localScale = new Vector3(scale, scale, 1f);
            nameText.text = $"{m_Name} 등장!";
            nameText.color = Color.Lerp(Color.white, NameColor, Mathf.PingPong(t * 4f, 1f));
            if (t >= introSeconds)
            {
                m_IntroTimer = -1f;
                root.transform.localScale = Vector3.one;
            }
        }

        static string Hex(Element element) => ColorUtility.ToHtmlStringRGB(ElementChart.Color(element));
    }
}
