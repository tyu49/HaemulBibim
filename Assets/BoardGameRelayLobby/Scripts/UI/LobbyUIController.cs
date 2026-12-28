using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace BoardGameRelayLobby
{
    /// <summary>
    /// Lobby(대기실) 씬의 UI 컨트롤러입니다.
    /// - Relay 6자리 참여 코드 크게 표시 및 클립보드 복사
    /// - 참가자 목록(최대 4슬롯) 실시간 동기화 표시
    /// - 준비 완료 / 취소 버튼 (호스트와 참가자 모두 동일한 ServerRpc 호출)
    /// - 게임 시작 버튼 및 단독 테스트 토글 (방장 전용)
    /// - 방 나가기 버튼 (이탈 시 전원 메인 메뉴 복귀 정책 연동)
    /// </summary>
    public class LobbyUIController : MonoBehaviour
    {
        [Serializable]
        public class PlayerSlotView
        {
            public GameObject root;
            public Image cardBackground;
            public Text slotNumberText;
            public Text playerNameText;
            public Text roleBadgeText;
            public Image readyBadgeBackground;
            public Text readyBadgeText;
        }

        [Header("Top Bar - Join Code & Room Info")]
        public Text joinCodeValueText;
        public Button copyCodeButton;
        public Text copyFeedbackText;
        public Text playerCountText;
        public Text roomRoleInfoText;

        [Header("Player Slots (최대 4인)")]
        public PlayerSlotView[] playerSlots;

        [Header("Bottom Actions")]
        public Text startRequirementText;
        public Button readyToggleButton;
        public Text readyToggleButtonLabel;
        public Button startGameButton;
        public Toggle allowSoloTestToggle;
        public Button leaveRoomButton;

        private bool _subscribed;
        private float _copyFeedbackTimer;

        private void Start()
        {
            if (readyToggleButton == null || leaveRoomButton == null)
            {
                Debug.LogWarning("[LobbyUIController] 씬 UI가 아직 구성되지 않았습니다. Tools > BoardGame Lobby > Setup Window를 실행해 주세요.");
                return;
            }

            readyToggleButton.onClick.AddListener(OnClickToggleReady);
            leaveRoomButton.onClick.AddListener(OnClickLeaveRoom);

            if (copyCodeButton != null)
                copyCodeButton.onClick.AddListener(OnClickCopyJoinCode);

            if (startGameButton != null)
                startGameButton.onClick.AddListener(OnClickStartGame);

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
            ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : ulong.MaxValue;

            if (roomRoleInfoText != null)
            {
                roomRoleInfoText.text = isHost
                    ? "내 역할: 방장 (Host = Server + Client)"
                    : "내 역할: 참가자 (Client)";
                roomRoleInfoText.color = isHost ? BoardGameUITheme.AccentAmber : BoardGameUITheme.PrimaryBlue;
            }

            if (lobby == null || !lobby.IsSpawned)
            {
                if (joinCodeValueText != null)
                    joinCodeValueText.text = string.IsNullOrEmpty(SessionNotice.CurrentJoinCode) ? "------" : SessionNotice.CurrentJoinCode;
                if (playerCountText != null)
                    playerCountText.text = "동기화 중...";
                if (startGameButton != null)
                    startGameButton.gameObject.SetActive(isHost);
                if (allowSoloTestToggle != null)
                    allowSoloTestToggle.gameObject.SetActive(isHost);
                return;
            }

            string code = lobby.JoinCode.Value.ToString();
            if (string.IsNullOrEmpty(code))
                code = SessionNotice.CurrentJoinCode;

            if (joinCodeValueText != null)
                joinCodeValueText.text = string.IsNullOrEmpty(code) ? "------" : code;

            int currentCount = lobby.Players != null ? lobby.Players.Count : 0;
            int maxPlayers = lobby.MaxPlayers.Value;
            if (playerCountText != null)
                playerCountText.text = $"참가 인원  {currentCount} / {maxPlayers}";

            // 슬롯 카드 갱신
            if (playerSlots != null)
            {
                for (int i = 0; i < playerSlots.Length; i++)
                {
                    var slot = playerSlots[i];
                    if (slot == null || slot.root == null) continue;

                    bool withinRoomCapacity = i < maxPlayers;
                    slot.root.SetActive(withinRoomCapacity);
                    if (!withinRoomCapacity) continue;

                    if (slot.slotNumberText != null)
                        slot.slotNumberText.text = $"SLOT {i + 1}";

                    if (lobby.Players != null && i < lobby.Players.Count)
                    {
                        LobbyPlayerState p = lobby.Players[i];
                        bool isMe = p.ClientId == localClientId;

                        if (slot.cardBackground != null)
                            slot.cardBackground.color = isMe
                                ? new Color32(43, 56, 84, 255)
                                : BoardGameUITheme.SlotSurface;

                        if (slot.playerNameText != null)
                        {
                            slot.playerNameText.text = isMe ? $"{p.PlayerName} (나)" : p.PlayerName.ToString();
                            slot.playerNameText.color = BoardGameUITheme.TextPrimary;
                        }

                        if (slot.roleBadgeText != null)
                        {
                            slot.roleBadgeText.text = p.IsHost ? "방장" : "참가자";
                            slot.roleBadgeText.color = p.IsHost ? BoardGameUITheme.AccentAmber : BoardGameUITheme.TextMuted;
                        }

                        if (slot.readyBadgeBackground != null)
                            slot.readyBadgeBackground.color = p.IsReady ? BoardGameUITheme.AccentGreen : BoardGameUITheme.MutedSlate;

                        if (slot.readyBadgeText != null)
                            slot.readyBadgeText.text = p.IsReady ? "준비 완료" : "대기 중";
                    }
                    else
                    {
                        if (slot.cardBackground != null)
                            slot.cardBackground.color = new Color32(25, 32, 48, 255);
                        if (slot.playerNameText != null)
                        {
                            slot.playerNameText.text = "참가자를 기다리는 중...";
                            slot.playerNameText.color = BoardGameUITheme.TextMuted;
                        }
                        if (slot.roleBadgeText != null)
                            slot.roleBadgeText.text = "-";
                        if (slot.readyBadgeBackground != null)
                            slot.readyBadgeBackground.color = new Color32(40, 48, 66, 255);
                        if (slot.readyBadgeText != null)
                            slot.readyBadgeText.text = "빈 슬롯";
                    }
                }
            }

            // 로컬 플레이어 준비 버튼 텍스트/색상 갱신
            bool localReady = lobby.TryGetLocalPlayer(out var localState) && localState.IsReady;
            if (readyToggleButton != null && readyToggleButton.targetGraphic != null)
            {
                readyToggleButton.targetGraphic.color = localReady
                    ? BoardGameUITheme.MutedSlate
                    : BoardGameUITheme.PrimaryBlue;
            }
            if (readyToggleButtonLabel != null)
            {
                readyToggleButtonLabel.text = localReady ? "준비 취소" : "준비 완료";
            }

            // 방장 전용: 게임 시작 버튼 및 단독 테스트 토글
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

        private void OnClickCopyJoinCode()
        {
            string code = joinCodeValueText != null ? joinCodeValueText.text : SessionNotice.CurrentJoinCode;
            if (string.IsNullOrEmpty(code) || code == "------")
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

            // 호스트와 참가자 모두 동일한 ServerRpc 경로 사용
            LobbyNetworkState.Instance.ToggleReadyRpc();
        }

        private void OnClickStartGame()
        {
            if (LobbyNetworkState.Instance == null || !LobbyNetworkState.Instance.IsSpawned)
                return;

            if (!LobbyNetworkState.Instance.StartGameAsHost(out string reason))
            {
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
