using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>은행 창. 왼쪽은 적금, 오른쪽은 대출이다. 이미 하고 있으면 만기와 금액을 보여 준다.</summary>
    public sealed class BankPanel : FacilityPanel
    {
        /// <summary>적금이나 대출 한쪽</summary>
        [Serializable]
        public sealed class Side
        {
            public Button minus, plus, confirm;
            public TextMeshProUGUI amount, result, rounds, confirmLabel;
            public Image confirmImage;
            public GameObject stepper;
            [NonSerialized] public int Value;
        }

        [SerializeField] private BoardBank bank;
        [SerializeField] private Side savings, loan;
        [SerializeField] private Color on = new Color(1f, 0.76f, 0.16f), off = new Color(0.6f, 0.62f, 0.68f);

        protected override BoardFacility Facility => bank;

        protected override void Awake()
        {
            base.Awake();
            savings.minus.onClick.AddListener(() => Move(savings, -1));
            savings.plus.onClick.AddListener(() => Move(savings, 1));
            loan.minus.onClick.AddListener(() => Move(loan, -1));
            loan.plus.onClick.AddListener(() => Move(loan, 1));
            savings.confirm.onClick.AddListener(ConfirmSavings);
            loan.confirm.onClick.AddListener(ConfirmLoan);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            bank.MineChanged += Refresh;
            bank.Status.Changed += Refresh;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            bank.MineChanged -= Refresh;
            bank.Status.Changed -= Refresh;
        }

        protected override void OnOpened()
        {
            savings.Value = loan.Value = bank.Step * 3;
            Refresh();
        }

        private int Money => bank.Status.GetMoney(bank.NetworkManager.LocalClientId);
        private int SavingsMax => Mathf.Clamp(Money, 0, bank.SavingsLimit) / bank.Step * bank.Step;

        private void Move(Side side, int direction)
        {
            side.Value += direction * bank.Step;
            Refresh();
        }

        private void Refresh()
        {
            if (!IsOpen) return;
            BankAccount mine = bank.Mine;

            int max = SavingsMax;
            savings.Value = Mathf.Clamp(savings.Value, Mathf.Min(bank.Step, max), max);
            loan.Value = Mathf.Clamp(loan.Value, bank.Step, bank.LoanLimit);

            bool saving = mine.Saved > 0, owing = mine.Debt > 0;
            savings.stepper.SetActive(!saving);
            loan.stepper.SetActive(!owing);
            savings.minus.interactable = savings.Value > bank.Step;
            savings.plus.interactable = savings.Value < max;
            loan.minus.interactable = loan.Value > bank.Step;
            loan.plus.interactable = loan.Value < bank.LoanLimit;

            savings.amount.text = MoneyFormatter.Format(savings.Value);
            savings.result.text = "+" + MoneyFormatter.Format(saving ? mine.SavedPayout : bank.PayoutOf(savings.Value));
            savings.rounds.text = $"{(saving ? bank.RoundsLeft(mine.SavedDue) : bank.SavingsRounds)}라운드 뒤";
            // 만기 전에 찾으면 맡긴 돈만 돌려받는다.
            savings.confirmLabel.text = saving ? MoneyFormatter.Format(mine.Saved) + " 찾기" : "맡기기";
            savings.confirmImage.color = saving || savings.Value > 0 ? on : off;

            loan.amount.text = MoneyFormatter.Format(loan.Value);
            loan.result.text = "-" + MoneyFormatter.Format(owing ? mine.Debt : bank.DebtOf(loan.Value));
            loan.rounds.text = $"{(owing ? bank.RoundsLeft(mine.DebtDue) : bank.LoanRounds)}라운드 뒤";
            loan.confirmLabel.text = owing ? MoneyFormatter.Format(Mathf.Clamp(Money, 0, mine.Debt)) + " 갚기" : "빌리기";
            loan.confirmImage.color = !owing || Money > 0 ? on : off;
        }

        private void ConfirmSavings()
        {
            if (bank.Mine.Saved > 0) bank.WithdrawRpc();
            else if (savings.Value > 0) bank.SaveRpc(savings.Value);
            else Refuse(savings.confirm.transform);
        }

        private void ConfirmLoan()
        {
            if (bank.Mine.Debt == 0) bank.BorrowRpc(loan.Value);
            else if (Money > 0) bank.RepayRpc();
            else Refuse(loan.confirm.transform);
        }
    }
}
