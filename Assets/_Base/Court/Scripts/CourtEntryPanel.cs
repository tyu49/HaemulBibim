using System;
using HaemulBibim.Board;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Court
{
    /// <summary>보드 위에 뜨는 법원 입장 화면. 도착한 사람은 고소할 상대의 얼굴을 고르고, 나머지에게는 안내가 뜬다. 드나들 때 화면을 가린다.</summary>
    public sealed class CourtEntryPanel : MonoBehaviour
    {
        [SerializeField] private CanvasGroup dim;
        [SerializeField] private RectTransform card;
        [SerializeField] private TextMeshProUGUI cardTimer, rule;
        [SerializeField] private PlayerFace[] faces;
        [SerializeField] private Button passButton;
        [SerializeField] private RectTransform waiting;
        [SerializeField] private TextMeshProUGUI waitingLabel;
        [SerializeField] private CanvasGroup cover;
        [SerializeField] private float coverDuration = 0.35f;

        private string waitingName;
        private float closesAt;

        /// <summary>고소할 상대</summary>
        public event Action<ulong> Sued;
        public event Action Passed;

        public float CoverDuration => coverDuration;

        private void Awake()
        {
            foreach (PlayerFace face in faces) face.button.onClick.AddListener(() => Choose(() => Sued?.Invoke(face.ClientId)));
            passButton.onClick.AddListener(() => Choose(() => Passed?.Invoke()));
            Hide();
            cover.alpha = 0f;
            cover.gameObject.SetActive(false);
        }

        public void Ask(BoardItems items, ulong[] targets, string ruleText, float seconds)
        {
            closesAt = Time.unscaledTime + seconds;
            rule.text = ruleText;
            for (int i = 0; i < faces.Length; i++)
            {
                if (i < targets.Length) faces[i].Show(items, targets[i]);
                else faces[i].gameObject.SetActive(false);
            }
            dim.gameObject.SetActive(true);
            dim.interactable = true;
            Tween.Alpha(dim, 0f, 1f, 0.15f);
            Tween.Scale(card, 0.5f, 1f, 0.35f, Ease.OutBack);
        }

        public void ShowWaiting(string playerName, float seconds)
        {
            closesAt = Time.unscaledTime + seconds;
            waitingName = playerName;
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

        private void Choose(Action send)
        {
            // 두 번 눌러도 한 번만 보낸다.
            if (!dim.interactable) return;
            dim.interactable = false;
            send();
        }

        private void Update()
        {
            string seconds = Mathf.CeilToInt(Mathf.Max(0f, closesAt - Time.unscaledTime)).ToString();
            if (dim.gameObject.activeSelf) cardTimer.text = seconds;
            if (waiting.gameObject.activeSelf) waitingLabel.text = $"{waitingName}  고소?  {seconds}";
        }
    }
}
