using MonsterKitchen.Player;
using UnityEngine;

namespace MonsterKitchen.Chat
{
    /// <summary>말하고 있는 요리사의 머리 위에 마이크 아이콘을 띄운다(기획서 3.7).</summary>
    public class SpeakingIndicator : MonoBehaviour
    {
        [SerializeField] PlayerController player;
        [SerializeField] SpriteRenderer icon;

        float m_Show;
        Vector3 m_BaseScale;

        void Awake()
        {
            m_BaseScale = icon.transform.localScale;
        }

        void LateUpdate()
        {
            bool speaking = player.IsSpawned && VoiceChat.Instance != null && VoiceChat.Instance.IsSpeaking(player.PlayerIndex.Value);
            m_Show = Mathf.MoveTowards(m_Show, speaking ? 1f : 0f, Time.deltaTime * 8f);
            icon.enabled = m_Show > 0.01f;
            float pulse = speaking ? 1f + Mathf.Sin(Time.time * 12f) * 0.08f : 1f;
            icon.transform.localScale = m_BaseScale * (m_Show * pulse);
        }
    }
}
