using System;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.HealthWalk
{
    /// <summary>보드 위에 뜨는 건강걷기 입장 화면. 고르는 사람에게는 창을, 나머지에게는 안내를 보여 주고 드나들 때 화면을 가린다.</summary>
    public sealed class HealthWalkEntryPanel : MonoBehaviour
    {
        [SerializeField] private CanvasGroup dim;
        [SerializeField] private RectTransform card;
        [SerializeField] private TextMeshProUGUI cardTimer;
        [SerializeField] private Button enterButton;
        [SerializeField] private Button passButton;
        [SerializeField] private RectTransform waiting;
        [SerializeField] private TextMeshProUGUI waitingLabel;
        [SerializeField] private CanvasGroup cover;
        [SerializeField] private float coverDuration = 0.35f;

        [Tooltip("다른 사람이 고르는 동안 이름 뒤에 붙는 말")]
        [SerializeField] private string waitingPrompt = "건강걷기?";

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

        public void Ask(float seconds)
        {
            closesAt = Time.unscaledTime + seconds;
            dim.gameObject.SetActive(true);
            dim.interactable = true;
            Tween.Alpha(dim, 0f, 1f, 0.15f);
            Tween.Scale(card, 0.5f, 1f, 0.35f, Ease.OutBack);
        }

        public void ShowWaiting(string playerName, float seconds)
        {
            closesAt = Time.unscaledTime + seconds;
            waitingText = $"{playerName}  {waitingPrompt}";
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
            string seconds = Mathf.CeilToInt(Mathf.Max(0f, closesAt - Time.unscaledTime)).ToString();
            if (dim.gameObject.activeSelf) cardTimer.text = seconds;
            if (waiting.gameObject.activeSelf) waitingLabel.text = $"{waitingText}  {seconds}";
        }
    }
}
