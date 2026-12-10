using UnityEngine;

namespace MonsterKitchen.UI
{
    /// <summary>화면 전체를 잠깐 어둡게 했다가 밝히는 효과(포털 이동 등).</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ScreenFader : MonoBehaviour
    {
        static ScreenFader s_Instance;

        CanvasGroup m_Group;
        float m_Target;
        float m_Speed = 4f;

        void Awake()
        {
            s_Instance = this;
            m_Group = GetComponent<CanvasGroup>();
            m_Group.alpha = 0f;
            m_Group.blocksRaycasts = false;
            m_Group.interactable = false;
        }

        public static void FadeOut(float seconds) => Set(1f, seconds);
        public static void FadeIn(float seconds) => Set(0f, seconds);

        static void Set(float target, float seconds)
        {
            if (s_Instance == null)
                return;
            s_Instance.m_Target = target;
            s_Instance.m_Speed = seconds <= 0f ? 1000f : 1f / seconds;
        }

        void Update()
        {
            m_Group.alpha = Mathf.MoveTowards(m_Group.alpha, m_Target, m_Speed * Time.unscaledDeltaTime);
        }
    }
}
