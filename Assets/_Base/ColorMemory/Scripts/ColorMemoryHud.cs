using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.ColorMemory
{
    /// <summary>화면 위의 라운드 표시와 남은 시간, 외우라고 알리는 눈 그림</summary>
    public sealed class ColorMemoryHud : MonoBehaviour
    {
        [SerializeField] private Image[] rounds;
        [SerializeField] private CanvasGroup eye, clock, flash;
        [SerializeField] private RectTransform clockFill;
        [SerializeField] private Image clockImage;
        [SerializeField] private TextMeshProUGUI seconds, count;
        [SerializeField] private GameObject retry;
        [SerializeField] private Color roundOn = new(1f, 0.82f, 0.2f), roundOff = new(1f, 1f, 1f, 0.25f);
        [SerializeField] private Color calm = Color.white, hurry = new(1f, 0.3f, 0.25f);

        private int shownSeconds;

        private void Awake()
        {
            eye.alpha = clock.alpha = flash.alpha = 0f;
            retry.SetActive(false);
            count.text = "";
            HideRounds();
        }

        /// <summary>0이면 숫자를 지우고 화면을 번쩍인다.</summary>
        public void ShowCount(int number)
        {
            count.text = number > 0 ? number.ToString() : "";
            if (number > 0) Tween.Scale(count.transform, 2.2f, 1f, 0.22f, Ease.OutBack);
            else ShowGo();
        }

        public void ShowRound(int current)
        {
            for (int i = 0; i < rounds.Length; i++)
            {
                rounds[i].gameObject.SetActive(true);
                rounds[i].color = i <= current ? roundOn : roundOff;
            }
            Tween.PunchScale(rounds[current].transform, Vector3.one * 0.8f, 0.45f, 6f);
            Pop(eye);
        }

        /// <summary>이제 밟으라고 화면을 번쩍인다.</summary>
        public void ShowGo() => Tween.Alpha(flash, 0.45f, 0f, 0.35f);

        /// <summary>남은 시간을 보여 준다. 마지막 3초에 초가 바뀌면 true</summary>
        public bool SetClock(float left, float whole)
        {
            int now = Mathf.CeilToInt(left);
            bool ticked = now != shownSeconds && now is > 0 and <= 3;
            shownSeconds = now;
            clock.alpha = 1f;
            clockFill.anchorMax = new Vector2(left / whole, 1f);
            seconds.text = now.ToString();
            seconds.color = clockImage.color = now <= 3 ? hurry : calm;
            if (ticked) Tween.PunchScale(seconds.transform, Vector3.one * 0.6f, 0.3f, 5f);
            return ticked;
        }

        public void HideClock() => clock.alpha = 0f;

        public void HideRounds()
        {
            foreach (Image round in rounds) round.gameObject.SetActive(false);
        }

        public void ShowRetry() => retry.SetActive(true);

        private static void Pop(CanvasGroup banner)
        {
            Tween.StopAll(banner);
            Tween.StopAll(banner.transform);
            banner.alpha = 1f;
            Tween.Scale(banner.transform, 0.2f, 1f, 0.3f, Ease.OutBack);
            Tween.Alpha(banner, 1f, 0f, 0.25f, startDelay: 0.8f);
        }
    }
}
