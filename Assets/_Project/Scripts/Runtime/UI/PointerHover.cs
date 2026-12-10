using UnityEngine;
using UnityEngine.EventSystems;

namespace MonsterKitchen.UI
{
    /// <summary>마우스가 이 UI 위에 올라가 있는지 알려 준다(설명 풍선처럼 올렸을 때만 보이는 UI에 쓴다).</summary>
    public class PointerHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public bool IsOver { get; private set; }

        void OnDisable() => IsOver = false;

        public void OnPointerEnter(PointerEventData eventData) => IsOver = true;
        public void OnPointerExit(PointerEventData eventData) => IsOver = false;
    }
}
