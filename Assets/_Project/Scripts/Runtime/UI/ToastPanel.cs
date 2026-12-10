using System.Collections.Generic;
using MonsterKitchen.Network;
using TMPro;
using UnityEngine;

namespace MonsterKitchen.UI
{
    /// <summary>
    /// 화면 위쪽에 잠깐 떴다 사라지는 안내 문구(접속 실패, 동료 참가 등).
    /// </summary>
    public class ToastPanel : MonoBehaviour
    {
        public static ToastPanel Instance { get; private set; }

        [SerializeField] CanvasGroup group;
        [SerializeField] TMP_Text label;
        [SerializeField] float showSeconds = 2.6f;
        [SerializeField] float fadeSeconds = 0.3f;

        readonly Queue<string> m_Queue = new();
        float m_Timer;
        bool m_Showing;

        void Awake()
        {
            Instance = this;
            group.alpha = 0f;
        }

        void OnEnable()
        {
            if (ConnectionManager.Instance != null)
                ConnectionManager.Instance.Notice += Show;
        }

        void Start()
        {
            // ConnectionManager가 이 컴포넌트보다 늦게 Awake된 경우를 대비해 다시 구독한다.
            if (ConnectionManager.Instance != null)
            {
                ConnectionManager.Instance.Notice -= Show;
                ConnectionManager.Instance.Notice += Show;
            }
        }

        void OnDisable()
        {
            if (ConnectionManager.Instance != null)
                ConnectionManager.Instance.Notice -= Show;
        }

        /// <summary>할 수 없는 행동을 알릴 때(효과음도 함께 낸다)</summary>
        public static event System.Action ErrorShown;

        public static void PostError(string message)
        {
            Post(message);
            ErrorShown?.Invoke();
        }

        public static void Post(string message)
        {
            if (Instance != null)
                Instance.Show(message);
            else
                GameLog.Info("Toast: " + message);
        }

        public void Show(string message)
        {
            if (string.IsNullOrEmpty(message))
                return;
            GameLog.Info("Toast: " + message.Replace('\n', ' '));
            if (m_Queue.Count > 3)
                m_Queue.Dequeue();
            m_Queue.Enqueue(message);
        }

        void Update()
        {
            if (!m_Showing)
            {
                if (m_Queue.Count == 0)
                    return;
                label.text = m_Queue.Dequeue();
                m_Timer = 0f;
                m_Showing = true;
            }

            m_Timer += Time.unscaledDeltaTime;
            float total = showSeconds + fadeSeconds * 2f;
            if (m_Timer < fadeSeconds)
                group.alpha = m_Timer / fadeSeconds;
            else if (m_Timer < fadeSeconds + showSeconds)
                group.alpha = 1f;
            else if (m_Timer < total)
                group.alpha = 1f - (m_Timer - fadeSeconds - showSeconds) / fadeSeconds;
            else
            {
                group.alpha = 0f;
                m_Showing = false;
            }
        }
    }
}
