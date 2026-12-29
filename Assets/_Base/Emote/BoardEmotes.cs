using System;
using System.Collections.Generic;
using HaemulBibim.Tyu.Board;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 보드 위 이모트. 누가 무엇을 할지는 서버가 확인하고 모두에게 알려 준다. 턴 진행에는 관여하지 않는다.
    /// 자기 말이 움직이는 동안과 맵 전환 컷신 중에는 쓸 수 없고, 이모트 중에 말이 움직이거나 맵이 바뀌면 끊긴다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardEmotes : NetworkBehaviour
    {
        /// <summary>이모트 번호 대신 보내면 추던 춤을 멈춘다.</summary>
        public const byte Stop = byte.MaxValue;

        private const string IdleState = "Idle";

        [Header("턴 진행 (씬에 있는 쪽 하나만 연결한다)")]
        [Tooltip("맵 하나로 진행하는 Test_BoardMap_Edited")]
        [SerializeField] private TyuBoardTurnManager manager;
        [Tooltip("맵이 바뀌는 Test_BoardMap")]
        [SerializeField] private BoardTurnManager mapManager;

        [Header("이모트")]
        [SerializeField] private EmoteCatalog catalog;
        [Tooltip("턴 진행 화면(BoardTurnView)의 Pawns와 같은 순서")]
        [SerializeField] private BoardPlayerMotion[] pawns = new BoardPlayerMotion[4];
        [Tooltip("연속으로 보낼 수 있는 가장 짧은 간격(초)")]
        [SerializeField, Min(0f)] private float interval = 0.4f;
        [SerializeField, Min(0f)] private float blendTime = 0.15f;

        private readonly Dictionary<ulong, double> nextAllowed = new Dictionary<ulong, double>();

        public EmoteCatalog Catalog => catalog;

        /// <summary>목록을 열 수 있는 상태인지. 로딩, 맵 전환 컷신, 미니게임 중에는 false다.</summary>
        public bool IsReady
        {
            get
            {
                if (!IsSpawned) return false;
                if (mapManager == null) return manager.IsSpawned && !manager.IsLoading.Value;
                // 이 씬의 말은 게임이 시작되고 첫 컷신이 끝나야 나타난다.
                return mapManager.IsSpawned && !mapManager.IsLoading.Value
                    && mapManager.Phase.Value != BoardTurnPhase.Waiting && mapManager.Phase.Value != BoardTurnPhase.MapChange
                    && mapManager.Phase.Value != BoardTurnPhase.MiniGame;
            }
        }

        /// <summary>내가 갈림길을 고를 차례인지</summary>
        public bool IsChoosingBranch => IsReady && (mapManager == null
            ? manager.IsMyTurn && manager.Phase.Value == TyuBoardTurnPhase.ChooseBranch
            : mapManager.IsMyTurn && mapManager.Phase.Value == BoardTurnPhase.ChooseBranch);

        /// <summary>내가 지금 이모트를 쓸 수 있는지. 목록 화면을 흐리게 할 때 쓰며, 실제 판정은 서버가 한다.</summary>
        public bool CanUse => IsReady && IsAllowed(NetworkManager.LocalClientId);

        public void Request(byte emote)
        {
            if (CanUse) RequestEmoteRpc(emote);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestEmoteRpc(byte emote, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            if (emote != Stop && emote >= catalog.Count) return;
            if (!IsReady || !IsAllowed(sender)) return;

            double now = NetworkManager.ServerTime.Time;
            if (nextAllowed.TryGetValue(sender, out double allowed) && now < allowed) return;
            nextAllowed[sender] = now + interval;
            PlayEmoteRpc((byte)SlotOf(sender), emote);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlayEmoteRpc(byte slot, byte emote)
        {
            if (slot >= pawns.Length) return;
            BoardPlayerMotion pawn = pawns[slot];
            // 이 화면에서는 이동 연출이 아직 안 끝났을 수 있다. 점프는 절대 끊지 않는다.
            if (!pawn.isActiveAndEnabled || pawn.IsJumping) return;

            Play(pawn, emote == Stop ? IdleState : catalog[emote].state);
        }

        private bool IsAllowed(ulong clientId)
        {
            if (SlotOf(clientId) < 0) return false;
            return mapManager == null
                ? manager.Phase.Value != TyuBoardTurnPhase.Moving || manager.ActiveClientId.Value != clientId
                : mapManager.Phase.Value != BoardTurnPhase.Moving || mapManager.ActiveClientId.Value != clientId;
        }

        private int SlotOf(ulong clientId)
        {
            if (mapManager != null)
            {
                foreach (BoardTurnPlayer player in mapManager.Players)
                    if (player.ClientId == clientId) return player.Slot;
                return -1;
            }

            foreach (TyuBoardTurnPlayer player in manager.Players)
                if (player.ClientId == clientId) return player.Slot;
            return -1;
        }

        private void Play(BoardPlayerMotion pawn, string state) =>
            pawn.GetComponent<Animator>().CrossFadeInFixedTime(state, blendTime, 0, 0f);

        /// <summary>컷신에서 섬에 튀어나올 때 추던 춤이 이어지지 않게 모두 멈춘다.</summary>
        private void OnMapChangeStarted(int map, int id)
        {
            foreach (BoardPlayerMotion pawn in pawns)
                if (pawn.isActiveAndEnabled && !pawn.IsJumping) Play(pawn, IdleState);
        }

        public override void OnNetworkSpawn()
        {
            if (mapManager != null) mapManager.MapChangeStarted += OnMapChangeStarted;
        }

        public override void OnNetworkDespawn()
        {
            if (mapManager != null) mapManager.MapChangeStarted -= OnMapChangeStarted;
            nextAllowed.Clear();
        }
    }
}
