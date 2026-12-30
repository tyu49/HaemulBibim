using System;
using Unity.Netcode;

namespace HaemulBibim.Board
{
    // 콜택시. 주사위를 굴리는 대신 지금 맵의 특수 건물로 바로 가고, 걸어서 도착한 것처럼 그 칸의 이벤트가 열린다.
    public sealed partial class BoardTurnManager
    {
        private const string SpecialMark = "_Special_";
        private const float TaxiTimeoutSeconds = 16f;

        /// <summary>타는 사람, 출발 칸, 도착 칸, 보고 번호</summary>
        public event Action<ulong, int, int, int> TaxiStarted;

        /// <summary>택시로 갈 수 있는 칸이면 건물 이름을 준다.</summary>
        public static bool TryGetTaxiStop(BoardPathNode tile, out string building)
        {
            int mark = tile.name.IndexOf(SpecialMark, StringComparison.Ordinal);
            building = mark < 0 ? null : tile.name.Substring(mark + SpecialMark.Length).Replace('_', ' ');
            return building != null;
        }

        /// <summary>서버 전용. 굴리기 전인 사람만 탈 수 있다.</summary>
        public bool TryTakeTaxi(ulong clientId, int tile)
        {
            if (!IsServer || Phase.Value != BoardTurnPhase.WaitForRoll || rules.Active == null || rules.Active.ClientId != clientId) return false;
            BoardGraph graph = maps[MapIndex.Value].Graph;
            int from = rules.Active.Tile;
            if ((uint)tile >= (uint)graph.Count || tile == from || !TryGetTaxiStop(graph[tile], out _)) return false;

            rules.Active.Tile = tile;
            SyncTile(rules.Active);
            IsSpecialDice.Value = false;
            EnterPresentation(BoardTurnPhase.Moving, TaxiTimeoutSeconds);
            PlayTaxiRpc(clientId, from, tile, sequence);
            return true;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlayTaxiRpc(ulong actor, int from, int to, int id) => TaxiStarted?.Invoke(actor, from, to, id);
    }
}
