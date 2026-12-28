using UnityEngine;
#if ENABLE_INPUT_SYSTEM && HAS_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MultiplayerLobbyTest
{
    /// <summary>
    /// Unity 6.7 LTS의 기본 New Input System과 Legacy Input Manager를 모두 지원하는 입력 헬퍼입니다.
    /// </summary>
    public static class PlayerInputHelper
    {
        public static Vector2 GetMoveInput()
        {
#if ENABLE_INPUT_SYSTEM && HAS_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                float x = 0f;
                float y = 0f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) x -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) x += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) y -= 1f;
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) y += 1f;
                return new Vector2(x, y).normalized;
            }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
            float lx = Input.GetAxisRaw("Horizontal");
            float ly = Input.GetAxisRaw("Vertical");
            return new Vector2(lx, ly).normalized;
#else
            return Vector2.zero;
#endif
        }
    }
}
