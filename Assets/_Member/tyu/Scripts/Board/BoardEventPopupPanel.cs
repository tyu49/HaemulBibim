using System;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace HaemulBibim.Tyu.Board
{
    public sealed class BoardEventPopupPanel : MonoBehaviour
    {
        [SerializeField] private CanvasGroup dim;
        [SerializeField] private RectTransform card;
        [SerializeField] private UnityEngine.UI.Image artwork;
        [SerializeField] private TextMeshProUGUI messageLabel;
        [SerializeField] private TextMeshProUGUI timerLabel;
        [SerializeField] private UnityEngine.UI.Button closeButton;

        private float closesAt;
        private bool isShowing;

        public event Action Closed;

        private void Awake()
        {
            if (closeButton != null)
                closeButton.onClick.AddListener(HandleCloseClicked);

            Hide();
        }

        private void OnDestroy()
        {
            if (closeButton != null)
                closeButton.onClick.RemoveListener(HandleCloseClicked);
        }

        public void Show(Sprite cardSprite, string message, float durationSeconds, int moneyDelta = 0)
        {
            if (dim == null || card == null)
                return;

            Tween.StopAll(dim);
            Tween.StopAll(card);

            closesAt = Time.unscaledTime + Mathf.Max(0.1f, durationSeconds);
            isShowing = true;

            if (artwork != null)
            {
                artwork.sprite = cardSprite;
                artwork.enabled = cardSprite != null;
            }

            if (messageLabel != null)
            {
                string formatted = BoardEventMessageFormatter.Format(message, moneyDelta);
                messageLabel.text = formatted;
                messageLabel.gameObject.SetActive(!string.IsNullOrEmpty(formatted));
            }

            UpdateTimerLabel();

            dim.gameObject.SetActive(true);
            dim.alpha = 0f;
            dim.interactable = true;
            dim.blocksRaycasts = true;

            if (closeButton != null)
                closeButton.interactable = true;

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

            if (artwork != null)
                artwork.sprite = null;
        }

        private void HandleCloseClicked()
        {
            if (!isShowing)
                return;

            Hide();
            Closed?.Invoke();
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
            timerLabel.text = $"다음 턴까지 {remaining}초";
        }
    }
}
