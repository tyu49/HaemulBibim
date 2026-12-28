using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MultiplayerLobbyTest
{
    /// <summary>
    /// Netcode for GameObjects 2.x가 설치되지 않은 상태에서도
    /// 로비 UI 및 씬 전환 흐름을 테스트할 수 있는 로컬 시뮬레이션 백엔드입니다.
    /// </summary>
    public class MockLobbyBackend : MonoBehaviour, ILobbyNetworkBackend
    {
        private readonly List<LobbyPlayerInfo> _players = new List<LobbyPlayerInfo>();
        private bool _isConnected;
        private bool _isHost;
        private ulong _localClientId;
        private ulong _nextBotId = 100;

        public string BackendName => "Mock Mode (Local UI Test - NGO 2.x 미설치)";
        public bool IsConnected => _isConnected;
        public bool IsHost => _isHost;
        public ulong LocalClientId => _localClientId;
        public IReadOnlyList<LobbyPlayerInfo> Players => _players;

        public event Action<IReadOnlyList<LobbyPlayerInfo>> OnPlayerListChanged;
        public event Action<bool, bool> OnConnectionStateChanged;
        public event Action<string> OnStatusMessage;

        public void StartHost(string playerName, string ipAddress, ushort port)
        {
            _players.Clear();
            _isConnected = true;
            _isHost = true;
            _localClientId = 0;

            _players.Add(new LobbyPlayerInfo
            {
                ClientId = _localClientId,
                PlayerName = string.IsNullOrWhiteSpace(playerName) ? "Host" : playerName.Trim(),
                IsReady = true,
                IsHost = true
            });

            OnStatusMessage?.Invoke($"[Mock] 호스트로 로비를 생성했습니다 ({ipAddress}:{port})");
            OnConnectionStateChanged?.Invoke(true, true);
            OnPlayerListChanged?.Invoke(_players);
        }

        public void StartClient(string playerName, string ipAddress, ushort port)
        {
            _players.Clear();
            _isConnected = true;
            _isHost = false;
            _localClientId = 1;

            _players.Add(new LobbyPlayerInfo
            {
                ClientId = 0,
                PlayerName = "Simulated Host",
                IsReady = true,
                IsHost = true
            });

            _players.Add(new LobbyPlayerInfo
            {
                ClientId = _localClientId,
                PlayerName = string.IsNullOrWhiteSpace(playerName) ? "Client" : playerName.Trim(),
                IsReady = false,
                IsHost = false
            });

            OnStatusMessage?.Invoke($"[Mock] 클라이언트로 접속을 시뮬레이션했습니다 ({ipAddress}:{port})");
            OnConnectionStateChanged?.Invoke(true, false);
            OnPlayerListChanged?.Invoke(_players);
        }

        public void AddSimulatedPlayer()
        {
            if (!_isConnected) return;

            ulong botId = _nextBotId++;
            _players.Add(new LobbyPlayerInfo
            {
                ClientId = botId,
                PlayerName = $"TestPlayer_{botId}",
                IsReady = true,
                IsHost = false
            });

            OnStatusMessage?.Invoke($"[Mock] 가상 플레이어(TestPlayer_{botId})가 입장했습니다.");
            OnPlayerListChanged?.Invoke(_players);
        }

        public void Disconnect()
        {
            _players.Clear();
            _isConnected = false;
            _isHost = false;
            OnStatusMessage?.Invoke("[Mock] 로비에서 퇴장했습니다.");
            OnConnectionStateChanged?.Invoke(false, false);
            OnPlayerListChanged?.Invoke(_players);
        }

        public void ToggleReady()
        {
            for (int i = 0; i < _players.Count; i++)
            {
                if (_players[i].ClientId == _localClientId)
                {
                    var p = _players[i];
                    p.IsReady = !p.IsReady;
                    _players[i] = p;
                    OnStatusMessage?.Invoke(p.IsReady ? "[Mock] 준비 완료" : "[Mock] 준비 취소");
                    OnPlayerListChanged?.Invoke(_players);
                    break;
                }
            }
        }

        public void StartGame(string gameSceneName)
        {
            if (!_isHost)
            {
                OnStatusMessage?.Invoke("호스트만 게임을 시작할 수 있습니다.");
                return;
            }

            OnStatusMessage?.Invoke($"[Mock] 게임 씬({gameSceneName})으로 이동합니다...");
            SceneManager.LoadScene(gameSceneName);
        }

        public void ReturnToLobby(string lobbySceneName)
        {
            Disconnect();
            SceneManager.LoadScene(lobbySceneName);
        }
    }
}
