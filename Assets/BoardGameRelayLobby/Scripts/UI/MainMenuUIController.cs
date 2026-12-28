using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace BoardGameRelayLobby
{
    /// <summary>
    /// MainMenu 씬의 UI 컨트롤러입니다.
    /// - 시작 시 UGS 초기화 및 익명 로그인 상태 표시
    /// - 닉네임 입력, 최대 인원(2/3/4인) 선택, 방 만들기(Host)
    /// - 6자리 Relay Join Code 직접 입력, 방 참가(Client)
    /// - 방장/참가자 이탈로 복귀 시 사유 안내 모달 표시
    /// </summary>
    public class MainMenuUIController : MonoBehaviour
    {
        [Header("Header & Status")]
        public Text authStatusText;
        public Text actionFeedbackText;
        public Button retryAuthButton;

        [Header("Player Profile")]
        public InputField nicknameInput;

        [Header("Create Room (Host)")]
        public Button maxPlayers2Button;
        public Button maxPlayers3Button;
        public Button maxPlayers4Button;
        public Button createRoomButton;

        [Header("Join Room (Client - 6자리 코드)")]
        public InputField joinCodeInput;
        public Button joinRoomButton;

        [Header("Disconnect Notice Modal")]
        public GameObject noticeModalRoot;
        public Text noticeModalBodyText;
        public Button noticeModalCloseButton;

        private const int DefaultMaxPlayers = 4;
        private bool _isBusy;

        private async void Start()
        {
            if (createRoomButton == null || joinRoomButton == null)
            {
                Debug.LogWarning(
                    "[MainMenuUIController] 씬 UI가 아직 구성되지 않았습니다. " +
                    "유니티 상단 메뉴 [Tools > BoardGame Lobby > Setup Window (초기 세팅)]에서 1클릭 씬/UI 자동 구성을 실행해 주세요.");
                return;
            }

            BindUIEvents();

            if (nicknameInput != null)
                nicknameInput.text = SessionNotice.GetOrCreateNickname();

            HideMaxPlayerSelectionButtons();
            ShowPendingDisconnectNoticeIfAny();

            await InitializeUgsAsync();
        }

        private void BindUIEvents()
        {
            if (createRoomButton != null) createRoomButton.onClick.AddListener(OnClickCreateRoom);
            if (joinRoomButton != null) joinRoomButton.onClick.AddListener(OnClickJoinRoom);
            if (retryAuthButton != null) retryAuthButton.onClick.AddListener(OnClickRetryAuth);

            if (joinCodeInput != null)
            {
                joinCodeInput.onValueChanged.AddListener(val =>
                {
                    string upper = (val ?? string.Empty).Trim().ToUpperInvariant();
                    if (upper != val)
                        joinCodeInput.SetTextWithoutNotify(upper);
                });
            }

            if (noticeModalCloseButton != null)
            {
                noticeModalCloseButton.onClick.AddListener(() =>
                {
                    if (noticeModalRoot != null)
                        noticeModalRoot.SetActive(false);
                });
            }
        }

        private void ShowPendingDisconnectNoticeIfAny()
        {
            string disconnectReason = SessionNotice.ConsumeLastDisconnectReason();
            if (!string.IsNullOrEmpty(disconnectReason))
            {
                if (noticeModalRoot != null)
                {
                    noticeModalRoot.SetActive(true);
                    if (noticeModalBodyText != null)
                        noticeModalBodyText.text = disconnectReason;
                }
                else
                {
                    SetFeedback(disconnectReason, BoardGameUITheme.AccentAmber);
                }
            }
            else if (noticeModalRoot != null)
            {
                noticeModalRoot.SetActive(false);
            }
        }

        private async Task InitializeUgsAsync()
        {
            if (RelaySessionManager.Instance == null)
            {
                SetAuthStatus("NetworkManager / RelaySessionManager가 씬에 없습니다. 초기 세팅 툴을 실행해 주세요.", BoardGameUITheme.DangerRed);
                SetButtonsInteractable(false);
                return;
            }

            SetBusy(true, "Unity Gaming Services 로그인 중...");
            SetAuthStatus("UGS 연결 중...", BoardGameUITheme.AccentAmber);

            var result = await RelaySessionManager.Instance.EnsureInitializedAndSignedInAsync();

            if (result.success)
            {
                SetAuthStatus(result.message, BoardGameUITheme.AccentGreen);
                if (retryAuthButton != null) retryAuthButton.gameObject.SetActive(false);
                SetBusy(false, "방 만들기 또는 6자리 참여 코드를 입력해 시작하세요.");
            }
            else
            {
                SetAuthStatus(result.message, BoardGameUITheme.DangerRed);
                if (retryAuthButton != null) retryAuthButton.gameObject.SetActive(true);
                SetBusy(false, "Unity Cloud 서비스 연결 상태를 확인해 주세요.");
            }
        }

        private async void OnClickRetryAuth()
        {
            if (_isBusy) return;
            await InitializeUgsAsync();
        }

        private async void OnClickCreateRoom()
        {
            if (_isBusy || RelaySessionManager.Instance == null) return;

            string nick = nicknameInput != null ? nicknameInput.text : SessionNotice.GetOrCreateNickname();
            SetBusy(true, "Relay 서버 할당 및 6자리 코드 발급 중...");

            var result = await RelaySessionManager.Instance.CreateRelayRoomAsync(DefaultMaxPlayers, nick);
            if (!result.success)
            {
                SetBusy(false, result.message);
                SetFeedback(result.message, BoardGameUITheme.DangerRed);
            }
        }

        private async void OnClickJoinRoom()
        {
            if (_isBusy || RelaySessionManager.Instance == null) return;

            string code = joinCodeInput != null ? joinCodeInput.text : string.Empty;
            string nick = nicknameInput != null ? nicknameInput.text : SessionNotice.GetOrCreateNickname();

            SetBusy(true, $"코드 [{code.Trim().ToUpperInvariant()}] 방에 접속 중...");

            var result = await RelaySessionManager.Instance.JoinRelayRoomAsync(code, nick);
            if (!result.success)
            {
                SetBusy(false, result.message);
                SetFeedback(result.message, BoardGameUITheme.DangerRed);
            }
        }

        private void HideMaxPlayerSelectionButtons()
        {
            if (maxPlayers2Button != null) maxPlayers2Button.gameObject.SetActive(false);
            if (maxPlayers3Button != null) maxPlayers3Button.gameObject.SetActive(false);
            if (maxPlayers4Button != null) maxPlayers4Button.gameObject.SetActive(false);
        }

        private void SetBusy(bool busy, string feedbackMessage)
        {
            _isBusy = busy;
            SetButtonsInteractable(!busy);
            SetFeedback(feedbackMessage, busy ? BoardGameUITheme.AccentAmber : BoardGameUITheme.TextMuted);
        }

        private void SetButtonsInteractable(bool interactable)
        {
            if (createRoomButton != null) createRoomButton.interactable = interactable;
            if (joinRoomButton != null) joinRoomButton.interactable = interactable;
            if (nicknameInput != null) nicknameInput.interactable = interactable;
            if (joinCodeInput != null) joinCodeInput.interactable = interactable;
        }

        private void SetAuthStatus(string msg, Color color)
        {
            if (authStatusText == null) return;
            authStatusText.text = msg;
            authStatusText.color = color;
        }

        private void SetFeedback(string msg, Color color)
        {
            if (actionFeedbackText == null) return;
            actionFeedbackText.text = msg;
            actionFeedbackText.color = color;
        }
    }
}
