using System.Collections;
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
        [SerializeField] private Text startRequirementText;
        [SerializeField] private Button readyToggleButton;
        [SerializeField] private Text readyToggleButtonLabel;
        [SerializeField] private Button startGameButton;
        [SerializeField] private Button leaveRoomButton;

        private readonly List<string> _nameBuffer = new(4);
        private readonly List<bool> _readyBuffer = new(4);
        private readonly List<bool> _hostBuffer = new(4);
        private readonly List<PlayerLook> _lookBuffer = new(4);
        private readonly Dictionary<ulong, bool> _shownReady = new(4); // 자리가 당겨져도 헷갈리지 않게 사람별로 기억한다.

        private const float MinLoadingTime = 1f, MaxLoadingTime = 10f;

        private bool _subscribed;
        private bool _starting;
        private float _copyFeedbackTimer;
        private float _startErrorTimer;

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

            if (copyFeedbackText != null)
                copyFeedbackText.text = string.Empty;

            TryBindLobbyNetworkState();
            RefreshUI();
            StartCoroutine(FinishLoadingRoutine());
        }

        /// <summary>참가자 정보를 받아 화면을 채운 뒤에 로딩 화면을 걷는다.</summary>
        private IEnumerator FinishLoadingRoutine()
        {
            float elapsed = 0f;
            while (elapsed < MinLoadingTime || (!_subscribed && elapsed < MaxLoadingTime))
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (LoadingScreen.Current != null)
                LoadingScreen.Current.Finish("입장!");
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

            if (_startErrorTimer > 0f)
            {
                _startErrorTimer -= Time.unscaledDeltaTime;
                if (_startErrorTimer <= 0f) ClearStartError();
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

            string code = SessionNotice.CurrentJoinCode;
            if (lobby != null && lobby.IsSpawned)
            {
                string syncedCode = lobby.JoinCode.Value.ToString();
                if (!string.IsNullOrEmpty(syncedCode))
                    code = syncedCode;
            }

            if (roomCodeTitleText != null)
            {
                roomCodeTitleText.text = string.IsNullOrEmpty(code) ? "------" : code;
            }

            copyCodeButton.interactable = !string.IsNullOrEmpty(code);
            startGameButton.gameObject.SetActive(isHost);
            if (lobby == null || !lobby.IsSpawned)
            {
                playerCountText.text = "– / –";
                startGameButton.interactable = readyToggleButton.interactable = false;
                ClearStartError();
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
                playerCountText.text = $"{_nameBuffer.Count} / {lobby.MaxPlayers.Value}";

            bool registered = lobby.TryGetLocalPlayer(out var localState);
            bool localReady = registered && localState.IsReady;
            readyToggleButton.interactable = registered && !_starting;
            readyToggleButton.targetGraphic.color = localReady
                ? new Color32(68, 93, 118, 255)
                : new Color32(26, 154, 148, 255);

            if (readyToggleButtonLabel != null)
                readyToggleButtonLabel.text = localReady ? "준비 취소" : "준비 완료";

            // A solo host can press Start to see why the room is still waiting.
            bool tooFew = _nameBuffer.Count < lobby.MinPlayersToStart.Value;
            startGameButton.interactable = isHost && registered && !_starting &&
                (tooFew || lobby.CanStartGame(out _));
            if (!tooFew || !isHost) ClearStartError();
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
                copyFeedbackText.text = "복사 완료!";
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
            var lobby = LobbyNetworkState.Instance;
            if (_starting || lobby == null || !lobby.IsSpawned || !lobby.IsHost)
                return;

            if (!lobby.StartGameAsHost(out string reason))
            {
                startRequirementText.text = reason;
                _startErrorTimer = 3f;
                return;
            }
            _starting = true;
            ClearStartError();
            readyToggleButton.interactable = startGameButton.interactable = false;
        }

        private void ClearStartError()
        {
            startRequirementText.text = string.Empty;
            _startErrorTimer = 0f;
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
