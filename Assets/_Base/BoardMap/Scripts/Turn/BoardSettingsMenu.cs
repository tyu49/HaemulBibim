using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    // 다른 참가자의 턴과 타이머는 로컬 설정창과 무관하게 계속 진행한다.
    [DefaultExecutionOrder(-100)]
    public sealed class BoardSettingsMenu : MonoBehaviour
    {
        [SerializeField] private GameObject overlay;
        [SerializeField] private Button back;
        [SerializeField] private EmotePanel emotes;
        private GameObject previousSelection;
        private static BoardSettingsMenu current;
        public static bool IsOpen => current && current.overlay.activeInHierarchy;

        private void Awake()
        {
            overlay.SetActive(false);
            back.onClick.AddListener(Close);
        }

        private void OnDisable()
        {
            if (current == this) Close();
        }

        private void Update()
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
            if (current == this)
            {
                Close();
                return;
            }

            // 이모트나 말풍선 목록을 접는 Esc가 설정까지 열지 않게 한다.
            if (emotes && emotes.isActiveAndEnabled && emotes.IsOpen || BoardSpeechPanel.IsOpen) return;
            current = this;
            previousSelection = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            overlay.SetActive(true);
            if (EventSystem.current) back.Select();
        }

        private void Close()
        {
            current = null;
            overlay.SetActive(false);
            if (EventSystem.current)
                EventSystem.current.SetSelectedGameObject(
                    previousSelection && previousSelection.activeInHierarchy ? previousSelection : null);
            previousSelection = null;
        }
    }
}
