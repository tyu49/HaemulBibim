using PrimeTween;
using TMPro;
using UnityEngine;

namespace HorseRace.Racing
{
	[DisallowMultipleComponent]
	public class RaceStatusUI : MonoBehaviour
	{
		private const float CountdownScaleMultiplier = 1.5f;

		private const float CountdownStartScale = 0.35f;

		private const float CountdownStartTilt = -12f;

		private const float CountdownTweenFraction = 0.6f;

		private const float GoBounceScale = 1.4f;

		private const float GoExitScale = 1.15f;

		[SerializeField]
		private TextMeshProUGUI _messageText;

		[SerializeField]
		private TextMeshProUGUI _hintText;

		[SerializeField]
		private GameObject _messageRoot;

		[SerializeField]
		private GameObject _hintRoot;

		[SerializeField]
		private string _winnerPrefix = "WINNER: HORSE ";

		[SerializeField]
		private string _noWinnerMessage = "NO WINNER";

		private Vector3 _messageScale = Vector3.one;

		private Quaternion _messageRotation = Quaternion.identity;

		private Sequence _messageTween;

		private void Awake()
		{
			if (_messageText == null || _hintText == null || _messageRoot == null || _hintRoot == null)
			{
				Debug.LogError("RaceStatusUI의 Message Text, Hint Text, Message Root, Hint Root를 연결하세요.", this);
				return;
			}
			_messageScale = _messageText.rectTransform.localScale;
			_messageRotation = _messageText.rectTransform.localRotation;
		}

		public void ShowWaiting()
		{
			Hide();
		}

		public void ShowCountdown(int count, float duration)
		{
			ShowCountdownMessage(count.ToString(), duration);
		}

		public void ShowGo(float duration)
		{
			ShowGo(duration, null);
		}

		internal void ShowGo(float duration, string message)
		{
			if (Show(message ?? "GO!", string.Empty))
			{
				RectTransform rectTransform = _messageText.rectTransform;
				Vector3 vector = _messageScale * 1.5f;
				rectTransform.localScale = vector * 0.35f;
				float duration2 = duration * 0.3f;
				Vector3 angles = rectTransform.localEulerAngles;
				_messageTween = Sequence.Create()
					.Chain(Tween.Scale(rectTransform, vector * 1.4f, duration * 0.16f, Ease.OutCubic))
					.Chain(Tween.Scale(rectTransform, vector, duration * 0.22f, Ease.InOutSine))
					.ChainDelay(duration * 0.2f)
					.Chain(Tween.Scale(rectTransform, vector * 1.15f, duration * 0.12f, Ease.OutQuad))
					.Chain(Tween.Scale(rectTransform, Vector3.zero, duration2, Ease.InQuad))
					.Group(Tween.LocalEulerAngles(rectTransform, angles, angles + Vector3.back * 360f, duration2, Ease.InQuad))
					.ChainCallback(() =>
					{
						_messageTween = default;
						Hide();
					});
			}
		}

		public void ShowWinner(int number)
		{
			Show(number + _winnerPrefix, string.Empty);
		}

		internal void ShowEncounterWinner(string message)
		{
			Show(message, string.Empty);
		}

		internal void ShowSharkWinner(string message)
		{
			Show(string.IsNullOrWhiteSpace(message) ? "상어 승리!" : message, string.Empty);
		}

		public void ShowNoWinner(string message)
		{
			Show(string.IsNullOrWhiteSpace(message) ? _noWinnerMessage : message, string.Empty);
		}

		public void Hide()
		{
			Show(string.Empty, string.Empty);
		}

		private void ShowCountdownMessage(string message, float duration)
		{
			if (Show(message, string.Empty))
			{
				RectTransform rectTransform = _messageText.rectTransform;
				Vector3 vector = _messageScale * 1.5f;
				float duration2 = duration * 0.6f;
				rectTransform.localScale = vector * 0.35f;
				rectTransform.localRotation = _messageRotation * Quaternion.AngleAxis(-12f, Vector3.forward);
				_messageTween = Tween.Scale(rectTransform, vector, duration2, Ease.OutElastic)
					.Group(Tween.LocalRotation(rectTransform, _messageRotation, duration2, Ease.OutCubic));
			}
		}

		private bool Show(string message, string hint)
		{
			if (_messageText == null || _hintText == null || _messageRoot == null || _hintRoot == null)
			{
				return false;
			}
			ResetMessageAnimation();
			_messageText.text = message;
			_hintText.text = hint;
			_messageRoot.SetActive(!string.IsNullOrEmpty(message));
			_hintRoot.SetActive(!string.IsNullOrEmpty(hint));
			return true;
		}

		private void OnDisable()
		{
			ResetMessageAnimation();
		}

		private void ResetMessageAnimation()
		{
			_messageTween.Stop();
			if (!(_messageText == null))
			{
				RectTransform rectTransform = _messageText.rectTransform;
				rectTransform.localScale = _messageScale;
				rectTransform.localRotation = _messageRotation;
			}
		}
	}
}
