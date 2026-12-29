using System;
using System.Collections;
using GGMLib.EventSystem;
using HorseRace.Racing.CoreSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HorseRace.Racing
{
	[DisallowMultipleComponent]
	public sealed class SansDialogueUI : MonoBehaviour
	{
		private enum StepKind
		{
			Dialogue,
			Blackout
		}

		[Serializable]
		private struct Step
		{
			public StepKind kind;

			[TextArea(2, 4)]
			public string text;

			[Min(0f)]
			[Tooltip("이 대사의 초당 글자 수입니다. 0이면 기본 속도를 사용합니다.")]
			public float charactersPerSecond;

			[Min(0f)]
			[Tooltip("대사가 다 나온 뒤 또는 완전히 어두워진 뒤 유지할 시간입니다.")]
			public float holdSeconds;

			[Min(0f)]
			[Tooltip("암전과 복귀에 각각 걸리는 시간입니다.")]
			public float fadeSeconds;
		}

		[SerializeField]
		[Tooltip("암전이 걷힐 때 보여줄 아이콘입니다. 비워 두면 기본 아이콘을 사용합니다.")]
		private Sprite _postBlackoutIcon;

		[SerializeField]
		[Min(1f)]
		[Tooltip("개별 속도가 0인 대사에 적용하는 초당 글자 수입니다.")]
		private float _charactersPerSecond = 30f;

		[SerializeField]
		private Step[] _steps;

		[SerializeField]
		private GameEventChannelSO _soundChannel;

		[SerializeField]
		private SoundClipSO _typingSound;

		[SerializeField]
		private SoundClipSO _blackoutSound;

		[SerializeField]
		private Image _bubble;

		[SerializeField]
		private Image _portrait;

		[SerializeField]
		private TextMeshProUGUI _text;

		[SerializeField]
		private Image _blackout;

		internal void Play()
		{
			StopPlayback();
			if (isActiveAndEnabled && _steps != null && _steps.Length != 0 && !(_bubble == null) && !(_text == null) && !(_blackout == null))
			{
				SetPortrait(null);
				StartCoroutine(PlaySteps());
			}
		}

		internal void StopPlayback()
		{
			StopAllCoroutines();
			HideVisuals();
		}

		private IEnumerator PlaySteps()
		{
			Step[] steps = _steps;
			for (int i = 0; i < steps.Length; i++)
			{
				Step step = steps[i];
				if (step.kind == StepKind.Blackout)
				{
					yield return PlayBlackout(step);
				}
				else if (!string.IsNullOrWhiteSpace(step.text))
				{
					_bubble.gameObject.SetActive(value: true);
					yield return TypeLine(step);
					if (step.holdSeconds > 0f)
					{
						yield return new WaitForSecondsRealtime(step.holdSeconds);
					}
				}
			}
			HideVisuals();
		}

		private IEnumerator TypeLine(Step step)
		{
			_text.text = step.text;
			_text.maxVisibleCharacters = 0;
			_text.ForceMeshUpdate();
			int characterCount = _text.textInfo.characterCount;
			float visibleCharacters = 0f;
			float rate = ((step.charactersPerSecond > 0f) ? step.charactersPerSecond : Mathf.Max(1f, _charactersPerSecond));
			while (visibleCharacters < (float)characterCount)
			{
				yield return null;
				visibleCharacters += rate * Time.unscaledDeltaTime;
				int maxVisibleCharacters = _text.maxVisibleCharacters;
				int num = Mathf.Min(characterCount, Mathf.FloorToInt(visibleCharacters));
				_text.maxVisibleCharacters = num;
				for (int i = maxVisibleCharacters; i < num; i++)
				{
					if (!char.IsWhiteSpace(_text.textInfo.characterInfo[i].character))
					{
						RaiseSound(_typingSound);
						break;
					}
				}
			}
		}

		private IEnumerator PlayBlackout(Step step)
		{
			_blackout.color = Color.clear;
			_blackout.gameObject.SetActive(value: true);
			RaiseSound(_blackoutSound);
			yield return FadeBlackout(0f, 1f, step.fadeSeconds);
			if (step.holdSeconds > 0f)
			{
				yield return new WaitForSecondsRealtime(step.holdSeconds);
			}
			SetPortrait(_postBlackoutIcon);
			RaiseSound(_blackoutSound);
			yield return FadeBlackout(1f, 0f, step.fadeSeconds);
			_blackout.gameObject.SetActive(value: false);
		}

		private void SetPortrait(Sprite replacement)
		{
			if (!(_portrait == null))
			{
				_portrait.overrideSprite = replacement;
				_portrait.enabled = _portrait.overrideSprite != null;
			}
		}

		private void RaiseSound(SoundClipSO sound)
		{
			if (_soundChannel != null && sound != null)
			{
				_soundChannel.RaiseEvent(new PlaySoundEvent(sound));
			}
		}

		private IEnumerator FadeBlackout(float from, float to, float duration)
		{
			for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
			{
				_blackout.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, elapsed / duration));
				yield return null;
			}
			_blackout.color = new Color(0f, 0f, 0f, to);
		}

		private void HideVisuals()
		{
			if (_bubble != null)
			{
				_bubble.gameObject.SetActive(value: false);
			}
			if (_blackout != null)
			{
				_blackout.gameObject.SetActive(value: false);
			}
		}

		private void OnDisable()
		{
			StopPlayback();
		}
	}
}
