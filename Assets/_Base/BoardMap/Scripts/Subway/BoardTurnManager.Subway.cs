using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 지하철 칸. 멈춘 사람이 이용을 고르면 같은 맵에서 가장 먼 반대편 지하철역의 칸으로 옮긴다.
    /// 이용 여부 확인, 도착 칸, 위치 변경은 서버가 하고 연출은 BoardTurnView가 맡는다.
    /// </summary>
    public sealed partial class BoardTurnManager
    {
        private const string SubwayMark = "_지하철_";

        [Header("지하철(초)")]
        [Tooltip("지나면 이용하지 않는다.")]
        [SerializeField] private float subwayChoiceSeconds = 15f;
        [Tooltip("모두의 연출이 끝나기를 기다리는 최대 시간")]
        [SerializeField] private float subwayTimeoutSeconds = 45f;

        /// <summary>고르는 사람, 출발 칸, 도착 칸, 제한 시간, 확인 번호</summary>
        public event Action<ulong, int, int, float, int> SubwayOffered;
        /// <summary>타는 사람, 출발 칸, 도착 칸, 확인 번호</summary>
        public event Action<ulong, int, int, int> SubwayDeparted;
        /// <summary>이용하지 않았거나 고르던 사람이 나갔다.</summary>
        public event Action SubwayClosed;

        private readonly HashSet<ulong> subwayReports = new HashSet<ulong>();
        private Action finishSubway;
        private ulong subwayActor;
        private int subwayTicket, subwayDestination;
        private bool subwayRiding;
        private double subwayUntil;


        private static bool IsSubway(BoardPathNode tile) => tile.Landmark != null && tile.name.Contains(SubwayMark);

        /// <summary>같은 맵에서 가장 멀리 있는 다른 지하철 칸. 없으면 -1이다.</summary>
        private static int OppositeStation(BoardGraph graph, BoardPathNode from)
        {
            int farthest = -1;
            float best = 0f;
            for (int i = 0; i < graph.Count; i++)
            {
                if (graph[i] == from || !IsSubway(graph[i])) continue;
                float distance = (graph[i].Landmark.position - from.Landmark.position).sqrMagnitude;
                if (distance <= best) continue;
                best = distance;
                farthest = i;
            }

            return farthest;
        }

        private bool OfferSubway(ulong actor, BoardPathNode tile, Action finish)
        {
            if (!IsSubway(tile)) return false;
            BoardEraMap map = maps[MapIndex.Value];
            int destination = OppositeStation(map.Graph, tile);
            if (destination < 0 || map.Train == null) return false;

            finishSubway = finish;
            subwayActor = actor;
            subwayDestination = destination;
            subwayRiding = false;
            subwayUntil = NetworkManager.ServerTime.Time + subwayChoiceSeconds + 0.5;
            OfferSubwayRpc(actor, map.Graph.IndexOf(tile), destination, subwayChoiceSeconds, ++subwayTicket);
            return true;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void OfferSubwayRpc(ulong actor, int from, int to, float seconds, int ticket) =>
            SubwayOffered?.Invoke(actor, from, to, seconds, ticket);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ChooseSubwayRpc(int ticket, bool ride, RpcParams rpc = default)
        {
            if (finishSubway == null || subwayRiding || ticket != subwayTicket || rpc.Receive.SenderClientId != subwayActor ||
                Phase.Value != BoardTurnPhase.MiniGame || !IsActiveSender(rpc)) return;

            if (!ride)
            {
                CloseSubway(true);
                return;
            }

            int from = rules.Active.Tile;
            subwayRiding = true;
            subwayReports.Clear();
            subwayUntil = NetworkManager.ServerTime.Time + subwayTimeoutSeconds;
            rules.Active.Tile = subwayDestination;
            SyncTile(rules.Active);
            DepartSubwayRpc(subwayActor, from, subwayDestination, subwayTicket);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void DepartSubwayRpc(ulong actor, int from, int to, int ticket) => SubwayDeparted?.Invoke(actor, from, to, ticket);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ReportSubwayDoneRpc(int ticket, RpcParams rpc = default)
        {
            if (subwayRiding && ticket == subwayTicket) subwayReports.Add(rpc.Receive.SenderClientId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void CloseSubwayRpc() => SubwayClosed?.Invoke();

        private void TickSubway()
        {
            if (finishSubway == null) return;

            // 누가 나가서 이미 다음 차례로 넘어갔다.
            if (Phase.Value != BoardTurnPhase.MiniGame || ActiveClientId.Value != subwayActor) CloseSubway(false);
            else if (NetworkManager.ServerTime.Time >= subwayUntil || (subwayRiding && EveryoneArrived())) CloseSubway(true);
        }

        private bool EveryoneArrived()
        {
            foreach (BoardMoveRules.Player player in rules.Players)
                if (!subwayReports.Contains(player.ClientId)) return false;
            return true;
        }

        private void CloseSubway(bool endTurn)
        {
            Action finish = finishSubway;
            finishSubway = null;
            if (!subwayRiding) CloseSubwayRpc();
            subwayRiding = false;
            if (endTurn) finish();
        }

        private void ResetSubway()
        {
            finishSubway = null;
            subwayRiding = false;
            SubwayClosed?.Invoke();
        }
    }
}
