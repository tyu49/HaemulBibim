using System;
using System.Collections;
using System.Collections.Generic;
using HaemulBibim.ArmWrestle;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 아이템 가방과 효과. 뽑기, 사용, 판정은 서버가 하고 클라이언트는 의도만 보낸다.
    /// 가방은 주인에게만 보내고, 걸려 있는 효과는 모두에게 보인다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed partial class BoardItems : NetworkBehaviour, IBoardTurnItems
    {
        public const int NoSlot = 255;

        [SerializeField] private BoardTurnManager board;
        [SerializeField] private BoardPlayerStatus status;
        [SerializeField] private PlayerCorners corners;
        [SerializeField] private ItemCatalog catalog;
        [SerializeField] private BoardMiniGames miniGames;
        [Tooltip("도전장을 쓰면 여기서 1대1로 겨룬다.")]
        [SerializeField] private BoardArmWrestle duel;

        [Header("규칙 (돈은 1이 1만)")]
        [SerializeField, Range(1, 3)] private int bagSize = 3;
        [SerializeField, Range(0, 100)] private int stealPercent = 20;
        [SerializeField, Range(0, 100)] private int payCutPercent = 25;
        [SerializeField] private Vector2Int lotteryPrize = new Vector2Int(5, 30);
        [SerializeField] private int statGain = 3;
        [SerializeField] private int challengePrize = 30, challengePenalty = 20;

        private readonly Dictionary<ulong, List<BoardItemType>> bags = new Dictionary<ulong, List<BoardItemType>>();
        private readonly List<BoardItemType> myBag = new List<BoardItemType>();
        private NetworkList<BoardItemEffects> effects;

        /// <summary>내 가방, 누군가의 효과, 고를 수 있는 상태가 바뀌었다.</summary>
        public event Action Changed;
        public event Action<ItemShow> Shown;

        public BoardTurnManager Board => board;
        public PlayerCorners Corners => corners;
        public ItemCatalog Catalog => catalog;
        public IReadOnlyList<BoardItemType> MyBag => myBag;
        public int BagSize => bagSize;
        public bool IsMyBagFull => myBag.Count >= bagSize;

        private void Awake() => effects = new NetworkList<BoardItemEffects>();

        public override void OnDestroy()
        {
            effects?.Dispose();
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            effects.OnListChanged += OnEffectsChanged;
            if (IsServer)
            {
                board.Items = this;
                status.AdjustMoney = AdjustMoney;
                miniGames.RewardHandler = GiveRankRewards;
            }
            RequestMyBagRpc();
        }

        public override void OnNetworkDespawn()
        {
            effects.OnListChanged -= OnEffectsChanged;
            StopAllCoroutines();
            if (IsServer)
            {
                board.Items = null;
                status.AdjustMoney = null;
                miniGames.RewardHandler = null;
            }
            bags.Clear();
            myBag.Clear();
            ResetRewards();
            Changed?.Invoke();
        }

        // ---------- 누구나 읽는 값 ----------

        public BoardItemEffects EffectsOf(ulong clientId)
        {
            foreach (BoardItemEffects entry in effects)
                if (entry.ClientId == clientId) return entry;
            return new BoardItemEffects { ClientId = clientId };
        }

        public bool TryGetPlayer(ulong clientId, out BoardTurnPlayer found)
        {
            foreach (BoardTurnPlayer player in board.Players)
            {
                if (player.ClientId != clientId) continue;
                found = player;
                return true;
            }
            found = default;
            return false;
        }

        /// <summary>지금 이 아이템을 그 상대에게 쓸 수 있는지. 화면과 서버가 같은 기준을 쓴다.</summary>
        public bool CanUse(BoardItemType type, ulong user, ulong target)
        {
            ItemCatalog.Entry entry = catalog[type];
            if (entry.automatic || !IsSpawned || !board.IsSpawned || board.ActiveClientId.Value != user) return false;
            if (board.Phase.Value != (type == BoardItemType.Reroll ? BoardTurnPhase.Reroll : BoardTurnPhase.WaitForRoll)) return false;
            if (entry.targeted && (target == user || !TryGetPlayer(target, out _))) return false;

            switch (type)
            {
                case BoardItemType.Pickpocket: return StolenFrom(target) > 0;
                case BoardItemType.PayCut: return !EffectsOf(target).PayCut;
                case BoardItemType.Banana: return !EffectsOf(target).Banana;
                case BoardItemType.GoldenPig: return !EffectsOf(user).GoldenPig;
                case BoardItemType.GoldenDice: return !board.IsSpecialDice.Value;
                default: return true;
            }
        }

        private int StolenFrom(ulong clientId)
        {
            int money = Mathf.Max(0, status.GetMoney(clientId));
            return money == 0 ? 0 : Mathf.Max(1, money * stealPercent / 100);
        }

        // ---------- 클라이언트 → 서버 ----------

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestMyBagRpc(RpcParams rpc = default) => SendBag(rpc.Receive.SenderClientId);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void UseRpc(int slot, BoardItemType expected, ulong target, RpcParams rpc = default)
        {
            ulong user = rpc.Receive.SenderClientId;
            List<BoardItemType> bag = BagOf(user);
            // 가방이 그사이 바뀌었으면 엉뚱한 것을 쓰지 않는다. 콜택시는 갈 곳이 필요해 따로 받는다.
            if (expected == BoardItemType.Taxi || (uint)slot >= (uint)bag.Count || bag[slot] != expected || !CanUse(expected, user, target)) return;

            bool targeted = catalog[expected].targeted;
            if (targeted && (!TryGetPlayer(target, out BoardTurnPlayer rival) || !board.IsPlaying(rival))) return;
            if (!targeted) target = user;

            RemoveAt(user, slot);
            board.KeepRollTime(10f);
            if (targeted && TryRemove(target, BoardItemType.Shield))
            {
                Show(ItemMoment.Shielded, expected, user, target);
                return;
            }

            Apply(expected, user, target);
        }

        /// <summary>콜택시를 써서 고른 건물 칸으로 간다. 갈 수 없는 곳이면 아이템이 그대로 남는다.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void UseTaxiRpc(int tile, RpcParams rpc = default)
        {
            ulong user = rpc.Receive.SenderClientId;
            if (!CanUse(BoardItemType.Taxi, user, user) || !BagOf(user).Contains(BoardItemType.Taxi) || !board.TryTakeTaxi(user, tile)) return;
            TryRemove(user, BoardItemType.Taxi);
            Show(ItemMoment.Used, BoardItemType.Taxi, user, user);
        }

        // ---------- 효과 (서버) ----------

        private void Apply(BoardItemType type, ulong user, ulong target)
        {
            BoardItemEffects state = EffectsOf(target);
            int amount = 0;
            switch (type)
            {
                case BoardItemType.Pickpocket:
                    if (TryRemove(target, BoardItemType.Insurance))
                    {
                        Show(ItemMoment.Insured, type, user, target);
                        return;
                    }
                    amount = StolenFrom(target);
                    status.Transfer(target, -amount);
                    status.Transfer(user, amount);
                    break;
                case BoardItemType.PayCut:
                    state.PayCut = true;
                    SetEffects(state);
                    break;
                case BoardItemType.Banana:
                    state.Banana = true;
                    SetEffects(state);
                    break;
                case BoardItemType.GoldenPig:
                    state.GoldenPig = true;
                    SetEffects(state);
                    break;
                case BoardItemType.Lottery:
                    amount = UnityEngine.Random.Range(lotteryPrize.x, lotteryPrize.y + 1);
                    status.Transfer(user, amount);
                    break;
                case BoardItemType.Protein: status.AddStat(user, StatType.Strength, statGain); break;
                case BoardItemType.Vitamin: status.AddStat(user, StatType.Health, statGain); break;
                case BoardItemType.Textbook: status.AddStat(user, StatType.Intelligence, statGain); break;
                case BoardItemType.Reroll: board.Reroll(); break;
                case BoardItemType.GoldenDice: board.GrantSpecialDice(); break;
                case BoardItemType.Challenge: StartCoroutine(Challenge(user, target)); break;
            }

            Show(ItemMoment.Used, type, user, target, amount);
        }

        private IEnumerator Challenge(ulong user, ulong target)
        {
            if (!board.TryPauseTurn(out Action resume))
            {
                TryAdd(user, BoardItemType.Challenge);
                yield break;
            }

            yield return new WaitForSecondsRealtime(2.2f);
            ulong winner = ulong.MaxValue;
            bool done = false;
            if (duel.StartDuel(user, target, result => { winner = result; done = true; }))
                while (!done) yield return null;

            if (winner == user || winner == target)
            {
                status.AddMoney(winner, challengePrize);
                status.AddMoney(winner == user ? target : user, -challengePenalty);
                yield return new WaitForSecondsRealtime(1.4f);
            }
            // 열지 못했으면 도전장을 돌려준다.
            else TryAdd(user, BoardItemType.Challenge);
            resume();
        }

        /// <summary>서버 전용. 라이벌 이벤트 카드의 1대1. 이긴 사람이 prize를 받고 차례가 끝난다.</summary>
        public void StartRivalDuel(ulong user, ulong rival, int prize)
        {
            if (IsServer && board.TryPauseTurn(out Action resume)) StartCoroutine(RivalDuel(user, rival, prize, resume));
        }

        private IEnumerator RivalDuel(ulong user, ulong rival, int prize, Action resume)
        {
            ulong winner = ulong.MaxValue;
            bool done = false;
            if (duel.StartDuel(user, rival, result => { winner = result; done = true; }))
                while (!done) yield return null;

            if (winner == user || winner == rival)
            {
                status.AddMoney(winner, prize);
                yield return new WaitForSecondsRealtime(1.4f);
            }
            resume();
        }

        /// <summary>벌거나 잃을 돈에 황금 돼지, 감봉, 보험증을 적용한다. BoardPlayerStatus가 부른다.</summary>
        private int AdjustMoney(ulong clientId, int amount)
        {
            if (amount < 0)
            {
                if (!TryRemove(clientId, BoardItemType.Insurance)) return amount;
                Show(ItemMoment.Insured, BoardItemType.Insurance, clientId, clientId, -amount);
                return 0;
            }

            BoardItemEffects state = EffectsOf(clientId);
            if (amount == 0 || !state.GoldenPig && !state.PayCut) return amount;
            if (state.GoldenPig)
            {
                amount *= 2;
                Show(ItemMoment.Doubled, BoardItemType.GoldenPig, clientId, clientId, amount);
            }
            if (state.PayCut)
            {
                amount = Mathf.FloorToInt(amount * (100 - payCutPercent) / 100f + 0.5f);
                Show(ItemMoment.Cut, BoardItemType.PayCut, clientId, clientId, amount);
            }
            state.GoldenPig = state.PayCut = false;
            SetEffects(state);
            return amount;
        }

        // ---------- 턴 진행이 묻는 것 (서버) ----------

        public bool TakeJailTurn(ulong clientId)
        {
            BoardItemEffects state = EffectsOf(clientId);
            if (state.JailTurns == 0) return false;
            state.JailTurns--;
            SetEffects(state);
            return true;
        }

        public bool CanReroll(ulong clientId) => BagOf(clientId).Contains(BoardItemType.Reroll);

        public int AdjustSteps(ulong clientId, int steps)
        {
            BoardItemEffects state = EffectsOf(clientId);
            if (!state.Banana) return steps;
            state.Banana = false;
            SetEffects(state);
            steps = (steps + 1) / 2;
            Show(ItemMoment.Halved, BoardItemType.Banana, clientId, clientId, steps);
            return steps;
        }

        public void Imprison(ulong clientId, int turns)
        {
            BoardItemEffects state = EffectsOf(clientId);
            state.JailTurns = (byte)Mathf.Clamp(turns, 0, 99);
            SetEffects(state);
        }

        private void SetEffects(BoardItemEffects state)
        {
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i].ClientId != state.ClientId) continue;
                effects[i] = state;
                return;
            }
            effects.Add(state);
        }

        // ---------- 가방 (서버) ----------

        public IReadOnlyList<BoardItemType> Peek(ulong clientId) => BagOf(clientId);
        public bool IsFull(ulong clientId) => BagOf(clientId).Count >= bagSize;

        public bool TryAdd(ulong clientId, BoardItemType type)
        {
            if (IsFull(clientId)) return false;
            BagOf(clientId).Add(type);
            SendBag(clientId);
            return true;
        }

        public void RemoveAt(ulong clientId, int slot)
        {
            BagOf(clientId).RemoveAt(slot);
            SendBag(clientId);
        }

        private bool TryRemove(ulong clientId, BoardItemType type)
        {
            int slot = BagOf(clientId).IndexOf(type);
            if (slot < 0) return false;
            RemoveAt(clientId, slot);
            return true;
        }

        private List<BoardItemType> BagOf(ulong clientId)
        {
            if (!bags.TryGetValue(clientId, out List<BoardItemType> bag)) bags[clientId] = bag = new List<BoardItemType>();
            return bag;
        }

        // ---------- 서버 → 클라이언트 ----------

        private void SendBag(ulong clientId) =>
            ReceiveBagRpc(BagOf(clientId).ToArray(), RpcTarget.Single(clientId, RpcTargetUse.Temp));

        [Rpc(SendTo.SpecifiedInParams)]
        private void ReceiveBagRpc(BoardItemType[] items, RpcParams rpc)
        {
            myBag.Clear();
            myBag.AddRange(items);
            Changed?.Invoke();
        }

        public void Show(ItemMoment moment, BoardItemType item, ulong from, ulong to, int amount = 0) =>
            ShowRpc(new ItemShow { Moment = moment, Item = item, From = from, To = to, Amount = amount });

        [Rpc(SendTo.ClientsAndHost)]
        private void ShowRpc(ItemShow show) => Shown?.Invoke(show);

        private void OnEffectsChanged(NetworkListEvent<BoardItemEffects> _) => Changed?.Invoke();
    }
}
