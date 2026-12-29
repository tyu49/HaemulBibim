using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.SchoolDance
{
    /// <summary>화면 아래에 아이콘으로 보여 주는 조작 안내</summary>
    public enum DanceHint { None = -1, Play, Watch, Retry }

    /// <summary>화면 아래의 내 게이지, 남은 시간, 가운데 글자, 들킬 뻔할 때의 붉은 테두리</summary>
    public sealed class SchoolDanceHud : MonoBehaviour
    {
        [SerializeField] private CanvasGroup gauge;
        [SerializeField] private RectTransform gaugeFrame;
        [SerializeField] private RectTransform gaugeFill;
        [SerializeField] private Image gaugeFillImage;
        [Tooltip("평소에는 음표, 터지기 직전에는 폭탄")]
        [SerializeField] private Image gaugeIcon;
        [SerializeField] private Sprite noteIcon;
        [SerializeField] private Sprite bombIcon;
        [Tooltip("DanceHint 순서: 춤추기, 구경, 다시 하기")]
        [SerializeField] private GameObject[] hints;
        [SerializeField] private CanvasGroup clock;
        [SerializeField] private TextMeshProUGUI clockLabel;
        [SerializeField] private RectTransform banner;
        [SerializeField] private CanvasGroup bannerGroup;
        [SerializeField] private TextMeshProUGUI bannerTitle;
        [SerializeField] private TextMeshProUGUI bannerDetail;
        [SerializeField] private CanvasGroup danger;
        [SerializeField] private CanvasGroup flash;
        [Tooltip("총을 뽑을 때 위아래로 내려오는 검은 띠")]
        [SerializeField] private RectTransform[] letterbox;
        [Tooltip("왼쪽부터 빈 게이지, 오른쪽이 가득")]
        [SerializeField] private Gradient gaugeColor;

        private float shown, target, dangerTarget, boxTarget, box;

        public float Danger { set => dangerTarget = value; }
        public bool Letterbox { set => boxTarget = value ? 1f : 0f; }

        private void Awake()
        {
            gauge.alpha = clock.alpha = bannerGroup.alpha = danger.alpha = flash.alpha = 0f;
            SetHint(DanceHint.None);
        }

        public void ShowGauge(bool visible)
        {
            Tween.Alpha(gauge, visible ? 1f : 0f, 0.25f);
            if (visible) shown = target = 0.6f;
        }

        public void SetGauge(float value) => target = value;

        public void ShowClock(bool visible) => Tween.Alpha(clock, visible ? 1f : 0f, 0.25f);

        public void SetClock(int seconds)
        {
            clockLabel.text = seconds.ToString();
            clockLabel.color = seconds <= 5 ? new Color(1f, 0.36f, 0.3f) : Color.white;
            if (seconds <= 5) Tween.PunchScale(clockLabel.transform, Vector3.one * 0.35f, 0.3f, 6f);
        }

        public void SetHint(DanceHint hint)
        {
            for (int i = 0; i < hints.Length; i++) hints[i].SetActive(i == (int)hint);
        }

        public void ShowBanner(string title, string detail, float seconds)
        {
            Tween.StopAll(banner);
            Tween.StopAll(bannerGroup);
            bannerTitle.text = title;
            bannerDetail.text = detail;
            bannerGroup.alpha = 1f;
            Tween.Scale(banner, 2.4f, 1f, 0.18f, Ease.InQuad);
            if (seconds > 0f) Tween.Alpha(bannerGroup, 0f, 0.3f, startDelay: seconds);
        }

        public void Flash()
        {
            Tween.StopAll(flash);
            Tween.Alpha(flash, 0.75f, 0f, 0.22f, Ease.OutQuad);
        }

        private void Update()
        {
            // 0.1초마다 오는 값을 부드럽게 잇는다.
            shown = Mathf.Lerp(shown, target, 1f - Mathf.Exp(-14f * Time.deltaTime));
            gaugeFill.anchorMax = new Vector2(Mathf.Clamp01(shown), 1f);
            bool low = target < 0.25f && gauge.alpha > 0.5f;
            gaugeFillImage.color = Color.Lerp(gaugeColor.Evaluate(shown), Color.white, low ? 0.5f + 0.5f * Mathf.Sin(Time.time * 18f) : 0f);
            gaugeFrame.localRotation = Quaternion.Euler(0f, 0f, low ? Mathf.Sin(Time.time * 45f) * 0.8f : 0f);
            gaugeIcon.sprite = low ? bombIcon : noteIcon;

            danger.alpha = Mathf.MoveTowards(danger.alpha, dangerTarget, Time.deltaTime * 9f);
            box = Mathf.MoveTowards(box, boxTarget, Time.deltaTime * 6f);
            foreach (RectTransform bar in letterbox) bar.localScale = new Vector3(1f, box, 1f);
        }
    }
}
