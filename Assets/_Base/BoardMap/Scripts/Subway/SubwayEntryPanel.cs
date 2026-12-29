using System;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>지하철 이용 화면. 고르는 사람에게는 창을, 나머지에게는 안내를 보여 준다.</summary>
    public sealed class SubwayEntryPanel : MonoBehaviour
    {
        [SerializeField] private CanvasGroup dim;
        [SerializeField] private RectTransform card;
        [SerializeField] private TextMeshProUGUI cardTimer;
        [SerializeField] private Button rideButton;
        [SerializeField] private Button passButton;
        [SerializeField] private RectTransform notice;
        [SerializeField] private TextMeshProUGUI noticeLabel;

        private string waitingText;
        private float closesAt;

        /// <summary>이용하면 true, 지나가면 false</summary>
        public event Action<bool> Chosen;

        private void Awake()
        {
            rideButton.onClick.AddListener(() => Choose(true));
            passButton.onClick.AddListener(() => Choose(false));
            Hide();
        }

        public void Ask(float seconds)
        {
            Hide();
            closesAt = Time.unscaledTime + seconds;
            dim.gameObject.SetActive(true);
            dim.interactable = true;
            Tween.Alpha(dim, 0f, 1f, 0.15f);
            Tween.Scale(card, 0.5f, 1f, 0.35f, Ease.OutBack);
        }

        public void ShowWaiting(string playerName, float seconds)
        {
            closesAt = Time.unscaledTime + seconds;
            waitingText = $"{playerName} 님이 지하철을 탈지 고르는 중";
            notice.gameObject.SetActive(true);
            Tween.Scale(notice, 0.7f, 1f, 0.25f, Ease.OutBack);
        }

        public void Hide()
        {
            dim.gameObject.SetActive(false);
            notice.gameObject.SetActive(false);
        }

        private void Choose(bool ride)
        {
            // 두 번 눌러도 한 번만 보낸다.
            if (!dim.interactable) return;
            dim.interactable = false;
            Chosen?.Invoke(ride);
        }

        private void Update()
        {
            string seconds = $"{Mathf.CeilToInt(Mathf.Max(0f, closesAt - Time.unscaledTime))}초";
            if (dim.gameObject.activeSelf) cardTimer.text = seconds;
            if (notice.gameObject.activeSelf) noticeLabel.text = $"{waitingText}  {seconds}";
        }
    }
}
