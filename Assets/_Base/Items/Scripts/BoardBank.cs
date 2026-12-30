using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>한 사람의 통장. 주인에게만 보낸다. 돈은 1이 1만이다.</summary>
    public struct BankAccount : INetworkSerializable
    {
        /// <summary>맡긴 돈과 만기에 받을 돈, 만기 라운드</summary>
        public int Saved, SavedPayout, SavedDue;
        /// <summary>갚을 돈과 저절로 갚는 라운드</summary>
        public int Debt, DebtDue;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Saved);
            serializer.SerializeValue(ref SavedPayout);
            serializer.SerializeValue(ref SavedDue);
            serializer.SerializeValue(ref Debt);
            serializer.SerializeValue(ref DebtDue);
        }
    }

    /// <summary>
    /// 은행. 돈을 맡기면 만기 라운드에 이자를 붙여 돌려받고, 빌리면 만기 라운드에 이자까지 저절로 빠져나간다.
    /// 만기에 돈이 모자라면 가진 만큼 내고, 남은 빚은 라운드마다 조금씩 불어난다.
    /// </summary>
    public sealed class BoardBank : BoardFacility
    {
        [Header("적금 (돈은 1이 1만)")]
        [SerializeField] private int savingsLimit = 100;
        [SerializeField] private int savingsPercent = 20;
        [SerializeField] private int savingsRounds = 3;

        [Header("대출")]
        [SerializeField] private int loanLimit = 100;
        [SerializeField] private int loanPercent = 30;
        [SerializeField] private int loanRounds = 5;
        [Tooltip("만기에 다 갚지 못한 빚에 라운드마다 붙는 이자(%)")]
        [SerializeField] private int overduePercent = 10;

        [Tooltip("금액을 고르는 단위")]
        [SerializeField, Min(1)] private int step = 10;

        private readonly Dictionary<ulong, BankAccount> accounts = new Dictionary<ulong, BankAccount>();

        public BankAccount Mine { get; private set; }
        public event Action MineChanged;

        public int Step => step;
        public int SavingsLimit => savingsLimit;
        public int LoanLimit => loanLimit;
        public int SavingsRounds => savingsRounds;
        public int LoanRounds => loanRounds;
        public int PayoutOf(int amount) => amount + amount * savingsPercent / 100;
        public int DebtOf(int amount) => amount + Mathf.CeilToInt(amount * loanPercent / 100f);
        public int RoundsLeft(int due) => Mathf.Max(0, due - board.Round.Value);

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsServer) board.Round.OnValueChanged += OnRoundChanged;
            RequestMineRpc();
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            board.Round.OnValueChanged -= OnRoundChanged;
            accounts.Clear();
            Mine = default;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SaveRpc(int amount, RpcParams rpc = default)
        {
            if (!IsVisitor(rpc) || !IsValidAmount(amount, Mathf.Min(savingsLimit, status.GetMoney(Visitor)))) return;
            BankAccount account = AccountOf(Visitor);
            if (account.Saved > 0) return;
            account.Saved = amount;
            account.SavedPayout = PayoutOf(amount);
            account.SavedDue = board.Round.Value + savingsRounds;
            status.Transfer(Visitor, -amount);
            SetAccount(Visitor, account);
            TransactionSoundRpc();
        }

        /// <summary>만기 전에 찾는다. 이자는 없다.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void WithdrawRpc(RpcParams rpc = default)
        {
            BankAccount account = AccountOf(Visitor);
            if (!IsVisitor(rpc) || account.Saved == 0) return;
            status.Transfer(Visitor, account.Saved);
            account.Saved = account.SavedPayout = account.SavedDue = 0;
            SetAccount(Visitor, account);
            TransactionSoundRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void BorrowRpc(int amount, RpcParams rpc = default)
        {
            if (!IsVisitor(rpc) || !IsValidAmount(amount, loanLimit)) return;
            BankAccount account = AccountOf(Visitor);
            if (account.Debt > 0) return;
            account.Debt = DebtOf(amount);
            account.DebtDue = board.Round.Value + loanRounds;
            status.Transfer(Visitor, amount);
            SetAccount(Visitor, account);
            TransactionSoundRpc();
        }

        /// <summary>가진 돈으로 갚을 수 있는 만큼 갚는다.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RepayRpc(RpcParams rpc = default)
        {
            BankAccount account = AccountOf(Visitor);
            if (!IsVisitor(rpc)) return;
            int paid = Mathf.Clamp(status.GetMoney(Visitor), 0, account.Debt);
            if (paid == 0) return;
            status.Transfer(Visitor, -paid);
            account.Debt -= paid;
            SetAccount(Visitor, account);
            TransactionSoundRpc();
        }

        private bool IsValidAmount(int amount, int limit) => amount > 0 && amount <= limit && amount % step == 0;

        // ---------- 만기 (서버) ----------

        private void OnRoundChanged(int before, int round)
        {
            // 새 게임이 시작되면 라운드가 1로 돌아간다.
            if (round < before)
            {
                foreach (ulong id in accounts.Keys.ToArray()) SetAccount(id, default);
                return;
            }

            foreach (ulong id in accounts.Keys.ToArray())
            {
                BankAccount account = accounts[id];
                bool changed = false;
                if (account.Saved > 0 && round >= account.SavedDue)
                {
                    status.Transfer(id, account.SavedPayout);
                    items.Show(ItemMoment.Savings, default, id, id, account.SavedPayout);
                    account.Saved = account.SavedPayout = account.SavedDue = 0;
                    changed = true;
                }
                if (account.Debt > 0 && round >= account.DebtDue)
                {
                    int paid = Mathf.Clamp(status.GetMoney(id), 0, account.Debt);
                    status.Transfer(id, -paid);
                    items.Show(ItemMoment.Debt, default, id, id, -paid);
                    account.Debt = Mathf.CeilToInt((account.Debt - paid) * (100 + overduePercent) / 100f);
                    account.DebtDue = round + 1;
                    changed = true;
                }
                if (changed) SetAccount(id, account);
            }
        }

        private BankAccount AccountOf(ulong clientId) => accounts.TryGetValue(clientId, out BankAccount account) ? account : default;

        /// <summary>맡긴 원금에서 빚을 뺀 값. 결산에서 총재산을 셀 때 서버만 쓴다.</summary>
        public int NetOf(ulong clientId)
        {
            BankAccount account = AccountOf(clientId);
            return account.Saved - account.Debt;
        }

        private void SetAccount(ulong clientId, BankAccount account)
        {
            accounts[clientId] = account;
            SendMine(clientId);
        }

        // ---------- 통신 ----------

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestMineRpc(RpcParams rpc = default) => SendMine(rpc.Receive.SenderClientId);

        private void SendMine(ulong clientId) => ReceiveMineRpc(AccountOf(clientId), RpcTarget.Single(clientId, RpcTargetUse.Temp));

        [Rpc(SendTo.SpecifiedInParams)]
        private void ReceiveMineRpc(BankAccount account, RpcParams rpc)
        {
            Mine = account;
            MineChanged?.Invoke();
        }
    }
}
