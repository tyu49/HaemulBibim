using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerLobbyTest
{
    public class LobbyUIController : MonoBehaviour
    {
        [Header("Panels")]
        public GameObject connectionPanel;
        public GameObject lobbyRoomPanel;

        [Header("Connection Panel UI")]
        public InputField nicknameInput;
        public InputField ipInput;
        public InputField portInput;
        public Button hostButton;
        public Button joinButton;
        public Text backendModeText;

        [Header("Lobby Room Panel UI")]
        public Text roomHeaderText;
        public Transform playerListContainer;
        public PlayerRowUI playerRowPrefab;
        public Button readyButton;
        public Text readyButtonText;
        public Button startGameButton;
        public Button addMockPlayerButton;
        public Button leaveButton;

        [Header("Status Bar")]
        public Text statusText;

        private readonly List<PlayerRowUI> _spawnedRows = new List<PlayerRowUI>();

        private void Start()
        {
            if (LobbyManager.Instance == null)
            {
                SetStatus("오류: 씬에 LobbyManager가 없습니다.");
                return;
            }

            if (nicknameInput != null && string.IsNullOrWhiteSpace(nicknameInput.text))
            {
                nicknameInput.text = $"Player_{Random.Range(100, 999)}";
            }

            if (ipInput != null && string.IsNullOrWhiteSpace(ipInput.text))
            {
                ipInput.text = LobbyManager.Instance.defaultIp;
            }

            if (portInput != null && string.IsNullOrWhiteSpace(portInput.text))
            {
                portInput.text = LobbyManager.Instance.defaultPort.ToString();
            }

            if (backendModeText != null && LobbyManager.Instance.Backend != null)
            {
                backendModeText.text = $"Unity {Application.unityVersion} | Backend: {LobbyManager.Instance.Backend.BackendName}";
            }

            if (hostButton != null) hostButton.onClick.AddListener(OnHostClicked);
            if (joinButton != null) joinButton.onClick.AddListener(OnJoinClicked);
            if (readyButton != null) readyButton.onClick.AddListener(OnReadyClicked);
            if (startGameButton != null) startGameButton.onClick.AddListener(OnStartGameClicked);
            if (leaveButton != null) leaveButton.onClick.AddListener(OnLeaveClicked);
            if (addMockPlayerButton != null) addMockPlayerButton.onClick.AddListener(OnAddMockPlayerClicked);

            LobbyManager.Instance.OnConnectionStateChanged += HandleConnectionChanged;
            LobbyManager.Instance.OnPlayerListChanged += HandlePlayerListChanged;
            LobbyManager.Instance.OnStatusMessage += SetStatus;

            bool connected = LobbyManager.Instance.Backend != null && LobbyManager.Instance.Backend.IsConnected;
            bool isHost = LobbyManager.Instance.Backend != null && LobbyManager.Instance.Backend.IsHost;
            HandleConnectionChanged(connected, isHost);

            if (connected && LobbyManager.Instance.Backend.Players != null)
            {
                HandlePlayerListChanged(LobbyManager.Instance.Backend.Players);
            }
            else
            {
                SetStatus("준비됨: 닉네임과 IP/포트를 확인한 뒤 Host 또는 Join을 눌러주세요.");
            }
        }

        private void OnDestroy()
        {
            if (LobbyManager.Instance != null)
            {
                LobbyManager.Instance.OnConnectionStateChanged -= HandleConnectionChanged;
                LobbyManager.Instance.OnPlayerListChanged -= HandlePlayerListChanged;
                LobbyManager.Instance.OnStatusMessage -= SetStatus;
            }
        }

        private void OnHostClicked()
        {
            string nick = nicknameInput != null ? nicknameInput.text : "Host";
            string ip = ipInput != null ? ipInput.text : "127.0.0.1";
            LobbyManager.Instance.HostGame(nick, ip, ParsePort());
        }

        private void OnJoinClicked()
        {
            string nick = nicknameInput != null ? nicknameInput.text : "Client";
            string ip = ipInput != null ? ipInput.text : "127.0.0.1";
            LobbyManager.Instance.JoinGame(nick, ip, ParsePort());
        }

        private void OnReadyClicked() => LobbyManager.Instance.ToggleReady();
        private void OnStartGameClicked() => LobbyManager.Instance.StartGame();
        private void OnLeaveClicked() => LobbyManager.Instance.LeaveLobby();

        private void OnAddMockPlayerClicked()
        {
            if (LobbyManager.Instance.Backend is MockLobbyBackend mock)
            {
                mock.AddSimulatedPlayer();
            }
        }

        private ushort ParsePort()
        {
            if (portInput != null && ushort.TryParse(portInput.text, out ushort parsed))
                return parsed;
            return LobbyManager.Instance != null ? LobbyManager.Instance.defaultPort : (ushort)7777;
        }

        private void HandleConnectionChanged(bool isConnected, bool isHost)
        {
            if (connectionPanel != null) connectionPanel.SetActive(!isConnected);
            if (lobbyRoomPanel != null) lobbyRoomPanel.SetActive(isConnected);

            if (startGameButton != null)
            {
                startGameButton.gameObject.SetActive(isHost);
            }

            if (addMockPlayerButton != null)
            {
                bool isMock = LobbyManager.Instance != null && LobbyManager.Instance.Backend is MockLobbyBackend;
                addMockPlayerButton.gameObject.SetActive(isConnected && isMock);
            }

            if (isConnected && roomHeaderText != null)
            {
                string ip = ipInput != null ? ipInput.text : "127.0.0.1";
                ushort port = ParsePort();
                roomHeaderText.text = isHost
                    ? $"로비 방 (HOST) - {ip}:{port}"
                    : $"로비 방 (CLIENT) - {ip}:{port}";
            }
        }

        private void HandlePlayerListChanged(IReadOnlyList<LobbyPlayerInfo> players)
        {
            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                if (_spawnedRows[i] != null)
                {
                    Destroy(_spawnedRows[i].gameObject);
                }
            }
            _spawnedRows.Clear();

            if (players == null || playerListContainer == null || playerRowPrefab == null)
                return;

            ulong localId = LobbyManager.Instance.Backend != null ? LobbyManager.Instance.Backend.LocalClientId : 0;
            bool localReady = false;

            for (int i = 0; i < players.Count; i++)
            {
                var info = players[i];
                var row = Instantiate(playerRowPrefab, playerListContainer);
                row.gameObject.SetActive(true);
                bool isLocal = info.ClientId == localId;
                row.Setup(info, isLocal);
                _spawnedRows.Add(row);

                if (isLocal)
                {
                    localReady = info.IsReady;
                }
            }

            if (readyButtonText != null)
            {
                readyButtonText.text = localReady ? "준비 취소" : "준비 완료";
            }

            if (startGameButton != null && LobbyManager.Instance.Backend != null && LobbyManager.Instance.Backend.IsHost)
            {
                startGameButton.interactable = LobbyManager.Instance.AreAllPlayersReady();
            }
        }

        private void SetStatus(string message)
        {
            if (statusText != null)
            {
                statusText.text = message;
            }
            Debug.Log($"[LobbyUI] {message}");
        }
    }
}
