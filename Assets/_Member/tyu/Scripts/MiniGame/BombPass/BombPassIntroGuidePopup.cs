using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    public sealed class BombPassIntroGuidePopup : MonoBehaviour
    {
        [SerializeField] private GameObject rootPanel;
        [SerializeField] private Text countdownLabel;
        [SerializeField] private Image progressFill;
        [SerializeField] private float defaultDuration = 5f;

        private Coroutine activeRoutine;

        public bool IsShowing => rootPanel != null && rootPanel.activeSelf;

        private void Awake()
        {
            if (rootPanel != null)
                rootPanel.SetActive(false);
        }

        public void Show(float duration, Action onCompleted)
        {
            Hide();
            float safeDuration = duration > 0f ? duration : defaultDuration;
            activeRoutine = StartCoroutine(ShowRoutine(safeDuration, onCompleted));
        }

        public void Hide()
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }

            if (rootPanel != null)
                rootPanel.SetActive(false);
        }

        private IEnumerator ShowRoutine(float duration, Action onCompleted)
        {
            if (rootPanel != null)
                rootPanel.SetActive(true);

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float remaining = Mathf.Max(0f, duration - elapsed);
                int seconds = Mathf.Max(1, Mathf.CeilToInt(remaining));

                if (countdownLabel != null)
                    countdownLabel.text = $"{seconds}초 후 시작합니다";

                if (progressFill != null)
                    progressFill.fillAmount = Mathf.Clamp01(remaining / duration);

                yield return null;
            }

            if (rootPanel != null)
                rootPanel.SetActive(false);

            activeRoutine = null;
            onCompleted?.Invoke();
        }
    }
}
