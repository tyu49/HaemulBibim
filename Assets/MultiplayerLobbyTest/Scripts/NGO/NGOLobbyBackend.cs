using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MultiplayerLobbyTest.NGO
{
    public struct NGOLobbyPlayerState : INetworkSerializable, IEquatable<NGOLobbyPlayerState>
    {
        public ulong ClientId;
        public FixedString32Bytes PlayerName;
        public bool IsReady;
        public bool IsHost;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref PlayerName);
            serializer.SerializeValue(ref IsReady);
            serializer.SerializeValue(ref IsHost);
        }

        public bool Equals(NGOLobbyPlayerState other)
        {
            return ClientId == other.ClientId
                && PlayerName.Equals(other.PlayerName)
                && IsReady == other.IsReady
                && IsHost == other.IsHost;
        }
    }

    /// <summary>
    /// Unity 6.7 LTS + Netcode for GameObjects 2.x (Universal [Rpc] API) 기반 멀티플레이어 로비 백엔드입니다.
    /// </summary>
    public class NGOLobbyBackend : NetworkBehaviour, ILobbyNetworkBackend
    {
        private NetworkList<NGOLobbyPlayerState> _networkPlayers;
        private readonly List<LobbyPlayerInfo> _cachedPlayers = new List<LobbyPlayerInfo>();
        private string _pendingPlayerName = "Player";

        public string BackendName => "Unity Netcode for GameObjects 2.x (NGO)";
        public bool IsConnected => NetworkManager.Singleton != null && (NetworkManager.Singleton.IsClient || NetworkManager.Singleton.IsServer);
        public bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;
        public ulong LocalClientId => NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;
        public IReadOnlyList<LobbyPlayerInfo> Players => _cachedPlayers;

        public event Action<IReadOnlyList<LobbyPlayerInfo>> OnPlayerListChanged;
        public event Action<bool, bool> OnConnectionStateChanged;
        public event Action<string> OnStatusMessage;

        private void Awake()
        {
            _networkPlayers = new NetworkList<NGOLobbyPlayerState>();
        }

        public override void OnNetworkSpawn()
        {
            _networkPlayers.OnListChanged += HandleNetworkListChanged;

            if (IsServer)
            {
                NetworkManager.Singleton.OnClientConnectedCallback += HandleClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;

                AddOrUpdatePlayerServer(NetworkManager.Singleton.LocalClientId, _pendingPlayerName, true, true);
            }
            else if (IsClient)
            {
                SubmitPlayerNameRpc(_pendingPlayerName);
            }

            RebuildCachedList();
            OnConnectionStateChanged?.Invoke(true, IsHost);
            OnStatusMessage?.Invoke(IsHost ? "호스트로 로비를 시작했습니다." : "호스트 로비에 접속했습니다.");
        }

        public override void OnNetworkDespawn()
        {
            if (_networkPlayers != null)
            {
                _networkPlayers.OnListChanged -= HandleNetworkListChanged;
            }

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
            }

            _cachedPlayers.Clear();
            OnConnectionStateChanged?.Invoke(false, false);
            OnPlayerListChanged?.Invoke(_cachedPlayers);
        }

        public void StartHost(string playerName, string ipAddress, ushort port)
        {
            if (NetworkManager.Singleton == null)
            {
                OnStatusMessage?.Invoke("오류: 씬에 NetworkManager가 없습니다.");
                return;
            }

            _pendingPlayerName = string.IsNullOrWhiteSpace(playerName) ? "Host" : playerName.Trim();
            ConfigureTransport(ipAddress, port);

            if (!NetworkManager.Singleton.StartHost())
            {
                OnStatusMessage?.Invoke("호스트 시작에 실패했습니다. 포트가 사용 중인지 확인하세요.");
            }
        }

        public void StartClient(string playerName, string ipAddress, ushort port)
        {
            if (NetworkManager.Singleton == null)
            {
                OnStatusMessage?.Invoke("오류: 씬에 NetworkManager가 없습니다.");
                return;
            }

            _pendingPlayerName = string.IsNullOrWhiteSpace(playerName) ? "Client" : playerName.Trim();
            ConfigureTransport(ipAddress, port);

            OnStatusMessage?.Invoke($"{ipAddress}:{port}에 연결 중...");
            if (!NetworkManager.Singleton.StartClient())
            {
                OnStatusMessage?.Invoke("클라이언트 연결 시작에 실패했습니다.");
            }
        }

        public void Disconnect()
        {
            if (NetworkManager.Singleton != null && IsConnected)
            {
                NetworkManager.Singleton.Shutdown();
            }

            _cachedPlayers.Clear();
            OnConnectionStateChanged?.Invoke(false, false);
            OnPlayerListChanged?.Invoke(_cachedPlayers);
            OnStatusMessage?.Invoke("연결을 종료했습니다.");
        }

        public void ToggleReady()
        {
            if (!IsConnected) return;
            ToggleReadyRpc();
        }

        public void StartGame(string gameSceneName)
        {
            if (!IsHost)
            {
                OnStatusMessage?.Invoke("호스트만 게임을 시작할 수 있습니다.");
                return;
            }

            OnStatusMessage?.Invoke($"모든 플레이어를 {gameSceneName} 씬으로 이동합니다...");
            NetworkManager.Singleton.SceneManager.LoadScene(gameSceneName, LoadSceneMode.Single);
        }

        public void ReturnToLobby(string lobbySceneName)
        {
            if (IsHost && NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.SceneManager.LoadScene(lobbySceneName, LoadSceneMode.Single);
            }
            else
            {
                Disconnect();
                SceneManager.LoadScene(lobbySceneName);
            }
        }

        private void ConfigureTransport(string ipAddress, ushort port)
        {
            var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            if (transport != null)
            {
                string safeIp = string.IsNullOrWhiteSpace(ipAddress) ? "127.0.0.1" : ipAddress.Trim();
                transport.SetConnectionData(safeIp, port);
            }
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (!IsServer) return;
            if (clientId == NetworkManager.Singleton.LocalClientId) return;

            AddOrUpdatePlayerServer(clientId, $"Player_{clientId}", false, false);
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (!IsServer) return;

            for (int i = _networkPlayers.Count - 1; i >= 0; i--)
            {
                if (_networkPlayers[i].ClientId == clientId)
                {
                    _networkPlayers.RemoveAt(i);
                    break;
                }
            }
        }

        // NGO 2.x Universal RPC API (RequireOwnership defaults to false)
        [Rpc(SendTo.Server)]
        private void SubmitPlayerNameRpc(string playerName, RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            string safeName = string.IsNullOrWhiteSpace(playerName) ? $"Player_{senderId}" : playerName.Trim();
            AddOrUpdatePlayerServer(senderId, safeName, false, senderId == NetworkManager.ServerClientId);
        }

        [Rpc(SendTo.Server)]
        private void ToggleReadyRpc(RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            for (int i = 0; i < _networkPlayers.Count; i++)
            {
                if (_networkPlayers[i].ClientId == senderId)
                {
                    var state = _networkPlayers[i];
                    state.IsReady = !state.IsReady;
                    _networkPlayers[i] = state;
                    break;
                }
            }
        }

        private void AddOrUpdatePlayerServer(ulong clientId, string playerName, bool isReady, bool isHost)
        {
            var newState = new NGOLobbyPlayerState
            {
                ClientId = clientId,
                PlayerName = new FixedString32Bytes(playerName),
                IsReady = isReady,
                IsHost = isHost
            };

            for (int i = 0; i < _networkPlayers.Count; i++)
            {
                if (_networkPlayers[i].ClientId == clientId)
                {
                    newState.IsReady = _networkPlayers[i].IsReady;
                    _networkPlayers[i] = newState;
                    return;
                }
            }

            _networkPlayers.Add(newState);
        }

        private void HandleNetworkListChanged(NetworkListEvent<NGOLobbyPlayerState> changeEvent)
        {
            RebuildCachedList();
        }

        private void RebuildCachedList()
        {
            _cachedPlayers.Clear();
            if (_networkPlayers == null) return;

            for (int i = 0; i < _networkPlayers.Count; i++)
            {
                var p = _networkPlayers[i];
                _cachedPlayers.Add(new LobbyPlayerInfo
                {
                    ClientId = p.ClientId,
                    PlayerName = p.PlayerName.ToString(),
                    IsReady = p.IsReady,
                    IsHost = p.IsHost
                });
            }

            OnPlayerListChanged?.Invoke(_cachedPlayers);
        }
    }
}
