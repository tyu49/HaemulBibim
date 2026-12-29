using System;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.OfficeEscape
{
    /// <summary>화면 위의 퇴근 게이지와 아래의 남은 시간, 쫓길 때 붉어지는 가장자리</summary>
    public sealed class OfficeEscapeHud : MonoBehaviour
    {
        [Serializable]
        public struct Card
        {
            public RectTransform root;
            public Image face;
            public TextMeshProUGUI name;
            public GameObject frame, left, down;
            public Image[] cells;
        }

        [SerializeField] private Card[] cards;
        [SerializeField] private CanvasGroup board, clock, flash, danger;
        [SerializeField] private RectTransform clockFill;
        [SerializeField] private Image clockImage;
        [SerializeField] private TextMeshProUGUI seconds;
        [SerializeField] private GameObject retry;
        [SerializeField] private Color cellOff = new(1f, 1f, 1f, 0.12f), downColor = new(0.72f, 0.72f, 0.78f);
        [SerializeField] private Color calm = Color.white, hurry = new(1f, 0.3f, 0.25f);

        private Color[] colors;
        private int shownSeconds;
        private bool isChased;

        private void Awake()
        {
            board.alpha = clock.alpha = flash.alpha = danger.alpha = 0f;
            retry.SetActive(false);
        }

        /// <summary>인원만큼 카드를 가운데에 늘어놓는다.</summary>
        public void Setup(OfficeSeat[] seats, Color[] bodies)
        {
            colors = bodies;
            const float Gap = 24f;
            float width = cards[0].root.sizeDelta.x + Gap;
            for (int i = 0; i < cards.Length; i++)
            {
                Card card = cards[i];
                card.root.gameObject.SetActive(i < seats.Length);
                if (i >= seats.Length) continue;
                card.root.anchoredPosition = new Vector2((i - (seats.Length - 1) * 0.5f) * width, card.root.anchoredPosition.y);
                card.face.color = bodies[i];
                card.name.text = seats[i].Name;
                card.frame.SetActive(seats[i].IsLocal);
                card.left.SetActive(false);
                card.down.SetActive(false);
                foreach (Image cell in card.cells) cell.color = cellOff;
            }
        }

        public void ShowBoard()
        {
            board.alpha = 1f;
            Tween.UIAnchoredPositionY((RectTransform)board.transform, 160f, 0f, 0.4f, Ease.OutBack);
        }

        public void HideBoard() => board.alpha = 0f;

        public void SetGauge(int seat, int gauge)
        {
            for (int i = 0; i < cards[seat].cells.Length; i++) cards[seat].cells[i].color = i < gauge ? colors[seat] : cellOff;
            Punch(cards[seat].cells[Mathf.Max(0, gauge - 1)].transform, 0.7f);
            Punch(cards[seat].root, 0.12f);
        }

        public void ShowLeft(int seat)
        {
            cards[seat].left.SetActive(true);
            Punch(cards[seat].left.transform, 0.8f);
        }

        public void ShowDown(int seat)
        {
            cards[seat].down.SetActive(true);
            Punch(cards[seat].down.transform, 0.8f);
            cards[seat].face.color = downColor;
            foreach (Image cell in cards[seat].cells)
                if (cell.color != cellOff) cell.color = downColor;
        }

        public void SetChased(bool chased)
        {
            if (chased == isChased) return;
            isChased = chased;
            Tween.StopAll(danger);
            if (chased) Tween.Alpha(danger, 1f, 0.12f);
            else Tween.Alpha(danger, 0f, 0.4f);
        }

        public void Flash(float power) => Tween.Alpha(flash, power, 0f, 0.35f);

        /// <summary>남은 시간을 보여 준다. 마지막 10초에 초가 바뀌면 true</summary>
        public bool SetClock(float left, float whole)
        {
            int now = Mathf.CeilToInt(left);
            bool ticked = now != shownSeconds && now is > 0 and <= 10;
            shownSeconds = now;
            clock.alpha = 1f;
            clockFill.anchorMax = new Vector2(left / whole, 1f);
            seconds.text = now.ToString();
            seconds.color = clockImage.color = now <= 10 ? hurry : calm;
            if (ticked) Punch(seconds.transform, 0.6f);
            return ticked;
        }

        public void HideClock() => clock.alpha = 0f;

        public void ShowRetry() => retry.SetActive(true);

        private static void Punch(Transform target, float power)
        {
            Tween.CompleteAll(target);
            Tween.PunchScale(target, Vector3.one * power, 0.35f, 5f);
        }
    }
}
