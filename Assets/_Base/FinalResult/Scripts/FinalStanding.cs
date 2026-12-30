using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>한 판이 끝났을 때 한 사람의 성적</summary>
    public struct FinalStanding : INetworkSerializable
    {
        public ulong ClientId;
        public FixedString64Bytes Name;
        /// <summary>가진 돈과 맡긴 돈에서 빚을 뺀 총재산. 1이 1만이다.</summary>
        public int Assets;
        public PlayerLook Look;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Name);
            serializer.SerializeValue(ref Assets);
            serializer.SerializeValue(ref Look);
        }
    }

    /// <summary>보드 씬이 닫힌 뒤 결산 씬에 넘길 성적. 서버에만 있다.</summary>
    public static class FinalStandings
    {
        public const string SceneName = "FinalResultCyber";

        /// <summary>1등부터 순서대로</summary>
        public static FinalStanding[] Ranked { get; private set; } = Array.Empty<FinalStanding>();
        /// <summary>다시 할 때 열 보드 씬</summary>
        public static string BoardScene { get; private set; }

        public static void Set(FinalStanding[] ranked, string boardScene)
        {
            Ranked = ranked;
            BoardScene = boardScene;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Set(Array.Empty<FinalStanding>(), null);
    }
}
