using System.Collections.Generic;
using BoardGameRelayLobby;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    public sealed class LobbySceneNetworkBinder : MonoBehaviour
    {
        [SerializeField] private LobbyPreview lobbyPreview;
        [SerializeField] private Text roomCodeTitleText;
        [SerializeField] private Button copyCodeButton;
        [SerializeField] private Text copyFeedbackText;
        [SerializeField] private Text playerCountText;
        [SerializeField] private Text roomRoleInfoText;
        [SerializeField] private Text startRequirementText;
        [SerializeField] private Button readyToggleButton;
        [SerializeField] private Text readyToggleButtonLabel;
        [SerializeField] private Button startGameButton;
        [SerializeField] private Toggle allowSoloTestToggle;
        [SerializeField] private Button leaveRoomButton;

        private readonly List<string> _nameBuffer = new(4);
        private readonly List<bool> _readyBuffer = new(4);
        private readonly List<bool> _hostBuffer = new(4);
        private readonly List<PlayerLook> _lookBuffer = new(4);
        private readonly Dictionary<ulong, bool> _shownReady = new(4); // 자리가 당겨져도 헷갈리지 않게 사람별로 기억한다.

        private bool _subscribed;
        private float _copyFeedbackTimer;

        private void Start()
        {
            if (copyCodeButton != null)
                copyCodeButton.onClick.AddListener(OnClickCopyJoinCode);

            if (readyToggleButton != null)
                readyToggleButton.onClick.AddListener(OnClickToggleReady);

            if (startGameButton != null)
                startGameButton.onClick.AddListener(OnClickStartGame);

            if (leaveRoomButton != null)
                leaveRoomButton.onClick.AddListener(OnClickLeaveRoom);

            if (allowSoloTestToggle != null)
                allowSoloTestToggle.onValueChanged.AddListener(OnToggleAllowSoloTest);

            if (copyFeedbackText != null)
                copyFeedbackText.text = string.Empty;

            TryBindLobbyNetworkState();
            RefreshUI();
        }

        private void Update()
        {
            if (!_subscribed)
            {
                TryBindLobbyNetworkState();
            }

            if (_copyFeedbackTimer > 0f)
            {
                _copyFeedbackTimer -= Time.unscaledDeltaTime;
                if (_copyFeedbackTimer <= 0f && copyFeedbackText != null)
                    copyFeedbackText.text = string.Empty;
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && LobbyNetworkState.Instance != null)
            {
                LobbyNetworkState.Instance.OnLobbyStateChanged -= RefreshUI;
            }
        }

        private void TryBindLobbyNetworkState()
        {
            if (_subscribed || LobbyNetworkState.Instance == null || !LobbyNetworkState.Instance.IsSpawned)
                return;

            LobbyNetworkState.Instance.OnLobbyStateChanged += RefreshUI;
            _subscribed = true;
            RefreshUI();
        }

        private void RefreshUI()
        {
            var lobby = LobbyNetworkState.Instance;
            bool isHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;

            if (roomRoleInfoText != null)
            {
                roomRoleInfoText.text = isHost
                    ? "내 역할: 방장 (Host)"
                    : "내 역할: 참가자 (Client)";
                roomRoleInfoText.color = isHost ? BoardGameUITheme.AccentAmber : BoardGameUITheme.PrimaryBlue;
            }

            string code = SessionNotice.CurrentJoinCode;
            if (lobby != null && lobby.IsSpawned)
            {
                string syncedCode = lobby.JoinCode.Value.ToString();
                if (!string.IsNullOrEmpty(syncedCode))
                    code = syncedCode;
            }

            if (roomCodeTitleText != null)
            {
                roomCodeTitleText.text = string.IsNullOrEmpty(code)
                    ? "방 코드 : ------"
                    : $"방 코드 : {code}";
            }

            if (lobby == null || !lobby.IsSpawned)
            {
                if (playerCountText != null)
                    playerCountText.text = "참가 인원 동기화 중...";
                if (startGameButton != null)
                    startGameButton.gameObject.SetActive(isHost);
                if (allowSoloTestToggle != null)
                    allowSoloTestToggle.gameObject.SetActive(isHost);
                return;
            }

            _nameBuffer.Clear();
            _readyBuffer.Clear();
            _hostBuffer.Clear();
            _lookBuffer.Clear();

            if (lobby.Players != null)
            {
                for (int i = 0; i < lobby.Players.Count; i++)
                {
                    LobbyPlayerState p = lobby.Players[i];
                    _nameBuffer.Add(p.PlayerName.ToString());
                    _readyBuffer.Add(p.IsReady);
                    _hostBuffer.Add(p.IsHost);
                    _lookBuffer.Add(p.Look);
                }
            }

            if (lobbyPreview != null)
            {
                lobbyPreview.SetPlayers(_nameBuffer, _readyBuffer, _hostBuffer, _lookBuffer);
                PlayReadyChanges(lobby);
            }

            if (playerCountText != null)
                playerCountText.text = $"참가 인원 {_nameBuffer.Count} / {lobby.MaxPlayers.Value}";

            bool localReady = lobby.TryGetLocalPlayer(out var localState) && localState.IsReady;
            if (readyToggleButton != null && readyToggleButton.targetGraphic != null)
            {
                readyToggleButton.targetGraphic.color = localReady
                    ? BoardGameUITheme.MutedSlate
                    : BoardGameUITheme.PrimaryBlue;
            }

            if (readyToggleButtonLabel != null)
                readyToggleButtonLabel.text = localReady ? "준비 취소" : "준비 완료";

            bool canStart = lobby.CanStartGame(out string startReason);
            if (startRequirementText != null)
            {
                startRequirementText.text = startReason;
                startRequirementText.color = canStart ? BoardGameUITheme.AccentGreen : BoardGameUITheme.TextMuted;
            }

            if (startGameButton != null)
            {
                startGameButton.gameObject.SetActive(isHost);
                startGameButton.interactable = isHost && canStart;
            }

            if (allowSoloTestToggle != null)
            {
                allowSoloTestToggle.gameObject.SetActive(isHost);
                allowSoloTestToggle.SetIsOnWithoutNotify(lobby.MinPlayersToStart.Value == 1);
            }
        }

        /// <summary>준비 상태가 바뀐 사람만 돌린다. 방금 들어온 사람은 돌지 않는다.</summary>
        private void PlayReadyChanges(LobbyNetworkState lobby)
        {
            if (lobby.Players == null) return;

            for (int i = 0; i < lobby.Players.Count; i++)
            {
                LobbyPlayerState player = lobby.Players[i];
                if (_shownReady.TryGetValue(player.ClientId, out bool shown) && shown != player.IsReady)
                    lobbyPreview.PlayReadySpin(i, player.IsReady);
                _shownReady[player.ClientId] = player.IsReady;
            }
        }

        private void OnClickCopyJoinCode()
        {
            string code = SessionNotice.CurrentJoinCode;
            if (LobbyNetworkState.Instance != null && LobbyNetworkState.Instance.IsSpawned)
            {
                string syncedCode = LobbyNetworkState.Instance.JoinCode.Value.ToString();
                if (!string.IsNullOrEmpty(syncedCode))
                    code = syncedCode;
            }

            if (string.IsNullOrEmpty(code))
                return;

            GUIUtility.systemCopyBuffer = code;
            if (copyFeedbackText != null)
                copyFeedbackText.text = "클립보드에 복사되었습니다!";
            _copyFeedbackTimer = 2f;
        }

        private void OnClickToggleReady()
        {
            if (LobbyNetworkState.Instance == null || !LobbyNetworkState.Instance.IsSpawned)
                return;

            LobbyNetworkState.Instance.ToggleReadyRpc();
        }

        private void OnClickStartGame()
        {
            if (LobbyNetworkState.Instance == null || !LobbyNetworkState.Instance.IsSpawned)
                return;

            if (startGameButton != null)
                startGameButton.interactable = false;
            if (readyToggleButton != null)
                readyToggleButton.interactable = false;
            if (startRequirementText != null)
            {
                startRequirementText.text = "게임 맵 로딩 중... 잠시만 기다려 주세요.";
                startRequirementText.color = BoardGameUITheme.AccentAmber;
            }

            if (!LobbyNetworkState.Instance.StartGameAsHost(out string reason))
            {
                if (startGameButton != null)
                    startGameButton.interactable = true;
                if (readyToggleButton != null)
                    readyToggleButton.interactable = true;
                if (startRequirementText != null)
                {
                    startRequirementText.text = reason;
                    startRequirementText.color = BoardGameUITheme.DangerRed;
                }
            }
        }

        private void OnToggleAllowSoloTest(bool allowSolo)
        {
            if (LobbyNetworkState.Instance == null || !LobbyNetworkState.Instance.IsSpawned)
                return;

            LobbyNetworkState.Instance.SetMinPlayersForTestRpc(allowSolo ? 1 : 2);
        }

        private void OnClickLeaveRoom()
        {
            if (RelaySessionManager.Instance != null)
            {
                RelaySessionManager.Instance.LeaveRoomLocally("로비에서 방을 나갔습니다.");
            }
        }
    }
}
