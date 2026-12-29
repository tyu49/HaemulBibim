using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 감옥. 반반의 확률로 걸린 사람이 갇히거나, 다른 한 사람을 골라 가둔다. 갇히면 정해진 차례만큼 쉰다.
    /// </summary>
    public sealed class BoardJail : BoardFacility
    {
        [Header("규칙")]
        [SerializeField, Min(1)] private int jailTurns = 2;
        [Tooltip("다른 사람을 대신 가둘 확률. 나머지는 걸린 사람이 갇힌다.")]
        [SerializeField, Range(0f, 1f)] private float sendOtherChance = 0.5f;
        [Tooltip("지나면 무작위로 고른다(초).")]
        [SerializeField] private float chooseSeconds = 12f;

        [Header("연출(초)")]
        [SerializeField] private float spinSeconds = 3.4f;
        [Tooltip("고른 얼굴에 창살이 떨어지는 것을 보여 주는 시간")]
        [SerializeField] private float pickedSeconds = 1f;
        [SerializeField] private float cageSeconds = 2f;

        private ulong? chosen;
        private ulong[] candidates = Array.Empty<ulong>();

        /// <summary>걸린 사람, 다른 사람을 고르게 됐는지, 룰렛이 멈출 때까지의 시간</summary>
        public event Action<ulong, bool, float> Spun;
        /// <summary>고르는 사람, 고를 수 있는 사람들, 제한 시간</summary>
        public event Action<ulong, ulong[], float> Asked;

        /// <summary>지목당한 사람</summary>
        public event Action<ulong> Picked;

        protected override bool CanLeave => false;

        protected override void OnOpened() => StartCoroutine(Run(Visitor));

        protected override void Close(bool endTurn)
        {
            StopAllCoroutines();
            candidates = Array.Empty<ulong>();
            base.Close(endTurn);
        }

        private IEnumerator Run(ulong actor)
        {
            bool sendsOther = UnityEngine.Random.value < sendOtherChance;
            SpinRpc(actor, sendsOther, spinSeconds);
            yield return new WaitForSecondsRealtime(spinSeconds + 0.9f);

            ulong prisoner = actor;
            if (sendsOther)
            {
                candidates = Others(actor);
                if (candidates.Length == 0)
                {
                    Close(true);
                    yield break;
                }

                chosen = null;
                AskRpc(actor, candidates, chooseSeconds);
                double limit = Time.realtimeSinceStartupAsDouble + chooseSeconds + 0.5f;
                while (!chosen.HasValue && Time.realtimeSinceStartupAsDouble < limit) yield return null;
                prisoner = chosen ?? candidates[UnityEngine.Random.Range(0, candidates.Length)];
                chosen = prisoner;
                PickedRpc(prisoner);
                yield return new WaitForSecondsRealtime(pickedSeconds);
            }

            HideRpc();
            // 잡힌 사람은 이 칸으로 끌려온다.
            if (Items.TryGetPlayer(actor, out BoardTurnPlayer here)) board.Relocate(prisoner, here.Tile);
            if (prisoner == actor) board.CancelExtraRoll();
            items.Imprison(prisoner, jailTurns);
            yield return new WaitForSecondsRealtime(cageSeconds);
            Close(true);
        }

        /// <summary>아직 갇히지 않은 다른 사람들</summary>
        private ulong[] Others(ulong actor)
        {
            var list = new List<ulong>();
            foreach (BoardTurnPlayer player in board.Players)
                if (player.ClientId != actor && board.IsPlaying(player) && items.EffectsOf(player.ClientId).JailTurns == 0) list.Add(player.ClientId);
            return list.ToArray();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ChooseRpc(ulong target, RpcParams rpc = default)
        {
            if (IsVisitor(rpc) && !chosen.HasValue && candidates.Contains(target)) chosen = target;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SpinRpc(ulong actor, bool sendsOther, float seconds) => Spun?.Invoke(actor, sendsOther, seconds);

        [Rpc(SendTo.ClientsAndHost)]
        private void AskRpc(ulong actor, ulong[] targets, float seconds) => Asked?.Invoke(actor, targets, seconds);

        [Rpc(SendTo.ClientsAndHost)]
        private void PickedRpc(ulong target) => Picked?.Invoke(target);

        /// <summary>창을 치워 철창이 떨어지는 것을 보여 준다.</summary>
        public event Action Decided;

        [Rpc(SendTo.ClientsAndHost)]
        private void HideRpc() => Decided?.Invoke();
    }
}
