using System;
using System.Collections.Generic;
using HaemulBibim.Tyu.Board;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 보드 위 이모트. 누가 무엇을 할지는 서버가 확인하고 모두에게 알려 준다. 턴 진행에는 관여하지 않는다.
    /// 자기 말이 움직이는 동안만 쓸 수 없고, 이모트 중에 말이 움직이면 점프가 이모트를 끊는다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardEmotes : NetworkBehaviour
    {
        /// <summary>이모트 번호 대신 보내면 추던 춤을 멈춘다.</summary>
        public const byte Stop = byte.MaxValue;

        private const string IdleState = "Idle";

        [SerializeField] private TyuBoardTurnManager manager;
        [SerializeField] private EmoteCatalog catalog;
        [Tooltip("TyuBoardTurnView의 Pawns와 같은 순서")]
        [SerializeField] private BoardPlayerMotion[] pawns = new BoardPlayerMotion[4];
        [Tooltip("연속으로 보낼 수 있는 가장 짧은 간격(초)")]
        [SerializeField, Min(0f)] private float interval = 0.4f;
        [SerializeField, Min(0f)] private float blendTime = 0.15f;

        private readonly Dictionary<ulong, double> nextAllowed = new Dictionary<ulong, double>();

        public EmoteCatalog Catalog => catalog;
        public TyuBoardTurnManager Manager => manager;

        /// <summary>내가 지금 이모트를 쓸 수 있는지. 목록 화면을 흐리게 할 때 쓰며, 실제 판정은 서버가 한다.</summary>
        public bool CanUse => IsSpawned && manager.IsSpawned && IsAllowed(NetworkManager.LocalClientId);

        public void Request(byte emote)
        {
            if (CanUse) RequestEmoteRpc(emote);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestEmoteRpc(byte emote, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            if (emote != Stop && emote >= catalog.Count) return;
            if (!manager.IsSpawned || !IsAllowed(sender)) return;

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

            string state = emote == Stop ? IdleState : catalog[emote].state;
            pawn.GetComponent<Animator>().CrossFadeInFixedTime(state, blendTime, 0, 0f);
        }

        private bool IsAllowed(ulong clientId)
        {
            if (manager.IsLoading.Value || SlotOf(clientId) < 0) return false;
            return manager.Phase.Value != TyuBoardTurnPhase.Moving || manager.ActiveClientId.Value != clientId;
        }

        private int SlotOf(ulong clientId)
        {
            foreach (TyuBoardTurnPlayer player in manager.Players)
                if (player.ClientId == clientId) return player.Slot;
            return -1;
        }

        public override void OnNetworkDespawn() => nextAllowed.Clear();
    }
}
