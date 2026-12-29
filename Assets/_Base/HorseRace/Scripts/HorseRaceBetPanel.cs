using System;
using System.Collections;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HorseRace
{
    /// <summary>답을 적는 칸. 후보에 없는 답은 이유를 알려 주고 다시 적게 한다.</summary>
    public sealed class HorseRaceBetPanel : MonoBehaviour
    {
        [SerializeField] private TMP_InputField answerField;
        [SerializeField] private Button submitButton;
        [SerializeField] private TextMeshProUGUI messageLabel;
        [SerializeField] private GameObject answerRow;

        [Header("안내 문구")]
        [SerializeField] private string guide = "";
        [SerializeField] private string emptyError = "빈칸이에요. 후보 이름을 적어 주세요.";
        [SerializeField] private string unknownError = "'{0}'? 후보에 없는 이름이에요. 다시 적어 주세요.";
        [SerializeField] private string submitted = "{0}에 걸었어요! 다른 사람을 기다리는 중...";
        [SerializeField] private Color guideColor = new(1f, 0.95f, 0.84f);
        [SerializeField] private Color errorColor = new(1f, 0.45f, 0.38f);

        private bool isSubmitting;

        /// <summary>후보에 있는 답을 냈을 때만 알린다.</summary>
        public event Action<HorseRaceBet> Submitted;

        private void Awake()
        {
            answerField.onSubmit.AddListener(_ => Submit());
            submitButton.onClick.AddListener(Submit);
        }

        public void Open()
        {
            gameObject.SetActive(true);
            answerRow.SetActive(true);
            answerField.text = string.Empty;
            ShowMessage(guide, guideColor);
            answerField.ActivateInputField();
        }

        public void Close() => gameObject.SetActive(false);

        private void Submit()
        {
            if (!isSubmitting && isActiveAndEnabled) StartCoroutine(SubmitNextFrame());
        }

        // 한글은 Enter를 누르는 순간에 마지막 글자가 완성되므로 한 프레임 뒤에 읽는다.
        private IEnumerator SubmitNextFrame()
        {
            isSubmitting = true;
            yield return null;
            isSubmitting = false;

            string answer = answerField.text.Trim();
            if (HorseRaceBets.TryParse(answer, out HorseRaceBet bet))
            {
                answerRow.SetActive(false);
                ShowMessage(string.Format(submitted, HorseRaceBets.GetLabel(bet)), guideColor);
                Submitted?.Invoke(bet);
                yield break;
            }

            ShowMessage(answer.Length == 0 ? emptyError : string.Format(unknownError, answer), errorColor);
            Tween.ShakeLocalPosition(messageLabel.transform, new Vector3(14f, 0f, 0f), 0.3f, 18f);
            answerField.ActivateInputField();
        }

        private void OnDisable() => isSubmitting = false;

        private void ShowMessage(string message, Color color)
        {
            messageLabel.text = message;
            messageLabel.color = color;
        }
    }
}
