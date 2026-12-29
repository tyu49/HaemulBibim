using System;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace HaemulBibim.Tyu.Board
{
    public sealed class BoardBankLoanPopupPanel : MonoBehaviour
    {
        private static readonly Color32 InkColor = new(0x12, 0x1A, 0x29, 0xFF);
        private static readonly Color32 TabInactiveBgColor = new(0xE6, 0xD3, 0xAF, 0xFF);
        private static readonly Color32 MutedTextColor = new(0x59, 0x61, 0x73, 0xFF);
        private static readonly Color32 GoldColor = new(0xFF, 0xC2, 0x29, 0xFF);
        private static readonly Color32 GreenColor = new(0x2E, 0x9E, 0x4F, 0xFF);

        [Header("팝업 루트")]
        [SerializeField] private CanvasGroup dim;
        [SerializeField] private RectTransform card;
        [SerializeField] private UnityEngine.UI.RawImage artwork;

        [Header("요약 정보")]
        [SerializeField] private TextMeshProUGUI cashValueLabel;
        [SerializeField] private TextMeshProUGUI debtValueLabel;
        [SerializeField] private TextMeshProUGUI limitValueLabel;

        [Header("모드 탭")]
        [SerializeField] private UnityEngine.UI.Button borrowTabButton;
        [SerializeField] private UnityEngine.UI.Button repayTabButton;
        [SerializeField] private UnityEngine.UI.Image borrowTabBg;
        [SerializeField] private UnityEngine.UI.Image repayTabBg;
        [SerializeField] private TextMeshProUGUI borrowTabLabel;
        [SerializeField] private TextMeshProUGUI repayTabLabel;

        [Header("금액 조작")]
        [SerializeField] private UnityEngine.UI.Button stepMinusButton;
        [SerializeField] private UnityEngine.UI.Button stepPlusButton;
        [SerializeField] private UnityEngine.UI.Button resetButton;
        [SerializeField] private UnityEngine.UI.Button quick10Button;
        [SerializeField] private UnityEngine.UI.Button quick50Button;
        [SerializeField] private UnityEngine.UI.Button maxButton;
        [SerializeField] private TextMeshProUGUI selectedAmountLabel;
        [SerializeField] private TextMeshProUGUI maxButtonLabel;
        [SerializeField] private UnityEngine.UI.Slider amountSlider;
        [SerializeField] private UnityEngine.UI.Image sliderFillImage;

        [Header("미리보기 및 액션")]
        [SerializeField] private TextMeshProUGUI previewLabel;
        [SerializeField] private UnityEngine.UI.Button confirmButton;
        [SerializeField] private UnityEngine.UI.Button cancelButton;
        [SerializeField] private TextMeshProUGUI confirmButtonLabel;
        [SerializeField] private TextMeshProUGUI timerLabel;

        private BankTransactionMode mode = BankTransactionMode.Borrow;
        private int currentCash;
        private int currentDebt;
        private int maxLoanLimit;
        private int stepAmount = BankLoanRules.DefaultStepAmount;
        private int selectedAmount;
        private float closesAt;
        private bool isShowing;
        private bool suppressSlider;

        public event Action<BankTransactionMode, int> Confirmed;
        public event Action Cancelled;

        private void Awake()
        {
            if (borrowTabButton != null) borrowTabButton.onClick.AddListener(() => SetMode(BankTransactionMode.Borrow));
            if (repayTabButton != null) repayTabButton.onClick.AddListener(() => SetMode(BankTransactionMode.Repay));
            if (stepMinusButton != null) stepMinusButton.onClick.AddListener(() => AdjustAmount(-stepAmount));
            if (stepPlusButton != null) stepPlusButton.onClick.AddListener(() => AdjustAmount(stepAmount));
            if (resetButton != null) resetButton.onClick.AddListener(() => SetAmount(0));
            if (quick10Button != null) quick10Button.onClick.AddListener(() => AdjustAmount(10));
            if (quick50Button != null) quick50Button.onClick.AddListener(() => AdjustAmount(50));
            if (maxButton != null) maxButton.onClick.AddListener(SetMaxAmount);
            if (amountSlider != null) amountSlider.onValueChanged.AddListener(OnSliderChanged);
            if (confirmButton != null) confirmButton.onClick.AddListener(HandleConfirm);
            if (cancelButton != null) cancelButton.onClick.AddListener(HandleCancel);

            Hide();
        }

        private void OnDestroy()
        {
            if (borrowTabButton != null) borrowTabButton.onClick.RemoveAllListeners();
            if (repayTabButton != null) repayTabButton.onClick.RemoveAllListeners();
            if (stepMinusButton != null) stepMinusButton.onClick.RemoveAllListeners();
            if (stepPlusButton != null) stepPlusButton.onClick.RemoveAllListeners();
            if (resetButton != null) resetButton.onClick.RemoveAllListeners();
            if (quick10Button != null) quick10Button.onClick.RemoveAllListeners();
            if (quick50Button != null) quick50Button.onClick.RemoveAllListeners();
            if (maxButton != null) maxButton.onClick.RemoveAllListeners();
            if (amountSlider != null) amountSlider.onValueChanged.RemoveListener(OnSliderChanged);
            if (confirmButton != null) confirmButton.onClick.RemoveListener(HandleConfirm);
            if (cancelButton != null) cancelButton.onClick.RemoveListener(HandleCancel);
        }

        public void Open(int cash, int debt, int limit, int step, float timeoutSeconds, Texture2D bankTexture = null)
        {
            if (dim == null || card == null)
                return;

            Tween.StopAll(dim);
            Tween.StopAll(card);

            currentCash = Mathf.Max(0, cash);
            currentDebt = Mathf.Max(0, debt);
            maxLoanLimit = Mathf.Max(0, limit);
            stepAmount = Mathf.Max(1, step);
            closesAt = Time.unscaledTime + Mathf.Max(1f, timeoutSeconds);
            isShowing = true;

            if (artwork != null && bankTexture != null)
                artwork.texture = bankTexture;

            int borrowMax = BankLoanRules.GetMaxBorrowAmount(currentDebt, maxLoanLimit);
            int repayMax = BankLoanRules.GetMaxRepayAmount(currentCash, currentDebt);
            mode = (borrowMax <= 0 && repayMax > 0) ? BankTransactionMode.Repay : BankTransactionMode.Borrow;

            int initialMax = BankLoanRules.GetMaxAmount(mode, currentCash, currentDebt, maxLoanLimit);
            selectedAmount = initialMax > 0 ? Mathf.Min(stepAmount, initialMax) : 0;

            RefreshAll();
            UpdateTimerLabel();

            dim.gameObject.SetActive(true);
            dim.alpha = 0f;
            dim.interactable = true;
            dim.blocksRaycasts = true;
            card.localScale = Vector3.one * 0.5f;

            Tween.Alpha(dim, 0f, 1f, 0.15f, useUnscaledTime: true);
            Tween.Scale(card, 0.5f, 1f, 0.35f, Ease.OutBack, useUnscaledTime: true);
        }

        public void Hide()
        {
            isShowing = false;

            if (dim != null)
            {
                Tween.StopAll(dim);
                dim.interactable = false;
                dim.blocksRaycasts = false;
                dim.gameObject.SetActive(false);
            }

            if (card != null)
                Tween.StopAll(card);
        }

        private void SetMode(BankTransactionMode newMode)
        {
            mode = newMode;
            int max = BankLoanRules.GetMaxAmount(mode, currentCash, currentDebt, maxLoanLimit);
            selectedAmount = max > 0 ? Mathf.Min(stepAmount, max) : 0;
            RefreshAll();
        }

        private void AdjustAmount(int delta) => SetAmount(selectedAmount + delta);

        private void SetMaxAmount()
        {
            int max = BankLoanRules.GetMaxAmount(mode, currentCash, currentDebt, maxLoanLimit);
            SetAmount(max);
        }

        private void SetAmount(int value)
        {
            selectedAmount = BankLoanRules.ClampAmount(mode, value, currentCash, currentDebt, maxLoanLimit);
            RefreshAll();
        }

        private void OnSliderChanged(float rawValue)
        {
            if (suppressSlider)
                return;

            int max = BankLoanRules.GetMaxAmount(mode, currentCash, currentDebt, maxLoanLimit);
            int rounded = Mathf.RoundToInt(rawValue);
            int snapped = (rounded >= max || max - rounded < stepAmount / 2)
                ? max
                : Mathf.RoundToInt(rounded / (float)stepAmount) * stepAmount;

            SetAmount(snapped);
        }

        private void RefreshAll()
        {
            int availableBorrow = BankLoanRules.GetMaxBorrowAmount(currentDebt, maxLoanLimit);
            if (cashValueLabel != null) cashValueLabel.text = FormatWon(currentCash);
            if (debtValueLabel != null)
            {
                debtValueLabel.text = FormatWon(currentDebt);
                debtValueLabel.color = currentDebt > 0 ? new Color32(0xD8, 0x42, 0x3A, 0xFF) : InkColor;
            }
            if (limitValueLabel != null) limitValueLabel.text = FormatWon(availableBorrow);

            bool isBorrow = mode == BankTransactionMode.Borrow;
            if (borrowTabBg != null) borrowTabBg.color = isBorrow ? GoldColor : TabInactiveBgColor;
            if (repayTabBg != null) repayTabBg.color = !isBorrow ? GreenColor : TabInactiveBgColor;
            if (borrowTabLabel != null) borrowTabLabel.color = isBorrow ? InkColor : MutedTextColor;
            if (repayTabLabel != null) repayTabLabel.color = !isBorrow ? Color.white : MutedTextColor;
            if (sliderFillImage != null) sliderFillImage.color = isBorrow ? GoldColor : GreenColor;

            BankLoanPreview preview = BankLoanRules.Evaluate(mode, selectedAmount, currentCash, currentDebt, maxLoanLimit);
            int max = preview.MaxAmount;

            if (amountSlider != null)
            {
                suppressSlider = true;
                amountSlider.minValue = 0f;
                amountSlider.maxValue = Mathf.Max(1, max);
                amountSlider.interactable = max > 0;
                amountSlider.value = max > 0 ? selectedAmount : 0f;
                suppressSlider = false;
            }

            if (selectedAmountLabel != null)
                selectedAmountLabel.text = FormatWon(selectedAmount);

            if (maxButtonLabel != null)
                maxButtonLabel.text = isBorrow ? "최대 한도" : "전액 상환";

            if (stepMinusButton != null) stepMinusButton.interactable = selectedAmount > 0;
            if (resetButton != null) resetButton.interactable = selectedAmount > 0;
            if (stepPlusButton != null) stepPlusButton.interactable = selectedAmount < max;
            if (quick10Button != null) quick10Button.interactable = selectedAmount < max;
            if (quick50Button != null) quick50Button.interactable = selectedAmount < max;
            if (maxButton != null) maxButton.interactable = selectedAmount < max;

            if (previewLabel != null)
            {
                if (preview.CanExecute)
                {
                    string cashHex = isBorrow ? BoardEventMessageFormatter.PositiveHex : BoardEventMessageFormatter.NegativeHex;
                    string debtHex = isBorrow ? BoardEventMessageFormatter.NegativeHex : BoardEventMessageFormatter.PositiveHex;
                    previewLabel.text =
                        $"현금 {FormatWon(currentCash)} → <color={cashHex}>{FormatWon(preview.CashAfter)}</color>   ·   " +
                        $"대출금 {FormatWon(currentDebt)} → <color={debtHex}>{FormatWon(preview.DebtAfter)}</color>";
                }
                else
                {
                    previewLabel.text = preview.Reason;
                }
            }

            if (confirmButton != null) confirmButton.interactable = preview.CanExecute;
            if (confirmButtonLabel != null)
            {
                if (selectedAmount > 0)
                    confirmButtonLabel.text = isBorrow ? $"{MoneyFormatter.Format(selectedAmount)} 대출" : $"{MoneyFormatter.Format(selectedAmount)} 상환";
                else
                    confirmButtonLabel.text = isBorrow ? "대출 받기" : "대출 갚기";
            }
        }

        private void HandleConfirm()
        {
            if (!isShowing)
                return;

            BankLoanPreview preview = BankLoanRules.Evaluate(mode, selectedAmount, currentCash, currentDebt, maxLoanLimit);
            if (!preview.CanExecute)
                return;

            int amount = selectedAmount;
            BankTransactionMode chosenMode = mode;
            Hide();
            Confirmed?.Invoke(chosenMode, amount);
        }

        private void HandleCancel()
        {
            if (!isShowing)
                return;

            Hide();
            Cancelled?.Invoke();
        }

        private void Update()
        {
            if (!isShowing || dim == null || !dim.gameObject.activeSelf)
                return;

            UpdateTimerLabel();
        }

        private void UpdateTimerLabel()
        {
            if (timerLabel == null)
                return;

            int remaining = Mathf.CeilToInt(Mathf.Max(0f, closesAt - Time.unscaledTime));
            timerLabel.text = $"자동 종료까지 {remaining}초";
        }

        private static string FormatWon(int amount) =>
            amount == 0 ? "0원" : $"{MoneyFormatter.Format(amount)} 원";
    }
}
