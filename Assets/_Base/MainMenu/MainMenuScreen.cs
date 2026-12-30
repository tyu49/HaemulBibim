using System.Collections;
using HaemulBibim.Board;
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

        [Header("설정과 크레딧")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject creditsPanel;
        [SerializeField] private Button settingsBackButton;
        [SerializeField] private Button creditsBackButton;

        private const float MinLoadingTime = 1f;

        private void Awake()
        {
            playButton.onClick.AddListener(() => ShowRoomPanel(true));
            backButton.onClick.AddListener(() => ShowRoomPanel(false));
            customizeButton.onClick.AddListener(() => ShowCustomize(true));
            customizeBackButton.onClick.AddListener(() => ShowCustomize(false));
            settingButton.onClick.AddListener(() => ShowPanel(settingsPanel, settingsBackButton));
            creditButton.onClick.AddListener(() => ShowPanel(creditsPanel, creditsBackButton));
            settingsBackButton.onClick.AddListener(ClosePanel);
            creditsBackButton.onClick.AddListener(ClosePanel);
            settingsPanel.SetActive(false);
            creditsPanel.SetActive(false);
            ShowRoomPanel(false);
        }

        // 게임에서 돌아올 때는 로딩 화면이 이미 떠 있고, 게임을 처음 켰을 때는 여기서 띄운다.
        private IEnumerator Start()
        {
            if (LoadingScreen.Current == null) LoadingScreen.Show(gameObject.scene.name, null, "게임을 준비하는 중");
            yield return new WaitForSecondsRealtime(MinLoadingTime);
            if (LoadingScreen.Current != null) LoadingScreen.Current.Finish("준비 완료!");
        }

        private void Update()
        {
            // 방에 접속하는 동안에는 뒤로 갈 수 없다.
            backButton.interactable = !IsConnecting;
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            if (settingsPanel.activeSelf || creditsPanel.activeSelf) ClosePanel();
            else if (customize.IsOpen) ShowCustomize(false);
            else if (roomPanel.activeSelf && !IsConnecting) ShowRoomPanel(false);
        }

        private bool IsConnecting => roomPanel.activeSelf && !createRoomButton.interactable;

        /// <summary>첫 화면(Play, Customize...)이 보이는지</summary>
        public bool IsHome => mainPanel.activeSelf;

        public void ShowRoomPanel(bool show)
        {
            mainPanel.SetActive(!show);
            roomPanel.SetActive(show);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        public void ShowCustomize(bool show)
        {
            mainPanel.SetActive(!show);
            customize.Show(show);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private void ShowPanel(GameObject panel, Button back)
        {
            mainPanel.SetActive(false);
            panel.SetActive(true);
            if (EventSystem.current != null) back.Select();
        }

        private void ClosePanel()
        {
            Button previous = settingsPanel.activeSelf ? settingButton : creditButton;
            settingsPanel.SetActive(false);
            creditsPanel.SetActive(false);
            mainPanel.SetActive(true);
            if (EventSystem.current != null) previous.Select();
        }
    }
}
