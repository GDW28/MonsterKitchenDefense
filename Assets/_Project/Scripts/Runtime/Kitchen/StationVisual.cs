using MonsterKitchen.Data;
using MonsterKitchen.Effects;
using UnityEngine;

namespace MonsterKitchen.Kitchen
{
    /// <summary>
    /// 주방 시설 표시: 위에 놓인 물건, 손질/조리 진행 막대, 타기 직전 경고, 내가 조작할 시설 강조, 조리 중 김.
    /// </summary>
    public class StationVisual : MonoBehaviour
    {
        [SerializeField] KitchenStation station;
        [SerializeField] SpriteRenderer body;
        [SerializeField] SpriteRenderer itemOnTop;
        [SerializeField] SpriteRenderer secondItem;
        [SerializeField] Transform progressRoot;
        [SerializeField] SpriteRenderer progressFill;
        [SerializeField] SpriteRenderer warning;
        [SerializeField] float progressWidth = 0.78f;

        ItemType m_ShownItem = (ItemType)255;
        int m_ShownCount = -1;
        float m_Highlight;
        float m_Pop;
        float m_SteamTimer;
        Vector3 m_ItemBase;

        void Awake()
        {
            if (itemOnTop != null)
                m_ItemBase = itemOnTop.transform.localPosition;
        }

        void OnEnable() => KitchenStation.Delivered += OnDelivered;
        void OnDisable() => KitchenStation.Delivered -= OnDelivered;

        void OnDelivered(KitchenStation who, ItemType dish, int reward)
        {
            if (who != station)
                return;
            var element = ItemInfo.DishElement(dish);
            var color = ElementChart.Color(element);
            FxSystem.Burst(station.InteractPoint + Vector3.up * 0.3f, color, 1.2f);
            string text = reward > 1 ? $"{ElementChart.Name(element)} 음식 +{reward}  (러시 2배!)" : $"{ElementChart.Name(element)} 음식 +{reward}";
            FxSystem.Text(station.InteractPoint + Vector3.up * 1.1f, text, color, 3.2f, 1.2f);
            m_Pop = 1f;
        }

        void LateUpdate()
        {
            if (station == null || !station.IsSpawned)
                return;

            var item = station.Item.Value;
            int count = station.Count.Value;
            if (item != m_ShownItem || count != m_ShownCount)
            {
                if (item != m_ShownItem && item != ItemType.None)
                    m_Pop = Mathf.Max(m_Pop, 0.6f);
                m_ShownItem = item;
                m_ShownCount = count;
                RefreshItem(item, count);
            }

            UpdateProgress(item);
            UpdateHighlight();
            UpdateEffects(item);
        }

        void RefreshItem(ItemType item, int count)
        {
            if (itemOnTop == null)
                return;
            var catalog = GameDatabase.Current != null ? GameDatabase.Current.items : null;
            bool plateWithVeg = station.Type == StationType.Plate && item == ItemType.ChoppedVeg;
            itemOnTop.sprite = catalog != null ? catalog.World(item) : null;
            itemOnTop.enabled = item != ItemType.None;
            if (secondItem != null)
            {
                // 접시에 채소가 2개 이상이면 하나 더 그려 쌓인 느낌을 준다.
                secondItem.sprite = itemOnTop.sprite;
                secondItem.enabled = plateWithVeg && count >= 2;
            }
            itemOnTop.transform.localPosition = m_ItemBase + (plateWithVeg ? new Vector3(-0.12f, 0f, 0f) : Vector3.zero);
        }

        void UpdateProgress(ItemType item)
        {
            if (progressRoot == null)
                return;
            bool chopping = station.Type == StationType.Board && ItemInfo.IsRaw(item) && station.Progress.Value > 0f;
            bool cooking = station.IsCooking;
            bool overcooking = station.IsOvercooking;
            bool show = chopping || cooking || overcooking;
            progressRoot.gameObject.SetActive(show);
            if (warning != null)
                warning.enabled = overcooking && station.Progress.Value > 0.35f;
            if (!show)
                return;

            float ratio = Mathf.Clamp01(station.Progress.Value);
            progressFill.size = new Vector2(Mathf.Max(0.02f, progressWidth * ratio), progressFill.size.y);
            progressFill.transform.localPosition = new Vector3(-progressWidth * (1f - ratio) * 0.5f, 0f, 0f);
            if (overcooking)
            {
                // 빨리 꺼내라는 뜻으로 빨갛게 깜빡인다.
                float blink = 0.6f + Mathf.Sin(Time.time * (8f + ratio * 14f)) * 0.4f;
                progressFill.color = Color.Lerp(Palette.Hex("FFB347"), Palette.Bad, ratio) * new Color(1f, 1f, 1f, blink);
                if (warning != null)
                    warning.transform.localScale = Vector3.one * (0.42f + Mathf.Sin(Time.time * 12f) * 0.05f);
            }
            else
            {
                progressFill.color = chopping ? Palette.Hex("FFD166") : Palette.Good;
            }
        }

        void UpdateHighlight()
        {
            bool targeted = PlayerCarry.LocalTarget == station;
            m_Highlight = Mathf.MoveTowards(m_Highlight, targeted ? 1f : 0f, Time.deltaTime * 8f);
            m_Pop = Mathf.MoveTowards(m_Pop, 0f, Time.deltaTime * 4f);
            float glow = 1f + m_Highlight * (0.14f + Mathf.Sin(Time.time * 6f) * 0.04f);
            body.color = new Color(glow, glow, glow * 0.96f, 1f);
            if (itemOnTop != null)
            {
                float s = 1f + Mathf.Sin(m_Pop * Mathf.PI) * 0.3f;
                itemOnTop.transform.localScale = new Vector3(s, s, 1f);
            }
        }

        void UpdateEffects(ItemType item)
        {
            if (!station.IsCooker || item == ItemType.None)
                return;
            m_SteamTimer -= Time.deltaTime;
            if (m_SteamTimer > 0f)
                return;
            bool burnt = item == ItemType.Burnt;
            m_SteamTimer = burnt ? 0.35f : station.IsOvercooking ? 0.25f : 0.45f;
            var position = station.InteractPoint + new Vector3(Random.Range(-0.25f, 0.25f), 0.35f, 0f);
            if (burnt || station.IsOvercooking)
                FxSystem.Poof(position, burnt ? 0.45f : 0.3f);
            else
                FxSystem.Glow(position, station.Type == StationType.Grill ? new Color(1f, 0.6f, 0.3f, 0.6f) : new Color(1f, 1f, 1f, 0.5f), 0.45f, 0.6f);
        }
    }
}
