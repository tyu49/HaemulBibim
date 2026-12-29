using System;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HorseRace
{
    /// <summary>보드 위에 뜨는 경마장 입장 화면. 고르는 사람에게는 창을, 나머지에게는 안내를 보여 주고 드나들 때 화면을 가린다.</summary>
    public sealed class HorseRaceEntryPanel : MonoBehaviour
    {
        [SerializeField] private CanvasGroup dim;
        [SerializeField] private RectTransform card;
        [SerializeField] private TextMeshProUGUI stakes;
        [SerializeField] private TextMeshProUGUI cardTimer;
        [SerializeField] private Button enterButton;
        [SerializeField] private Button passButton;
        [SerializeField] private RectTransform waiting;
        [SerializeField] private TextMeshProUGUI waitingLabel;
        [SerializeField] private CanvasGroup cover;
        [SerializeField] private float coverDuration = 0.35f;

        private string waitingText;
        private float closesAt;

        /// <summary>들어가면 true, 지나가면 false</summary>
        public event Action<bool> Chosen;

        public float CoverDuration => coverDuration;

        private void Awake()
        {
            enterButton.onClick.AddListener(() => Choose(true));
            passButton.onClick.AddListener(() => Choose(false));
            Hide();
            cover.alpha = 0f;
            cover.gameObject.SetActive(false);
        }

        public void Ask(int reward, int penalty, float seconds)
        {
            closesAt = Time.unscaledTime + seconds;
            stakes.text = $"맞히면 <color=#2E9E4F>+{MoneyFormatter.Format(reward)}</color>   못 맞히면 <color=#D8423A>-{MoneyFormatter.Format(penalty)}</color>";
            dim.gameObject.SetActive(true);
            dim.interactable = true;
            Tween.Alpha(dim, 0f, 1f, 0.15f);
            Tween.Scale(card, 0.5f, 1f, 0.35f, Ease.OutBack);
        }

        public void ShowWaiting(string playerName, float seconds)
        {
            closesAt = Time.unscaledTime + seconds;
            waitingText = $"{playerName} 님이 경마장에 들어갈지 고르는 중";
            waiting.gameObject.SetActive(true);
            Tween.Scale(waiting, 0.7f, 1f, 0.25f, Ease.OutBack);
        }

        public void Hide()
        {
            dim.gameObject.SetActive(false);
            waiting.gameObject.SetActive(false);
        }

        public void Cover()
        {
            Hide();
            cover.gameObject.SetActive(true);
            Tween.StopAll(cover);
            Tween.Alpha(cover, 0f, 1f, coverDuration);
        }

        public void Uncover(bool instantly)
        {
            Tween.StopAll(cover);
            if (instantly) cover.gameObject.SetActive(false);
            else Tween.Alpha(cover, 0f, coverDuration).OnComplete(cover.gameObject, target => target.SetActive(false));
        }

        private void Choose(bool enter)
        {
            // 두 번 눌러도 한 번만 보낸다.
            if (!dim.interactable) return;
            dim.interactable = false;
            Chosen?.Invoke(enter);
        }

        private void Update()
        {
            string seconds = $"{Mathf.CeilToInt(Mathf.Max(0f, closesAt - Time.unscaledTime))}초";
            if (dim.gameObject.activeSelf) cardTimer.text = seconds;
            if (waiting.gameObject.activeSelf) waitingLabel.text = $"{waitingText}  {seconds}";
        }
    }
}
