using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HaemulBibim.Menu
{
    /// <summary>
    /// 메인 메뉴의 첫 화면, 방 만들기/참가 화면, Customize 화면을 전환한다.
    /// 실제 방 생성과 참가는 기존 MainMenuUIController가 맡는다.
    /// </summary>
    public sealed class MainMenuScreen : MonoBehaviour
    {
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject roomPanel;
        [SerializeField] private Button playButton;
        [SerializeField] private Button customizeButton;
        [SerializeField] private Button settingButton;
        [SerializeField] private Button creditButton;
        [SerializeField] private Button backButton;
        [SerializeField] private CustomizeScreen customize;
        [SerializeField] private Button customizeBackButton;
        [Tooltip("접속하는 동안 비활성화되는 버튼. 뒤로 가기를 막을 때 확인한다.")]
        [SerializeField] private Button createRoomButton;

        [Header("준비 중 안내")]
        [SerializeField] private CanvasGroup toast;
        [SerializeField] private Text toastText;
        [SerializeField] private float toastTime = 1.8f;

        private float toastLeft;

        private void Awake()
        {
            playButton.onClick.AddListener(() => ShowRoomPanel(true));
            backButton.onClick.AddListener(() => ShowRoomPanel(false));
            customizeButton.onClick.AddListener(() => ShowCustomize(true));
            customizeBackButton.onClick.AddListener(() => ShowCustomize(false));
            // 화면이 생기면 아래 두 줄을 각 화면을 여는 코드로 바꾼다.
            settingButton.onClick.AddListener(() => ShowToast("Setting 화면은 준비 중이에요"));
            creditButton.onClick.AddListener(() => ShowToast("Credit 화면은 준비 중이에요"));
            toast.alpha = 0f;
            ShowRoomPanel(false);
        }

        private void Update()
        {
            toastLeft -= Time.unscaledDeltaTime;
            toast.alpha = Mathf.Clamp01(toastLeft / 0.25f);

            // 방에 접속하는 동안에는 뒤로 갈 수 없다.
            backButton.interactable = !IsConnecting;
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            if (customize.IsOpen) ShowCustomize(false);
            else if (roomPanel.activeSelf && !IsConnecting) ShowRoomPanel(false);
        }

        private bool IsConnecting => roomPanel.activeSelf && !createRoomButton.interactable;

        public void ShowRoomPanel(bool show)
        {
            mainPanel.SetActive(!show);
            roomPanel.SetActive(show);
            toastLeft = 0f;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        public void ShowCustomize(bool show)
        {
            mainPanel.SetActive(!show);
            customize.Show(show);
            toastLeft = 0f;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private void ShowToast(string message)
        {
            toastText.text = message;
            toastLeft = toastTime;
        }
    }
}
