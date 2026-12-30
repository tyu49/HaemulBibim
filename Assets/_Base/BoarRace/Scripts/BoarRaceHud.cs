using System.Collections.Generic;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.BoarRace
{
    /// <summary>달리는 동안의 화면. 글자 대신 숫자와 그림으로 알려 준다.</summary>
    public sealed class BoarRaceHud : MonoBehaviour
    {
        [SerializeField] private CanvasGroup run;
        [Header("코스")]
        [SerializeField] private RectTransform course;
        [SerializeField] private Image runnerMark;
        [Header("등수와 채찍")]
        [SerializeField] private TextMeshProUGUI rank;
        [SerializeField] private Color[] rankColors;
        [SerializeField] private Image whipFill;
        [SerializeField] private RectTransform whipIcon;
        [Header("알림")]
        [SerializeField] private TextMeshProUGUI count;
        [SerializeField] private CanvasGroup keys;
        [SerializeField] private CanvasGroup hurt;
        [SerializeField] private CanvasGroup flash;
        [SerializeField] private RectTransform title;
        [SerializeField] private CanvasGroup titleGroup;
        [SerializeField] private CanvasGroup again;
        [SerializeField] private RectTransform[] letterbox;

        private readonly List<RectTransform> marks = new();
        private int shownRank;
        private float box = 1f, ready = 1f;

        public bool Letterbox { get; set; } = true;

        private void Awake()
        {
            run.alpha = keys.alpha = hurt.alpha = flash.alpha = titleGroup.alpha = again.alpha = 0f;
            count.gameObject.SetActive(false);
        }

        public void Setup(IReadOnlyList<BoarMount> mounts, int local)
        {
            for (int i = 0; i < mounts.Count; i++)
            {
                Image mark = Instantiate(runnerMark, course);
                mark.color = mounts[i].BodyColor;
                mark.gameObject.SetActive(true);
                mark.transform.localScale = Vector3.one * (i == local ? 1.15f : 0.8f);
                marks.Add(mark.rectTransform);
            }
            if (local >= 0) marks[local].SetAsLastSibling();
        }

        public void ShowRun(bool visible) => Tween.Alpha(run, visible ? 1f : 0f, 0.3f);

        public void ShowKeys(float seconds)
        {
            keys.alpha = 1f;
            Tween.PunchScale(keys.transform, Vector3.one * 0.2f, 0.4f, 6f);
            Tween.Alpha(keys, 0f, 0.5f, startDelay: seconds);
        }

        public void SetMark(int seat, float s) =>
            marks[seat].anchorMin = marks[seat].anchorMax = new Vector2(Mathf.Clamp01(s / BoarCourse.Length), 0.5f);

        public void SetRank(int place)
        {
            if (shownRank == place) return;
            bool better = place < shownRank;
            shownRank = place;
            rank.text = place.ToString();
            rank.color = rankColors[Mathf.Clamp(place - 1, 0, rankColors.Length - 1)];
            Tween.StopAll(rank.transform);
            Tween.Scale(rank.transform, better ? 1.7f : 0.7f, 1f, 0.3f, Ease.OutBack);
        }

        /// <summary>1이면 휘두를 수 있다.</summary>
        public void SetWhip(float amount, bool hasTarget)
        {
            whipFill.fillAmount = amount;
            if (amount >= 1f && ready < 1f) Tween.PunchScale(whipIcon, Vector3.one * 0.35f, 0.3f, 7f);
            ready = amount;
            whipIcon.localRotation = Quaternion.Euler(0f, 0f, hasTarget && amount >= 1f ? Mathf.Sin(Time.time * 32f) * 13f : 0f);
        }

        /// <summary>3, 2, 1. 0이면 치운다.</summary>
        public void ShowCount(int number)
        {
            count.gameObject.SetActive(number > 0);
            if (number <= 0) return;
            count.text = number.ToString();
            Tween.StopAll(count.transform);
            Tween.Scale(count.transform, 2.4f, 1f, 0.22f, Ease.OutBack);
        }

        public void ShowTitle()
        {
            titleGroup.alpha = 1f;
            Tween.Scale(title, 3.2f, 1f, 0.16f, Ease.InQuad).OnComplete(title, target => Tween.PunchScale(target, new Vector3(0.18f, -0.18f, 0f), 0.35f, 9f));
            Tween.Alpha(titleGroup, 0f, 0.3f, startDelay: 1.25f);
        }

        public void Hurt()
        {
            Tween.StopAll(hurt);
            Tween.Alpha(hurt, 1f, 0f, 0.7f, Ease.OutQuad);
        }

        public void Flash(float strength)
        {
            Tween.StopAll(flash);
            Tween.Alpha(flash, strength, 0f, 0.25f, Ease.OutQuad);
        }

        public void ShowAgain() => Tween.Alpha(again, 1f, 0.3f);

        private void Update()
        {
            box = Mathf.MoveTowards(box, Letterbox ? 1f : 0f, Time.deltaTime * 4f);
            foreach (RectTransform bar in letterbox) bar.localScale = new Vector3(1f, box, 1f);
        }
    }
}
