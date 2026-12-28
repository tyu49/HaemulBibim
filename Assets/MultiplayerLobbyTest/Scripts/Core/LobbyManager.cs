using System;
using System.Collections.Generic;
using UnityEngine;

namespace MultiplayerLobbyTest
{
    public class LobbyManager : MonoBehaviour
    {
        public static LobbyManager Instance { get; private set; }

        [Header("Scene Names")]
        public string lobbySceneName = "LobbyScene";
        public string gameSceneName = "GameScene";

        [Header("Default Connection")]
        public string defaultIp = "127.0.0.1";
        public ushort defaultPort = 7777;

        public ILobbyNetworkBackend Backend { get; private set; }

        public event Action<IReadOnlyList<LobbyPlayerInfo>> OnPlayerListChanged;
        public event Action<bool, bool> OnConnectionStateChanged;
        public event Action<string> OnStatusMessage;

        /// <summary>
        /// Unity 6.7 LTS의 기본 Fast Enter Play Mode (Domain Reload 비활성화) 환경에서
        /// static 참조가 잔류하지 않도록 초기화합니다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeBackend();
        }

        private void InitializeBackend()
        {
            MonoBehaviour[] behaviours = GetComponentsInChildren<MonoBehaviour>(true);
            foreach (var b in behaviours)
            {
                if (b is ILobbyNetworkBackend candidate && !(b is MockLobbyBackend))
                {
                    Backend = candidate;
                    break;
                }
            }

            if (Backend == null)
            {
                var mock = GetComponent<MockLobbyBackend>();
                if (mock == null)
                {
                    mock = gameObject.AddComponent<MockLobbyBackend>();
                }
                Backend = mock;
            }

            Backend.OnPlayerListChanged += HandlePlayerListChanged;
            Backend.OnConnectionStateChanged += HandleConnectionStateChanged;
            Backend.OnStatusMessage += HandleStatusMessage;
        }

        private void OnDestroy()
        {
            if (Backend != null)
            {
                Backend.OnPlayerListChanged -= HandlePlayerListChanged;
                Backend.OnConnectionStateChanged -= HandleConnectionStateChanged;
                Backend.OnStatusMessage -= HandleStatusMessage;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void HandlePlayerListChanged(IReadOnlyList<LobbyPlayerInfo> list) => OnPlayerListChanged?.Invoke(list);
        private void HandleConnectionStateChanged(bool connected, bool isHost) => OnConnectionStateChanged?.Invoke(connected, isHost);
        private void HandleStatusMessage(string msg) => OnStatusMessage?.Invoke(msg);

        public void HostGame(string playerName, string ip, ushort port) => Backend?.StartHost(playerName, ip, port);
        public void JoinGame(string playerName, string ip, ushort port) => Backend?.StartClient(playerName, ip, port);
        public void LeaveLobby() => Backend?.Disconnect();
        public void ToggleReady() => Backend?.ToggleReady();
        public void StartGame() => Backend?.StartGame(gameSceneName);
        public void ReturnToLobby() => Backend?.ReturnToLobby(lobbySceneName);

        public bool AreAllPlayersReady()
        {
            if (Backend == null || Backend.Players == null || Backend.Players.Count == 0)
                return false;

            for (int i = 0; i < Backend.Players.Count; i++)
            {
                if (!Backend.Players[i].IsReady)
                    return false;
            }
            return true;
        }
    }
}
