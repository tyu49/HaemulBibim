using System;

namespace HaemulBibim.Tyu.Board
{
    public enum BankTransactionMode : byte
    {
        Borrow = 0,
        Repay = 1
    }

    public readonly struct BankLoanPreview
    {
        public readonly int CashAfter;
        public readonly int DebtAfter;
        public readonly int MaxAmount;
        public readonly bool CanExecute;
        public readonly string Reason;

        public BankLoanPreview(int cashAfter, int debtAfter, int maxAmount, bool canExecute, string reason)
        {
            CashAfter = cashAfter;
            DebtAfter = debtAfter;
            MaxAmount = maxAmount;
            CanExecute = canExecute;
            Reason = reason;
        }
    }

    public static class BankLoanRules
    {
        public const int DefaultMaxLoanLimit = 200;
        public const int DefaultStepAmount = 10;

        public static int GetMaxBorrowAmount(int currentDebt, int maxLoanLimit) =>
            Math.Max(0, maxLoanLimit - Math.Max(0, currentDebt));

        public static int GetMaxRepayAmount(int currentCash, int currentDebt) =>
            Math.Max(0, Math.Min(currentCash, currentDebt));

        public static int GetMaxAmount(BankTransactionMode mode, int currentCash, int currentDebt, int maxLoanLimit) =>
            mode == BankTransactionMode.Borrow
                ? GetMaxBorrowAmount(currentDebt, maxLoanLimit)
                : GetMaxRepayAmount(currentCash, currentDebt);

        public static int ClampAmount(BankTransactionMode mode, int requested, int currentCash, int currentDebt, int maxLoanLimit)
        {
            int max = GetMaxAmount(mode, currentCash, currentDebt, maxLoanLimit);
            return Math.Max(0, Math.Min(requested, max));
        }

        public static BankLoanPreview Evaluate(
            BankTransactionMode mode,
            int amount,
            int currentCash,
            int currentDebt,
            int maxLoanLimit)
        {
            int max = GetMaxAmount(mode, currentCash, currentDebt, maxLoanLimit);
            int clamped = Math.Max(0, Math.Min(amount, max));

            if (mode == BankTransactionMode.Borrow)
            {
                if (max <= 0)
                    return new BankLoanPreview(currentCash, currentDebt, 0, false, "대출 한도에 도달했습니다.");
                if (clamped <= 0)
                    return new BankLoanPreview(currentCash, currentDebt, max, false, "대출할 금액을 선택해 주세요.");
                return new BankLoanPreview(currentCash + clamped, currentDebt + clamped, max, true, string.Empty);
            }

            if (currentDebt <= 0)
                return new BankLoanPreview(currentCash, currentDebt, 0, false, "갚을 대출금이 없습니다.");
            if (currentCash <= 0)
                return new BankLoanPreview(currentCash, currentDebt, 0, false, "보유 현금이 부족합니다.");
            if (clamped <= 0)
                return new BankLoanPreview(currentCash, currentDebt, max, false, "상환할 금액을 선택해 주세요.");

            return new BankLoanPreview(currentCash - clamped, currentDebt - clamped, max, true, string.Empty);
        }
    }
}
