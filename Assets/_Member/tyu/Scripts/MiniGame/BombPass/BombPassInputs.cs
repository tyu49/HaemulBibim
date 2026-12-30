using UnityEngine;
using UnityEngine.InputSystem;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    public interface IBombParticipantInput
    {
        Vector2 GetMoveInput();
        bool WantsRun { get; }
        bool ConsumePassPressed();
        void ClearBufferedInput();
    }

    public sealed class LocalKeyboardParticipantInput : MonoBehaviour, IBombParticipantInput
    {
        private Vector2 cachedMove;
        private bool passRequested;

        public bool WantsRun { get; private set; }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                cachedMove = Vector2.zero;
                WantsRun = false;
                return;
            }

            float horizontal = 0f;
            float vertical = 0f;

            if (keyboard.aKey.isPressed) horizontal -= 1f;
            if (keyboard.dKey.isPressed) horizontal += 1f;
            if (keyboard.sKey.isPressed) vertical -= 1f;
            if (keyboard.wKey.isPressed) vertical += 1f;

            Vector2 move = new Vector2(horizontal, vertical);
            cachedMove = move.sqrMagnitude > 1f ? move.normalized : move;

            WantsRun = keyboard.shiftKey.isPressed;

            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                passRequested = true;
            }
        }

        public Vector2 GetMoveInput()
        {
            return cachedMove;
        }

        public bool ConsumePassPressed()
        {
            if (!passRequested)
                return false;

            passRequested = false;
            return true;
        }

        public void ClearBufferedInput()
        {
            passRequested = false;
        }
    }

    public sealed class DummyParticipantInput : MonoBehaviour, IBombParticipantInput
    {
        public bool WantsRun => false;

        public Vector2 GetMoveInput()
        {
            return Vector2.zero;
        }

        public bool ConsumePassPressed()
        {
            return false;
        }

        public void ClearBufferedInput()
        {
        }
    }
}
