using UnityEngine;
using UnityEngine.InputSystem;

namespace HaemulBibim.OfficeEscape
{
    /// <summary>폭탄돌리기와 같은 조작: WASD로 움직이고 Space로 버튼을 누른다. 화면 위쪽이 W다. 내 캐릭터에서만 켠다.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(OfficePlayer))]
    public sealed class OfficePlayerInput : MonoBehaviour
    {
        private OfficePlayer player;

        private void Awake() => player = GetComponent<OfficePlayer>();

        private void OnDisable() => player.SetMove(Vector3.zero);

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            Camera view = Camera.main;
            if (keyboard == null || !view || !Application.isFocused)
            {
                player.SetMove(Vector3.zero);
                return;
            }

            float x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
            float y = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            Vector3 right = view.transform.right;
            Vector3 up = Vector3.Cross(right, Vector3.up);
            player.SetMove(right * x + up * y);
            if (keyboard.spaceKey.wasPressedThisFrame) player.PressButton();
        }
    }
}
