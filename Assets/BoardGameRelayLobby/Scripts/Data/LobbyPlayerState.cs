using System;
using HaemulBibim.Board;
using Unity.Collections;
using Unity.Netcode;

namespace BoardGameRelayLobby
{
    /// <summary>
    /// 로비 및 게임 참가자의 네트워크 동기화 상태 구조체.
    /// NGO 2.x / 3.x의 NetworkList<T> 요구사항에 따라 INetworkSerializable과 IEquatable을 모두 구현합니다.
    /// </summary>
    public struct LobbyPlayerState : INetworkSerializable, IEquatable<LobbyPlayerState>
    {
        public ulong ClientId;
        public FixedString32Bytes PlayerName;
        public bool IsHost;
        public bool IsReady;
        public PlayerLook Look;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref PlayerName);
            serializer.SerializeValue(ref IsHost);
            serializer.SerializeValue(ref IsReady);
            serializer.SerializeValue(ref Look);
        }

        public bool Equals(LobbyPlayerState other)
        {
            return ClientId == other.ClientId
                   && PlayerName.Equals(other.PlayerName)
                   && IsHost == other.IsHost
                   && IsReady == other.IsReady
                   && Look.Equals(other.Look);
        }

        public override bool Equals(object obj)
        {
            return obj is LobbyPlayerState other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(ClientId, PlayerName, IsHost, IsReady, Look);
        }
    }
}
