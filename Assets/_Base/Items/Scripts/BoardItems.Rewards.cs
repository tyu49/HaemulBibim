using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 미니게임 순위 보상. 1등은 3개, 2등은 2개 중 하나를 고르고 나머지는 하나를 받는다.
    /// 모든 아이템이 같은 확률로 나오고, 한 번에 보여 주는 것끼리만 겹치지 않는다.
    /// </summary>
    public sealed partial class BoardItems
    {
        /// <summary>교체하지 않고 새 아이템을 포기한다는 뜻</summary>
        public const int GiveUp = 254;

        [Header("미니게임 순위 보상")]
        [Tooltip("1등부터 차례로, 몇 개 중에서 고르는지")]
        [SerializeField] private int[] choicesByRank = { 3, 2, 1, 1 };
        [SerializeField] private float rewardSeconds = 20f;

        [Header("미니게임에서 졌을 때 잃는 돈 (1이 1만, 가진 만큼까지만)")]
        [SerializeField, Min(0)] private int lastPlacePenalty = 15;
        [Tooltip("네 명이 했을 때 3등")]
        [SerializeField, Min(0)] private int thirdPlacePenalty = 5;

        private readonly Dictionary<ulong, BoardItemType[]> offers = new Dictionary<ulong, BoardItemType[]>();
        private int rewardTicket;

        /// <summary>내 등수, 고를 수 있는 아이템, 제한 시간, 확인 번호</summary>
        public event Action<int, BoardItemType[], float, int> RewardOffered;
        public event Action RewardClosed;

        /// <summary>서버 전용. 모두 고르면(또는 시간이 지나면) finish를 한 번 부른다.</summary>
        public void GiveRankRewards(IReadOnlyDictionary<ulong, int> ranks, Action finish) => StartCoroutine(RunRewards(ranks, finish));

        private IEnumerator RunRewards(IReadOnlyDictionary<ulong, int> ranks, Action finish)
        {
            if (TakeRankPenalties(ranks)) yield return new WaitForSecondsRealtime(1.4f);

            offers.Clear();
            rewardTicket++;
            foreach (KeyValuePair<ulong, int> entry in ranks)
            {
                if (!NetworkManager.ConnectedClientsIds.Contains(entry.Key)) continue;
                int count = choicesByRank[Mathf.Clamp(entry.Value - 1, 0, choicesByRank.Length - 1)];
                BoardItemType[] options = Draw(count);
                offers[entry.Key] = options;
                OfferRewardRpc(entry.Value, options, rewardSeconds, rewardTicket, RpcTarget.Single(entry.Key, RpcTargetUse.Temp));
            }

            double limit = Time.realtimeSinceStartupAsDouble + rewardSeconds + 1f;
            while (offers.Count > 0 && Time.realtimeSinceStartupAsDouble < limit)
            {
                foreach (ulong gone in offers.Keys.Where(id => !NetworkManager.ConnectedClientsIds.Contains(id)).ToArray()) offers.Remove(gone);
                yield return null;
            }

            // 고르지 않은 사람은 빈칸이 있을 때만 무작위로 하나 받는다.
            foreach (KeyValuePair<ulong, BoardItemType[]> left in offers)
                TryAdd(left.Key, left.Value[UnityEngine.Random.Range(0, left.Value.Length)]);
            offers.Clear();

            yield return new WaitForSecondsRealtime(0.8f);
            CloseRewardRpc();
            finish?.Invoke();
        }

        /// <summary>꼴찌와, 네 명일 때 3등에게서 돈을 뺀다. 모두 같은 등수면 진 사람이 없다.</summary>
        private bool TakeRankPenalties(IReadOnlyDictionary<ulong, int> ranks)
        {
            if (ranks.Count < 2) return false;
            int last = ranks.Values.Max();
            bool taken = false;
            if (last == ranks.Values.Min()) return false;
            foreach (KeyValuePair<ulong, int> entry in ranks)
            {
                int penalty = entry.Value == last ? lastPlacePenalty : ranks.Count >= BoardTurnManager.MaxPlayers && entry.Value == 3 ? thirdPlacePenalty : 0;
                penalty = Mathf.Min(penalty, Mathf.Max(0, status.GetMoney(entry.Key)));
                if (penalty == 0) continue;
                status.AddMoney(entry.Key, -penalty);
                taken = true;
            }
            return taken;
        }

        private BoardItemType[] Draw(int count)
        {
            var pool = Enumerable.Range(0, catalog.Count).ToList();
            var drawn = new BoardItemType[Mathf.Min(count, pool.Count)];
            for (int i = 0; i < drawn.Length; i++)
            {
                int pick = UnityEngine.Random.Range(0, pool.Count);
                drawn[i] = (BoardItemType)pool[pick];
                pool.RemoveAt(pick);
            }
            return drawn;
        }

        /// <summary>slot은 가방이 가득 찼을 때 바꿀 칸, 빈칸이 있으면 NoSlot, 포기하면 GiveUp이다.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void PickRewardRpc(int ticket, int option, int slot, RpcParams rpc = default)
        {
            ulong client = rpc.Receive.SenderClientId;
            if (ticket != rewardTicket || !offers.TryGetValue(client, out BoardItemType[] options) || (uint)option >= (uint)options.Length) return;

            if (slot != GiveUp && !TryAdd(client, options[option]))
            {
                List<BoardItemType> bag = BagOf(client);
                if ((uint)slot >= (uint)bag.Count) return;
                bag[slot] = options[option];
                SendBag(client);
            }
            offers.Remove(client);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void OfferRewardRpc(int rank, BoardItemType[] options, float seconds, int ticket, RpcParams rpc) =>
            RewardOffered?.Invoke(rank, options, seconds, ticket);

        [Rpc(SendTo.ClientsAndHost)]
        private void CloseRewardRpc() => RewardClosed?.Invoke();

        private void ResetRewards()
        {
            offers.Clear();
            RewardClosed?.Invoke();
        }
    }
}
