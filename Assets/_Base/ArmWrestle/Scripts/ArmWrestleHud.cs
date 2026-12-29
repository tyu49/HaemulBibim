using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.ArmWrestle
{
    /// <summary>위쪽의 힘 막대와 이긴 판 표시, 아래쪽의 아치형 타이밍 게이지와 조작 아이콘</summary>
    public sealed class ArmWrestleHud : MonoBehaviour
    {
        [Header("힘 막대")]
        [SerializeField] private CanvasGroup top;
        [SerializeField] private RectTransform bar;
        [SerializeField] private RectTransform leftFill;
        [SerializeField] private Image leftImage, rightImage;
        [SerializeField] private RectTransform marker;
        [SerializeField] private TextMeshProUGUI leftName, rightName;
        [SerializeField] private Image[] leftWins, rightWins;

        [Header("타이밍 게이지")]
        [SerializeField] private CanvasGroup arc;
        [SerializeField] private RectTransform needle;

        [Header("안내와 효과")]
        [SerializeField] private CanvasGroup controls;
        [SerializeField] private RectTransform clickIcon;
        [SerializeField] private GameObject retry;
        [SerializeField] private TextMeshProUGUI number;
        [SerializeField] private CanvasGroup danger, flash;

        private static readonly Color EmptyWin = new(0.13f, 0.12f, 0.2f, 0.75f), FullWin = new(1f, 0.82f, 0.2f);
        private int shownNumber = -1;

        /// <summary>질 것 같을 때의 붉은 테두리(0~1)</summary>
        public float Danger { get; set; }

        private void Awake()
        {
            top.alpha = arc.alpha = controls.alpha = danger.alpha = flash.alpha = 0f;
            number.text = string.Empty;
            retry.SetActive(false);
            SetWins(0, 0);
        }

        public void ShowPlayers(ArmWrestlePlayer left, Color leftColor, ArmWrestlePlayer right, Color rightColor)
        {
            leftName.text = left.Name;
            rightName.text = right.Name;
            // 몸 색이 비슷하면 막대의 경계가 보이지 않는다.
            Vector3 difference = new(leftColor.r - rightColor.r, leftColor.g - rightColor.g, leftColor.b - rightColor.b);
            if (difference.magnitude < 0.35f) rightColor = Color.Lerp(rightColor, rightColor.grayscale > 0.5f ? Color.black : Color.white, 0.55f);
            leftImage.color = leftColor;
            rightImage.color = rightColor;
            Tween.Alpha(top, 1f, 0.3f);
        }

        public void ShowControls(bool visible) => Tween.Alpha(controls, visible ? 1f : 0f, 0.2f);
        public void HideTop() => Tween.Alpha(top, 0f, 0.3f);
        public void ShowRetry() => retry.SetActive(true);

        public void SetLean(float lean)
        {
            float edge = lean * 0.5f + 0.5f;
            leftFill.anchorMax = new Vector2(edge, 1f);
            marker.anchorMin = marker.anchorMax = new Vector2(edge, 0.5f);
            bar.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 50f) * Mathf.InverseLerp(0.6f, 1f, Mathf.Abs(lean)) * 0.7f);
        }

        public void SetWins(int left, int right)
        {
            Fill(leftWins, left);
            Fill(rightWins, right);
        }

        private static void Fill(Image[] marks, int count)
        {
            for (int i = 0; i < marks.Length; i++)
            {
                bool won = i < count;
                if (won && marks[i].color != FullWin) Tween.PunchScale(marks[i].transform, Vector3.one * 0.9f, 0.5f, 6f);
                marks[i].color = won ? FullWin : EmptyWin;
            }
        }

        /// <summary>시작 전의 셋, 둘, 하나와 마지막 10초. 0이면 지운다.</summary>
        public void ShowNumber(int value)
        {
            if (shownNumber == value) return;
            shownNumber = value;
            number.text = value > 0 ? value.ToString() : string.Empty;
            if (value > 0) Tween.Scale(number.transform, 2f, 1f, 0.2f, Ease.OutQuad);
        }

        public void PunchClick()
        {
            Tween.StopAll(clickIcon);
            Tween.Scale(clickIcon, 0.78f, 1f, 0.1f);
        }

        public void OpenArc()
        {
            Tween.StopAll(arc);
            Tween.StopAll(arc.transform);
            arc.alpha = 1f;
            needle.localScale = Vector3.one;
            Tween.Scale(arc.transform, 0.6f, 1f, 0.12f, Ease.OutBack);
        }

        public void SetNeedle(float value) => needle.localRotation = Quaternion.Euler(0f, 0f, ArcBand.AngleOf(value));

        /// <summary>멈춘 바늘을 잠깐 보여 주고 사라진다.</summary>
        public void StrikeArc(TimingGrade grade)
        {
            float power = grade switch { TimingGrade.Perfect => 0.35f, TimingGrade.Good => 0.18f, _ => 0.05f };
            Tween.StopAll(arc.transform);
            arc.transform.localScale = Vector3.one;
            Tween.PunchScale(arc.transform, Vector3.one * power, 0.25f, 7f);
            Tween.Scale(needle, 1f + power, 0.08f);
            Tween.Alpha(arc, 0f, 0.15f, startDelay: 0.16f);
        }

        public void CloseArc()
        {
            Tween.StopAll(arc);
            Tween.Alpha(arc, 0f, 0.08f);
        }

        public void Flash(float power)
        {
            Tween.StopAll(flash);
            Tween.Alpha(flash, power, 0f, 0.25f, Ease.OutQuad);
        }

        /// <summary>가장자리에서 눌러 힘이 깎였을 때 테두리가 붉게 번쩍인다.</summary>
        public void Penalty() => danger.alpha = 1f;

        private void Update() => danger.alpha = Mathf.MoveTowards(danger.alpha, Danger * (0.75f + 0.25f * Mathf.Sin(Time.time * 11f)), Time.deltaTime * 4f);
    }
}
