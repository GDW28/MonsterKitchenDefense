using MonsterKitchen.Data;
using UnityEngine;

namespace MonsterKitchen.Kitchen
{
    /// <summary>요리사가 손에 든 물건을 몸 앞에 그린다(상대 화면에도 보인다).</summary>
    public class HeldItemVisual : MonoBehaviour
    {
        [SerializeField] PlayerCarry carry;
        [SerializeField] SpriteRenderer item;
        [SerializeField] Transform follow;

        ItemType m_Shown = (ItemType)255;
        float m_Pop;
        Vector3 m_Base;

        void Awake()
        {
            m_Base = item.transform.localPosition;
        }

        void LateUpdate()
        {
            if (carry == null || !carry.IsSpawned)
                return;
            var held = carry.Held.Value;
            if (held != m_Shown)
            {
                m_Shown = held;
                var catalog = GameDatabase.Current != null ? GameDatabase.Current.items : null;
                item.sprite = catalog != null ? catalog.World(held) : null;
                item.enabled = held != ItemType.None;
                m_Pop = 1f;
            }
            m_Pop = Mathf.MoveTowards(m_Pop, 0f, Time.deltaTime * 5f);
            float s = 1f + Mathf.Sin(m_Pop * Mathf.PI) * 0.35f;
            item.transform.localScale = new Vector3(s, s, 1f);
            // 몸이 흔들리는 만큼 같이 흔들린다.
            item.transform.localPosition = m_Base + (follow != null ? follow.localPosition : Vector3.zero);
        }
    }
}
