using UnityEngine;
using UnityEngine.InputSystem;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public interface IFiveSecondActionInput
    {
        bool ConsumeSpacePressed();
        void ClearBufferedInput();
    }

    public sealed class LocalSpaceInputSource : MonoBehaviour, IFiveSecondActionInput
    {
        private bool spacePressedBuffered;

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                spacePressedBuffered = true;
            }
        }

        public bool ConsumeSpacePressed()
        {
            if (!spacePressedBuffered)
                return false;

            spacePressedBuffered = false;
            return true;
        }

        public void ClearBufferedInput()
        {
            spacePressedBuffered = false;
        }
    }
}
