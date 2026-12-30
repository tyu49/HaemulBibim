using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>화면 모서리 하나. 받은 값을 보여주기만 하고, 누구의 자리인지는 PlayerCorners가 정한다.</summary>
    public sealed class PlayerCorner : MonoBehaviour
    {
        private static readonly Color Dark = new Color(0.13f, 0.16f, 0.24f);
        private static readonly Color Gain = new Color(0.45f, 1f, 0.5f), Loss = new Color(1f, 0.42f, 0.38f);
        private const float ActiveSize = 1.12f, CountTime = 0.7f;

        [Tooltip("차례가 되면 커지는 부분. 기준점이 화면 모서리여야 한다.")]
        [SerializeField] private RectTransform body;
        [SerializeField] private Image rim;
        [SerializeField] private Image backdrop;
        [SerializeField] private RawImage portrait;
        [SerializeField] private Text nameText;
        [SerializeField] private GameObject meBadge;

        [Header("돈")]
        [SerializeField] private RectTransform moneyRoot;
        public RectTransform MoneyRoot => moneyRoot;
        [SerializeField] private Text moneyText;

        [Header("스탯 (내 자리에서만 켜진다)")]
        [SerializeField] private HoverArea statButton;
        [SerializeField] private RectTransform statPopup;
        [Tooltip("StatType과 같은 순서: 건강, 근력, 지능, 운")]
        [SerializeField] private Text[] statValues = new Text[4];

        private float size = 1f, sizeSpeed, popup, buttonSize = 1f;
        private bool active, moneyKnown;
        private int moneyFrom, moneyTo, moneyShown;
        private float moneyAge = 99f;

        public RawImage Portrait => portrait;
        // 말풍선이 이 모서리 옆에 같은 글꼴과 모양으로 뜬다.
        public RectTransform Frame => rim.rectTransform;
        public Font Font => nameText.font;
        public Sprite RoundSprite => moneyRoot.GetComponent<Image>().sprite;

        public void SetPlayer(string playerName, bool isMe)
        {
            nameText.text = playerName;
            meBadge.SetActive(isMe);
            statButton.gameObject.SetActive(isMe);
        }

        public void SetTurn(Color color, bool isActive, bool dimmed)
        {
            if (isActive && !active) sizeSpeed += 2.2f;
            active = isActive;
            rim.color = dimmed ? Color.Lerp(color, Dark, 0.3f) : color;
            backdrop.color = Color.Lerp(Color.Lerp(color, Color.white, 0.6f), Dark, dimmed ? 0.14f : 0f);
        }

        public void SetMoney(int amount)
        {
            if (moneyKnown && amount == moneyTo) return;
            // 미니게임을 하느라 보드가 가려진 동안에는 소리를 내지 않는다.
            if (moneyKnown && amount > moneyTo && moneyText.canvas && moneyText.canvas.isActiveAndEnabled) HaemulAudio.Coin();
            moneyFrom = moneyKnown ? moneyShown : amount;
            moneyTo = amount;
            moneyAge = moneyKnown ? 0f : 99f;
            moneyKnown = true;
            ShowMoney(moneyFrom);
        }

        public void SetStats(PlayerStats stats)
        {
            for (int i = 0; i < statValues.Length; i++) statValues[i].text = stats[(StatType)i].ToString();
        }

        private Text careerLabel, details;

        internal void SetCareer(BoardPlayerStatus.PublicPlayer player, bool isMe)
        {
            if (!careerLabel)
            {
                var badge = new GameObject("Career", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                var r = badge.rectTransform;
                r.SetParent(body, false);
                r.anchorMin = r.anchorMax = moneyRoot.anchorMin;
                r.sizeDelta = new Vector2(224, 48);
                var pos = moneyRoot.anchoredPosition;
                r.anchoredPosition = pos + Vector2.up * (Mathf.Sign(pos.y) * 60);
                badge.sprite = moneyRoot.GetComponent<Image>().sprite;
                badge.type = Image.Type.Sliced;
                badge.color = new Color32(47, 31, 48, 250);
                badge.raycastTarget = false;
                careerLabel = CareerText(r, new Vector2(208, 44), 25);
            }
            var job = KHGCareerCatalog.FindJob(player.Job);
            bool retired = player.Job == KHGCareerCatalog.Career.Retired;
            careerLabel.text = job?.Name ?? (retired ? "은퇴" : "무직");
            if (!isMe) return;
            if (!details)
            {
                statPopup.sizeDelta = new Vector2(290, 392);
                details = CareerText(statPopup, new Vector2(270, 90), 24);
                details.rectTransform.anchorMin = details.rectTransform.anchorMax = new Vector2(.5f, 0);
                details.rectTransform.anchoredPosition = new Vector2(0, 57);
            }
            string pay = retired ? "연금" : "월급";
            details.text = player.Job == KHGCareerCatalog.Career.None
                ? $"완주 {player.Laps}바퀴\n완주 시 직업 선택"
                : $"{pay} {player.Salary}만 원\n완주 {player.Laps}바퀴  ·  승진 {player.Promotions}회";
        }

        private Text CareerText(RectTransform parent, Vector2 size, int fontSize)
        {
            var label = new GameObject("CareerText", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(parent, false);
            label.rectTransform.sizeDelta = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.font = nameText.font;
            label.fontSize = fontSize;
            label.raycastTarget = false;
            label.color = new Color32(255, 214, 85, 255);
            return label;
        }

        private void ShowMoney(int amount)
        {
            moneyShown = amount;
            moneyText.text = MoneyFormatter.Format(amount);
        }

        private void OnEnable()
        {
            popup = 0f;
            statPopup.gameObject.SetActive(false);
        }

        private void Update()
        {
            float step = Mathf.Min(Time.deltaTime, 1f / 30f);

            // 차례가 된 사람은 모서리에서 통 하고 커진다.
            sizeSpeed += (((active ? ActiveSize : 1f) - size) * 260f - sizeSpeed * 15f) * step;
            size += sizeSpeed * step;
            body.localScale = Vector3.one * size;

            UpdateMoney();
            UpdatePopup(step);
        }

        private void UpdateMoney()
        {
            if (moneyAge > CountTime + 0.3f) return;

            // 숫자가 굴러가며 커졌다가 돌아온다. 벌면 초록, 잃으면 빨강.
            moneyAge += Time.deltaTime;
            float t = Mathf.Clamp01(moneyAge / CountTime);
            float eased = 1f - (1f - t) * (1f - t);
            int shown = t >= 1f ? moneyTo : Mathf.RoundToInt(Mathf.Lerp(moneyFrom, moneyTo, eased));
            if (shown != moneyShown) ShowMoney(shown);

            float glow = 1f - Mathf.Clamp01(moneyAge / (CountTime + 0.3f));
            moneyText.color = Color.Lerp(Color.white, moneyTo >= moneyFrom ? Gain : Loss, Mathf.Clamp01(glow * 3f));
            moneyRoot.localScale = Vector3.one * (1f + 0.3f * glow * glow * Mathf.Abs(Mathf.Cos(moneyAge * 11f)));
        }

        private void UpdatePopup(float step)
        {
            bool open = statButton.IsHovered;
            buttonSize = Mathf.Lerp(buttonSize, open ? 1.18f : 1f, 1f - Mathf.Exp(-18f * step));
            statButton.transform.localScale = Vector3.one * buttonSize;

            popup = Mathf.MoveTowards(popup, open ? 1f : 0f, step / (open ? 0.22f : 0.1f));
            if (statPopup.gameObject.activeSelf != popup > 0f) statPopup.gameObject.SetActive(popup > 0f);
            if (popup <= 0f) return;

            float t = popup - 1f;
            statPopup.localScale = Vector3.one * Mathf.Max(0.001f, 1f + 2.7f * t * t * t + 1.7f * t * t);
        }
    }
}
