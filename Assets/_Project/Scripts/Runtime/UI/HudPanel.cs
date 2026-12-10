using MonsterKitchen.Data;
using MonsterKitchen.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.UI
{
    /// <summary>
    /// 어느 맵에 있든 항상 보이는 정보(기획서 7.2): 식당 체력(왼쪽 위), 음식 재고(아래).
    /// </summary>
    public class HudPanel : MonoBehaviour
    {
        [Header("식당 체력")]
        [SerializeField] TMP_Text hpText;
        [SerializeField] Image hpFill;
        [SerializeField] RectTransform hpRoot;

        [Header("음식 재고 (불, 물, 풀)")]
        [SerializeField] TMP_Text[] stockTexts = new TMP_Text[3];
        [SerializeField] RectTransform[] stockIcons = new RectTransform[3];

        int m_LastHp = -1;
        FoodStock m_LastStock;
        float m_HpShake;
        readonly float[] m_StockPop = new float[3];

        void Update()
        {
            var team = TeamResources.Instance;
            if (team == null || !team.IsSpawned)
                return;

            int hp = team.RestaurantHp.Value;
            int max = Mathf.Max(1, team.RestaurantMaxHp.Value);
            if (hp != m_LastHp)
            {
                if (m_LastHp >= 0 && hp < m_LastHp)
                    m_HpShake = 1f;
                m_LastHp = hp;
                hpText.text = $"{hp}/{max}";
            }
            float ratio = (float)hp / max;
            // 둥근 막대가 찌그러지지 않도록 채우기 대신 오른쪽 앵커를 움직인다.
            var fillRect = hpFill.rectTransform;
            float shown = Mathf.Lerp(fillRect.anchorMax.x, ratio, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            fillRect.anchorMax = new Vector2(Mathf.Max(0.001f, shown), 1f);
            hpFill.enabled = shown > 0.02f;
            hpFill.color = ratio > 0.5f ? Palette.Good : ratio > 0.25f ? Palette.Hex("FFB347") : Palette.Bad;
            m_HpShake = Mathf.MoveTowards(m_HpShake, 0f, Time.unscaledDeltaTime * 2.5f);
            hpRoot.anchoredPosition = new Vector2(Mathf.Sin(Time.unscaledTime * 50f) * 8f * m_HpShake * m_HpShake, hpRoot.anchoredPosition.y);

            var stock = team.Stock.Value;
            for (int i = 0; i < 3; i++)
            {
                var element = (Element)i;
                if (stock[element] != m_LastStock[element])
                {
                    if (stock[element] > m_LastStock[element])
                        m_StockPop[i] = 1f;
                    stockTexts[i].text = stock[element].ToString();
                }
                m_StockPop[i] = Mathf.MoveTowards(m_StockPop[i], 0f, Time.unscaledDeltaTime * 3f);
                float s = 1f + Mathf.Sin(m_StockPop[i] * Mathf.PI) * 0.35f;
                stockIcons[i].localScale = new Vector3(s, s, 1f);
            }
            m_LastStock = stock;
        }

        void OnEnable()
        {
            m_LastHp = -1;
            m_LastStock = new FoodStock(-1, -1, -1);
        }
    }
}
