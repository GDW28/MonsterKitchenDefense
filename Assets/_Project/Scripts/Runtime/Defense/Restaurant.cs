using MonsterKitchen.Effects;
using MonsterKitchen.Game;
using UnityEngine;

namespace MonsterKitchen.Defense
{
    /// <summary>식당 건물. 적이 도착해 체력이 깎이면 흔들리고 붉게 번쩍인다.</summary>
    public class Restaurant : MonoBehaviour
    {
        public static Restaurant Instance { get; private set; }

        [SerializeField] SpriteRenderer building;

        Vector3 m_BasePosition;
        float m_Shake;

        void Awake()
        {
            Instance = this;
            m_BasePosition = building.transform.localPosition;
        }

        void OnEnable() => TeamResources.RestaurantHpChanged += OnHpChanged;
        void OnDisable() => TeamResources.RestaurantHpChanged -= OnHpChanged;

        void OnHpChanged(int previous, int current)
        {
            if (current >= previous)
                return;
            int lost = previous - current;
            m_Shake = Mathf.Min(1f, 0.5f + lost * 0.1f);
            FxSystem.Text(transform.position + new Vector3(0f, 2.6f, 0f), $"-{lost}", Palette.Bad, 4.5f, 1f);
            FxSystem.Burst(transform.position + new Vector3(-1f, 1f, 0f), Palette.Bad, 1.2f);
            if (World.CameraController.Instance != null && DefenseController.LocalPlayerInDefense)
                World.CameraController.Instance.Shake(lost >= 5 ? 0.8f : 0.25f);
        }

        void LateUpdate()
        {
            m_Shake = Mathf.MoveTowards(m_Shake, 0f, Time.deltaTime * 2.5f);
            float s = m_Shake * m_Shake;
            building.transform.localPosition = m_BasePosition + new Vector3(Mathf.Sin(Time.time * 60f) * 0.08f * s, 0f, 0f);
            building.color = Color.Lerp(Color.white, new Color(1f, 0.45f, 0.45f), s);
        }
    }
}
