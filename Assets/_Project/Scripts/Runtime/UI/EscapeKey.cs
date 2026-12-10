using UnityEngine;
using UnityEngine.InputSystem;

namespace MonsterKitchen.UI
{
    /// <summary>
    /// Esc 한 번에 한 곳만 반응하도록(설정 창 닫기와 메뉴 열기가 동시에 일어나지 않게) 처리한다.
    /// </summary>
    public static class EscapeKey
    {
        static int s_ConsumedFrame = -1;

        public static bool PressedThisFrame => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

        /// <summary>이번 프레임의 Esc를 아직 아무도 쓰지 않았으면 내가 쓰고 true를 돌려준다.</summary>
        public static bool TryConsume()
        {
            if (!PressedThisFrame || s_ConsumedFrame == Time.frameCount)
                return false;
            s_ConsumedFrame = Time.frameCount;
            return true;
        }
    }
}
