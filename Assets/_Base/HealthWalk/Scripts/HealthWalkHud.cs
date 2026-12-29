using System.Collections.Generic;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.HealthWalk
{
    /// <summary>달리는 동안의 화면. 글자 대신 그림으로 알려 준다.</summary>
    public sealed class HealthWalkHud : MonoBehaviour
    {
        [SerializeField] private CanvasGroup run;
        [Header("코스")]
        [SerializeField] private RectTransform course;
        [SerializeField] private RectTransform hordeMark;
        [SerializeField] private Image runnerMark;
        [Header("알림")]
        [Tooltip("누를 키를 가리키는 큰 화살표. 오른쪽을 향한 그림을 돌려 쓴다.")]
        [SerializeField] private RectTransform arrow;
        [SerializeField] private CanvasGroup arrowGroup;
        [Tooltip("왼쪽, 가운데, 오른쪽 줄로 달려드는 선생님")]
        [SerializeField] private CanvasGroup[] warnings;
        [SerializeField] private CanvasGroup keys;
        [SerializeField] private CanvasGroup danger;
        [SerializeField] private CanvasGroup flash;
        [SerializeField] private RectTransform title;
        [SerializeField] private CanvasGroup titleGroup;
        [SerializeField] private CanvasGroup again;
        [SerializeField] private RectTransform[] letterbox;

        private readonly List<RectTransform> marks = new();
        private Vector2 way;
        private int warnedLane = 2;
        private float box = 1f, dangerTarget;

        public bool Letterbox { get; set; } = true;
        /// <summary>0~1. 무리가 가까울수록 크다.</summary>
        public float Danger { set => dangerTarget = value; }

        private void Awake()
        {
            run.alpha = arrowGroup.alpha = danger.alpha = flash.alpha = titleGroup.alpha = again.alpha = keys.alpha = 0f;
            foreach (CanvasGroup warning in warnings) warning.alpha = 0f;
        }

        public void Setup(IReadOnlyList<HealthWalkAvatar> avatars, int local)
        {
            for (int i = 0; i < avatars.Count; i++)
            {
                Image mark = Instantiate(runnerMark, course);
                Color body = avatars[i].BodyColor;
                mark.color = new Color(body.r, body.g, body.b, 1f);
                mark.gameObject.SetActive(true);
                mark.transform.localScale = Vector3.one * (i == local ? 1f : 0.72f);
                marks.Add(mark.rectTransform);
            }
            hordeMark.SetAsFirstSibling();
            if (local >= 0) marks[local].SetAsLastSibling();
        }

        public void ShowRun(bool visible) => Tween.Alpha(run, visible ? 1f : 0f, 0.3f);

        public void ShowKeys()
        {
            keys.alpha = 1f;
            Tween.PunchScale(keys.transform, Vector3.one * 0.25f, 0.4f, 6f);
            Tween.Alpha(keys, 0f, 0.5f, startDelay: 4.5f);
        }

        public void SetMark(int seat, float s) => Put(marks[seat], s);
        public void SetHorde(float s) => Put(hordeMark, s);

        private static void Put(RectTransform mark, float s)
        {
            float t = Mathf.Clamp01(s / HealthWalkCourse.Length);
            mark.anchorMin = mark.anchorMax = new Vector2(t, 0.5f);
        }

        /// <summary>눌러야 하는 방향. 없으면 (0, 0)</summary>
        public void SetArrow(Vector2 direction)
        {
            if (way == direction) return;
            way = direction;
            if (direction == Vector2.zero) return;
            arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }

        /// <summary>-1, 0, 1 줄에 경고를 띄운다. 다른 값이면 끈다.</summary>
        public void Warn(int lane) => warnedLane = lane;

        public void ShowTitle()
        {
            titleGroup.alpha = 1f;
            Tween.Scale(title, 3.2f, 1f, 0.16f, Ease.InQuad).OnComplete(title, target => Tween.PunchScale(target, new Vector3(0.18f, -0.18f, 0f), 0.35f, 9f));
            Tween.Alpha(titleGroup, 0f, 0.3f, startDelay: 1.35f);
        }

        public void Flash(float strength)
        {
            Tween.StopAll(flash);
            Tween.Alpha(flash, strength, 0f, 0.25f, Ease.OutQuad);
        }

        public void ShowAgain() => Tween.Alpha(again, 1f, 0.3f);

        private void Update()
        {
            float blink = 0.5f + 0.5f * Mathf.Sin(Time.time * 16f);
            arrowGroup.alpha = Mathf.MoveTowards(arrowGroup.alpha, way == Vector2.zero ? 0f : 1f, Time.deltaTime * 10f);
            arrow.localScale = Vector3.one * (1f + 0.14f * blink);
            arrow.anchoredPosition = way * (18f * blink);
            for (int i = 0; i < warnings.Length; i++)
            {
                bool on = i - 1 == warnedLane;
                warnings[i].alpha = Mathf.MoveTowards(warnings[i].alpha, on ? 0.65f + 0.35f * blink : 0f, Time.deltaTime * 12f);
                warnings[i].transform.localScale = Vector3.one * (on ? 1f + 0.12f * blink : 0.8f);
            }
            hordeMark.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 22f) * 9f);
            danger.alpha = Mathf.MoveTowards(danger.alpha, dangerTarget * (0.75f + 0.25f * blink), Time.deltaTime * 4f);
            box = Mathf.MoveTowards(box, Letterbox ? 1f : 0f, Time.deltaTime * 4f);
            foreach (RectTransform bar in letterbox) bar.localScale = new Vector3(1f, box, 1f);
        }
    }
}
