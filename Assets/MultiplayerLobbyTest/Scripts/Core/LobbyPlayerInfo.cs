using System;

namespace MultiplayerLobbyTest
{
    [Serializable]
    public struct LobbyPlayerInfo
    {
        public ulong ClientId;
        public string PlayerName;
        public bool IsReady;
        public bool IsHost;
    }
}
