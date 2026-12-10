using UnityEngine;
using UnityEngine.InputSystem;

namespace MonsterKitchen.Player
{
    /// <summary>
    /// 로컬 플레이어의 입력을 한 프레임 단위로 모아 둔다.
    /// 자동 테스트에서는 <see cref="Scripted"/>를 켜서 키보드 대신 코드로 입력을 넣는다.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerInputReader : MonoBehaviour
    {
        /// <summary>채팅 입력창 등에 글자를 입력하는 중이면 게임 조작을 막는다.</summary>
        public static bool IsTyping { get; set; }

        public Vector2 Move { get; private set; }
        /// <summary>Space: 집기 / 내려놓기 / 조리 도구에 넣기</summary>
        public bool InteractPressed { get; private set; }
        /// <summary>E 누르고 있기: 도마에서 손질</summary>
        public bool ChopHeld { get; private set; }
        /// <summary>포털 위에서 F: 다른 맵으로 이동</summary>
        public bool PortalPressed { get; private set; }
        /// <summary>Q: 응원하기(방어 맵 스킬)</summary>
        public bool Skill1Pressed { get; private set; }
        /// <summary>E 누름: 다 같이 힘내!(방어 맵 스킬, 주방에서는 손질 키)</summary>
        public bool Skill2Pressed { get; private set; }

        public bool Scripted { get; set; }
        public Vector2 ScriptedMove { get; set; }
        public bool ScriptedChop { get; set; }
        bool m_QueuedInteract;
        bool m_QueuedPortal;
        bool m_QueuedSkill1;
        bool m_QueuedSkill2;

        public void QueueInteract() => m_QueuedInteract = true;
        public void QueuePortal() => m_QueuedPortal = true;
        public void QueueSkill(int index)
        {
            if (index == 1) m_QueuedSkill1 = true;
            else m_QueuedSkill2 = true;
        }

        void Update()
        {
            if (Scripted)
            {
                Move = Vector2.ClampMagnitude(ScriptedMove, 1f);
                ChopHeld = ScriptedChop;
                InteractPressed = m_QueuedInteract;
                PortalPressed = m_QueuedPortal;
                Skill1Pressed = m_QueuedSkill1;
                Skill2Pressed = m_QueuedSkill2;
                m_QueuedInteract = m_QueuedPortal = m_QueuedSkill1 = m_QueuedSkill2 = false;
                return;
            }

            var keyboard = Keyboard.current;
            if (keyboard == null || IsTyping || !Application.isFocused)
            {
                Move = Vector2.zero;
                ChopHeld = InteractPressed = PortalPressed = Skill1Pressed = Skill2Pressed = false;
                return;
            }

            var move = Vector2.zero;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;
            Move = move.sqrMagnitude > 1f ? move.normalized : move;

            InteractPressed = keyboard.spaceKey.wasPressedThisFrame;
            ChopHeld = keyboard.eKey.isPressed;
            PortalPressed = keyboard.fKey.wasPressedThisFrame;
            Skill1Pressed = keyboard.qKey.wasPressedThisFrame;
            Skill2Pressed = keyboard.eKey.wasPressedThisFrame;
        }
    }
}
