using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MonsterKitchen.UI
{
    /// <summary>버튼에 마우스를 올리면 살짝 커지고 누르면 눌리는 느낌을 준다.</summary>
    [RequireComponent(typeof(Selectable))]
    public class UIButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] float hoverScale = 1.05f;
        [SerializeField] float pressScale = 0.95f;
        [SerializeField] float speed = 18f;

        Selectable m_Selectable;
        bool m_Hover;
        bool m_Pressed;

        public static event System.Action Clicked;

        void Awake()
        {
            m_Selectable = GetComponent<Selectable>();
            if (m_Selectable is Button button)
                button.onClick.AddListener(() => Clicked?.Invoke());
        }

        void OnDisable()
        {
            m_Hover = m_Pressed = false;
            transform.localScale = Vector3.one;
        }

        public void OnPointerEnter(PointerEventData eventData) => m_Hover = true;
        public void OnPointerExit(PointerEventData eventData) => m_Hover = m_Pressed = false;
        public void OnPointerDown(PointerEventData eventData) => m_Pressed = true;
        public void OnPointerUp(PointerEventData eventData) => m_Pressed = false;

        void Update()
        {
            float target = 1f;
            if (m_Selectable.IsInteractable())
                target = m_Pressed ? pressScale : m_Hover ? hoverScale : 1f;
            float scale = Mathf.Lerp(transform.localScale.x, target, 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
