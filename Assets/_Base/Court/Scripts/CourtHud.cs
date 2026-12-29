using System;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Court
{
    /// <summary>변호사비를 정하는 창, 양측의 이름표, 돈의 변화, 영역전개 글자처럼 화면에 붙는 것들</summary>
    public sealed class CourtHud : MonoBehaviour
    {
        private static readonly Color Gain = new(0.45f, 1f, 0.5f), Loss = new(1f, 0.4f, 0.36f), Even = new(1f, 0.95f, 0.8f);

        [Header("변호사 고용")]
        [SerializeField] private CanvasGroup hire;
        [SerializeField] private RectTransform hireCard;
        [SerializeField] private TextMeshProUGUI feeLabel, moneyLabel;
        [SerializeField] private Slider slider;
        [Tooltip("-10, -1, +1, +10 순서")]
        [SerializeField] private Button[] steps;
        [SerializeField] private Button confirm;
        [SerializeField] private TextMeshProUGUI timer;

        [Header("양측 이름표 (왼쪽, 오른쪽)")]
        [SerializeField] private CanvasGroup top;
        [SerializeField] private Image[] plates;
        [SerializeField] private TextMeshProUGUI[] names, fees;
        [SerializeField] private RectTransform[] checks, thinking;

        [Header("연출")]
        [SerializeField] private RectTransform[] bars;
        [SerializeField] private TextMeshProUGUI[] deltas;
        [SerializeField] private TextMeshProUGUI domainTitle;
        [SerializeField] private CanvasGroup danger, flash;
        [SerializeField] private GameObject retry;

        private static readonly int[] StepAmounts = { -10, -1, 1, 10 };
        private float closesAt;
        private int money, lastSecond;
        private bool counting;

        public event Action<int> FeeChanged;
        public event Action<int> FeeConfirmed;
        public event Action SecondPassed;

        /// <summary>0~1. 화면 가장자리의 붉은 기운</summary>
        public float Danger { set => danger.alpha = value; }
        public int Fee => Mathf.RoundToInt(slider.value);

        private void Awake()
        {
            for (int i = 0; i < steps.Length; i++)
            {
                int amount = StepAmounts[i];
                steps[i].onClick.AddListener(() => slider.value = Mathf.Clamp(Fee + amount, 0, money));
            }
            slider.onValueChanged.AddListener(_ => ShowFee());
            confirm.onClick.AddListener(Confirm);
            hire.gameObject.SetActive(false);
            top.alpha = flash.alpha = danger.alpha = 0f;
            foreach (TextMeshProUGUI delta in deltas) delta.gameObject.SetActive(false);
            foreach (RectTransform check in checks) check.gameObject.SetActive(false);
            foreach (RectTransform icon in thinking) icon.gameObject.SetActive(false);
            domainTitle.gameObject.SetActive(false);
            timer.gameObject.SetActive(false);
            retry.SetActive(false);
            SetBars(0f);
        }

        public void ShowPlayers(CourtPlayer left, Color leftColor, CourtPlayer right, Color rightColor)
        {
            (names[0].text, names[1].text) = (left.Name, right.Name);
            // 흰 글씨가 묻히지 않게 밝은 몸 색은 어둡게 쓴다.
            plates[0].color = Darken(leftColor);
            plates[1].color = Darken(rightColor);
            fees[0].text = fees[1].text = "";
            Tween.Alpha(top, 0f, 1f, 0.25f);
        }

        public void HideTop() => Tween.Alpha(top, 0f, 0.2f);

        private static Color Darken(Color color)
        {
            Color.RGBToHSV(color, out float hue, out float saturation, out float value);
            return Color.HSVToRGB(hue, saturation, Mathf.Min(value, 0.72f));
        }

        // ---------- 고용 ----------

        /// <summary>제한 시간을 모두에게 보여 준다. 고르는 사람에게는 AskFee도 부른다.</summary>
        public void StartTimer(float seconds)
        {
            closesAt = Time.unscaledTime + seconds;
            lastSecond = Mathf.CeilToInt(seconds);
            counting = true;
            timer.gameObject.SetActive(true);
            foreach (RectTransform icon in thinking) icon.gameObject.SetActive(true);
        }

        public void StopTimer()
        {
            counting = false;
            timer.gameObject.SetActive(false);
            foreach (RectTransform icon in thinking) icon.gameObject.SetActive(false);
            hire.gameObject.SetActive(false);
        }

        public void AskFee(int myMoney)
        {
            money = Mathf.Max(0, myMoney);
            slider.wholeNumbers = true;
            slider.minValue = 0;
            // 가진 돈이 없어도 슬라이더의 폭이 0이 되지 않게 한다.
            slider.maxValue = Mathf.Max(1, money);
            slider.interactable = money > 0;
            slider.SetValueWithoutNotify(0);
            ShowFee();
            hire.gameObject.SetActive(true);
            hire.interactable = hire.blocksRaycasts = true;
            Tween.Alpha(hire, 0f, 1f, 0.15f);
            Tween.UIAnchoredPositionY(hireCard, -260f, hireCard.anchoredPosition.y, 0.35f, Ease.OutBack);
        }

        private void ShowFee()
        {
            feeLabel.text = MoneyFormatter.Format(Fee);
            moneyLabel.text = MoneyFormatter.Format(money - Fee);
            for (int i = 0; i < steps.Length; i++) steps[i].interactable = StepAmounts[i] < 0 ? Fee > 0 : Fee < money;
            FeeChanged?.Invoke(Fee);
        }

        private void Confirm()
        {
            // 두 번 눌러도, 누르자마자 시간이 끝나도 한 번만 보낸다.
            if (!hire.gameObject.activeSelf || !hire.interactable) return;
            hire.interactable = hire.blocksRaycasts = false;
            Tween.Alpha(hire, 0f, 0.2f).OnComplete(hire.gameObject, target => target.SetActive(false));
            FeeConfirmed?.Invoke(Mathf.Clamp(Fee, 0, money));
        }

        public void ShowSubmitted(int seat)
        {
            thinking[seat].gameObject.SetActive(false);
            checks[seat].gameObject.SetActive(true);
            Tween.Scale(checks[seat], 2f, 1f, 0.25f, Ease.OutBack);
        }

        public void ShowFees(float[] shown)
        {
            for (int seat = 0; seat < 2; seat++)
            {
                checks[seat].gameObject.SetActive(false);
                fees[seat].text = MoneyFormatter.Format(Mathf.RoundToInt(shown[seat]));
            }
        }

        public void PunchFee(int seat) => Tween.PunchScale(fees[seat].transform, Vector3.one * 0.6f, 0.4f, 9f);

        // ---------- 연출 ----------

        public void ShowDelta(int seat, int amount)
        {
            TextMeshProUGUI label = deltas[seat];
            label.gameObject.SetActive(true);
            label.color = amount > 0 ? Gain : amount < 0 ? Loss : Even;
            label.text = (amount > 0 ? "+" : "") + MoneyFormatter.Format(amount);
            Tween.StopAll(label.transform);
            Tween.Scale(label.transform, 2.2f, 1f, 0.3f, Ease.OutBack);
        }

        public void HideDeltas()
        {
            foreach (TextMeshProUGUI delta in deltas) delta.gameObject.SetActive(false);
        }

        public void SlamDomainTitle()
        {
            domainTitle.gameObject.SetActive(true);
            domainTitle.alpha = 1f;
            domainTitle.characterSpacing = 0f;
            Tween.Scale(domainTitle.transform, 5f, 1f, 0.16f, Ease.InQuad);
            Tween.ShakeLocalPosition(domainTitle.transform, new Vector3(38f, 38f), 0.5f, 26f, startDelay: 0.16f);
            Tween.Custom(this, 0f, 26f, 1.7f, (self, value) => self.domainTitle.characterSpacing = value, Ease.OutQuad, startDelay: 0.16f);
            Tween.Custom(this, 1f, 0f, 0.3f, (self, value) => self.domainTitle.alpha = value, startDelay: 1.6f)
                .OnComplete(this, self => self.domainTitle.gameObject.SetActive(false));
        }

        /// <summary>위아래의 검은 띠</summary>
        public void Letterbox(bool shown) => Tween.Custom(this, shown ? 0f : 1f, shown ? 1f : 0f, 0.3f, (self, value) => self.SetBars(value), Ease.OutCubic);

        private void SetBars(float amount)
        {
            foreach (RectTransform bar in bars) bar.localScale = new Vector3(1f, amount, 1f);
        }

        public void Flash(float power, Color? color = null)
        {
            flash.GetComponent<Image>().color = color ?? new Color(1f, 0.98f, 0.92f);
            Tween.StopAll(flash);
            Tween.Alpha(flash, power, 0f, 0.35f, Ease.OutQuad);
        }

        public void ShowRetry() => retry.SetActive(true);

        private void Update()
        {
            if (!counting) return;
            int left = Mathf.CeilToInt(Mathf.Max(0f, closesAt - Time.unscaledTime));
            timer.text = left.ToString();
            timer.color = left <= 5 ? Loss : Color.white;
            if (left < lastSecond && left <= 5)
            {
                Tween.PunchScale(timer.transform, Vector3.one * 0.35f, 0.3f, 8f);
                SecondPassed?.Invoke();
            }
            lastSecond = left;
            if (left <= 0) Confirm();
        }
    }
}
