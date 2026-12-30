using System;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 멈춘 사람이 들르는 건물(백화점, 은행, 감옥)의 공통 진행. 방문이 끝날 때까지 차례를 넘기지 않는다.
    /// </summary>
    public abstract class BoardFacility : NetworkBehaviour
    {
        [SerializeField] protected BoardTurnManager board;
        [SerializeField] protected BoardPlayerStatus status;
        [SerializeField] protected BoardItems items;
        [Tooltip("이름이 이 말로 끝나는 칸에서 열린다.")]
        [SerializeField] private string tileSuffix;
        [Tooltip("지나면 저절로 나온다(초).")]
        [SerializeField] private float visitSeconds = 40f;

        private Action finish;
        private double until;

        /// <summary>서버에서만 쓴다.</summary>
        protected ulong Visitor { get; private set; }
        protected bool IsVisiting => finish != null;

        public BoardItems Items => items;
        public BoardPlayerStatus Status => status;

        /// <summary>들른 사람과 제한 시간</summary>
        public event Action<ulong, float> Opened;
        public event Action Closed;

        public override void OnNetworkSpawn()
        {
            // 같은 칸을 쓰는 예전 미니게임보다 먼저 맡는다.
            if (IsServer) board.LandingHandlers.Insert(0, OnLanded);
        }

        public override void OnNetworkDespawn()
        {
            board.LandingHandlers.Remove(OnLanded);
            finish = null;
            Closed?.Invoke();
        }

        private bool OnLanded(ulong actor, BoardPathNode tile, Action done)
        {
            if (IsVisiting || !tile.name.EndsWith(tileSuffix, StringComparison.Ordinal)) return false;
            finish = done;
            Visitor = actor;
            until = NetworkManager.ServerTime.Time + visitSeconds;
            OpenRpc(actor, visitSeconds);
            OnOpened();
            return true;
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        protected void TransactionSoundRpc() => HaemulAudio.Transaction();

        protected virtual void OnOpened() { }

        protected bool IsVisitor(RpcParams rpc) => IsVisiting && rpc.Receive.SenderClientId == Visitor;

        protected virtual void Update()
        {
            if (!IsSpawned || !IsServer || !IsVisiting) return;
            // 누가 나가서 이미 다음 차례로 넘어갔다.
            if (board.Phase.Value != BoardTurnPhase.MiniGame || board.ActiveClientId.Value != Visitor) Close(false);
            else if (NetworkManager.ServerTime.Time >= until) Close(true);
        }

        protected virtual void Close(bool endTurn)
        {
            Action done = finish;
            finish = null;
            CloseRpc();
            if (endTurn) done?.Invoke();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void LeaveRpc(RpcParams rpc = default)
        {
            if (IsVisitor(rpc) && CanLeave) Close(true);
        }

        protected virtual bool CanLeave => true;

        [Rpc(SendTo.ClientsAndHost)]
        private void OpenRpc(ulong actor, float seconds) => Opened?.Invoke(actor, seconds);

        [Rpc(SendTo.ClientsAndHost)]
        private void CloseRpc() => Closed?.Invoke();
    }
}
