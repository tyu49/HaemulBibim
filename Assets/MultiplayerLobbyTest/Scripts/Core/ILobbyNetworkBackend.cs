using System;
using System.Collections.Generic;

namespace MultiplayerLobbyTest
{
    public interface ILobbyNetworkBackend
    {
        string BackendName { get; }
        bool IsConnected { get; }
        bool IsHost { get; }
        ulong LocalClientId { get; }
        IReadOnlyList<LobbyPlayerInfo> Players { get; }

        event Action<IReadOnlyList<LobbyPlayerInfo>> OnPlayerListChanged;
        event Action<bool, bool> OnConnectionStateChanged;
        event Action<string> OnStatusMessage;

        void StartHost(string playerName, string ipAddress, ushort port);
        void StartClient(string playerName, string ipAddress, ushort port);
        void Disconnect();
        void ToggleReady();
        void StartGame(string gameSceneName);
        void ReturnToLobby(string lobbySceneName);
    }
}
