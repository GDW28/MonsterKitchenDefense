using System.Collections.Generic;
using MonsterKitchen.Defense;
using MonsterKitchen.Game;
using TMPro;
using UnityEngine;

namespace MonsterKitchen.UI
{
    /// <summary>
    /// 화면 가운데 알림(기획서 7.2): 웨이브 시작·클리어, 러시 경보, 보스 웨이브, 식당 피격.
    /// 알림은 웨이브가 바뀔 때(길이 거의 비어 있을 때)만 뜨고, 매 웨이브 뜨는 시작·클리어 알림은 짧게 보여 준다.
    /// 같은 순간에 알림이 둘 오면(클리어 직후 러시 경보 등) 차례로 보여 준다.
    /// </summary>
    public class AnnouncementBanner : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform panel;
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text subtitle;
        [SerializeField] UnityEngine.UI.Image background;
        [Tooltip("러시·보스처럼 중요한 알림을 띄워 두는 시간")]
        [SerializeField] float holdSeconds = 2.2f;
        [Tooltip("매 웨이브 뜨는 시작·클리어 알림을 띄워 두는 시간")]
        [SerializeField] float shortHoldSeconds = 1.3f;
        [Tooltip("다음 알림이 기다리고 있으면 지금 알림을 이만큼만 보여 주고 넘긴다")]
        [SerializeField] float minimumHoldSeconds = 0.9f;

        [Header("식당 피격 알림(방어 맵에 없는 사람에게만)")]
        [SerializeField] CanvasGroup hitAlert;
        [SerializeField] float hitAlertCooldown = 4f;

        const float Fade = 0.25f;
        const float BackgroundAlpha = 0.82f;

        readonly struct Message
        {
            public readonly string Title;
            public readonly string Subtitle;
            public readonly Color Color;
            public readonly bool Important;

            public Message(string title, string subtitle, Color color, bool important)
            {
                Title = title;
                Subtitle = subtitle;
                Color = color;
                Important = important;
            }
        }

        readonly Queue<Message> m_Pending = new();
        float m_Timer = -1f;
        float m_Hold;
        float m_HitTimer = -1f;
        float m_LastHitAlert = -99f;

        public bool IsShowing => m_Timer >= 0f;

        void Awake()
        {
            group.alpha = 0f;
            if (hitAlert != null)
                hitAlert.alpha = 0f;
        }

        void OnEnable()
        {
            WaveManager.Announced += OnAnnounced;
            TeamResources.RestaurantHpChanged += OnRestaurantHp;
            // 지난 판에서 남은 알림은 버린다.
            m_Pending.Clear();
            m_Timer = -1f;
            m_HitTimer = -1f;
            group.alpha = 0f;
            if (hitAlert != null)
                hitAlert.alpha = 0f;
        }

        void OnDisable()
        {
            WaveManager.Announced -= OnAnnounced;
            TeamResources.RestaurantHpChanged -= OnRestaurantHp;
        }

        void OnAnnounced(Announcement type, int wave)
        {
            switch (type)
            {
                case Announcement.WaveStart:
                    Show($"웨이브 {wave}", "먹보몽이 몰려와요!", Palette.Ink, important: false);
                    break;
                case Announcement.RushWarning:
                    Show("러시 경보!", "다음 웨이브는 러시! 둘이 함께 요리하면 납품 보상 2배", Palette.Bad);
                    break;
                case Announcement.RushStart:
                    Show($"러시 웨이브 {wave}!", "지금 납품하면 음식이 2배!", Palette.Bad);
                    break;
                case Announcement.BossStart:
                    // 보스는 웨이브 중간에 나온다. 나올 때는 위쪽 보스 체력바가 커지며 알린다(BossBar).
                    Show("보스 웨이브!", "곧 대식가 킹이 나와요. 속성이 계속 바뀌니 여러 속성을 골고루!", Palette.Hex("8A3FD1"));
                    break;
                case Announcement.WaveCleared:
                    Show($"웨이브 {wave} 클리어!", "정비 시간: 다음 웨이브 속성을 확인하세요", Palette.Good, important: false);
                    break;
            }
        }

        void OnRestaurantHp(int previous, int current)
        {
            if (current >= previous || hitAlert == null || current <= 0)
                return;
            // 방어 맵에 있으면 식당이 흔들리고 피해 숫자가 떠서 바로 보인다. 가운데를 가리지 않게 주방에 있는 사람에게만 띄운다.
            if (DefenseController.LocalPlayerInDefense)
                return;
            if (Time.unscaledTime - m_LastHitAlert < hitAlertCooldown)
                return;
            m_LastHitAlert = Time.unscaledTime;
            m_HitTimer = 0f;
        }

        public void Show(string titleText, string subtitleText, Color color, bool important = true)
        {
            var message = new Message(titleText, subtitleText, color, important);
            if (IsShowing)
                m_Pending.Enqueue(message);
            else
                Begin(message);
        }

        void Begin(Message message)
        {
            title.text = message.Title;
            subtitle.text = message.Subtitle;
            background.color = message.Color.WithAlpha(BackgroundAlpha);
            m_Hold = message.Important ? holdSeconds : shortHoldSeconds;
            m_Timer = 0f;
        }

        void Update()
        {
            if (m_Timer >= 0f)
            {
                m_Timer += Time.unscaledDeltaTime;
                // 기다리는 알림이 있으면 지금 알림은 조금만(최소 minimumHoldSeconds) 보여 주고 넘긴다.
                if (m_Pending.Count > 0)
                    m_Hold = Mathf.Min(m_Hold, Mathf.Max(minimumHoldSeconds, m_Timer - Fade));
                float t = m_Timer;
                float total = m_Hold + Fade * 2f;
                group.alpha = t < Fade ? t / Fade : t < Fade + m_Hold ? 1f : Mathf.Max(0f, 1f - (t - Fade - m_Hold) / Fade);
                float scale = t < Fade ? Mathf.Lerp(0.7f, 1.06f, t / Fade) : t < Fade + 0.15f ? Mathf.Lerp(1.06f, 1f, (t - Fade) / 0.15f) : 1f;
                panel.localScale = new Vector3(scale, scale, 1f);
                if (t > total)
                {
                    m_Timer = -1f;
                    group.alpha = 0f;
                    if (m_Pending.Count > 0)
                        Begin(m_Pending.Dequeue());
                }
            }

            if (hitAlert != null && m_HitTimer >= 0f)
            {
                m_HitTimer += Time.unscaledDeltaTime;
                float blink = Mathf.Abs(Mathf.Sin(m_HitTimer * 7f));
                hitAlert.alpha = m_HitTimer < 1.6f ? 0.4f + blink * 0.6f : Mathf.Max(0f, 1f - (m_HitTimer - 1.6f) * 3f);
                if (m_HitTimer > 2f)
                {
                    m_HitTimer = -1f;
                    hitAlert.alpha = 0f;
                }
            }
        }
    }
}
