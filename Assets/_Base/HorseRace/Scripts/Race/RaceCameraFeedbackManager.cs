using System;
using Unity.Cinemachine;
using UnityEngine;

namespace HorseRace.Racing
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(CinemachineBrain))]
	public sealed class RaceCameraFeedbackManager : MonoBehaviour
	{
		private CinemachineBrain _brain;

		private bool _hitStopActive;

		private double _hitStopEndsAt;

		private double _shakeStartedAt;

		private float _shakeDuration;

		private float _shakeDegrees;

		private bool _shakeApplied;

		private Quaternion _unshakenRotation;

		private Quaternion _shakenRotation;

		private void OnEnable()
		{
			_brain = GetComponent<CinemachineBrain>();
			CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated);
		}

		internal static void PlayImpact(Camera camera, float hitStopDuration = 0.5f, float shakeDuration = 0.5f, float shakeDegrees = 3f)
		{
			if (camera == null)
			{
				return;
			}
			if (!camera.TryGetComponent<RaceCameraFeedbackManager>(out var component))
			{
				if (!camera.TryGetComponent<CinemachineBrain>(out var _))
				{
					return;
				}
				component = camera.gameObject.AddComponent<RaceCameraFeedbackManager>();
			}
			component.PlayHitStop(hitStopDuration);
			component.PlayShake(shakeDuration, shakeDegrees);
		}

		public void PlayHitStop(float duration)
		{
			if (isActiveAndEnabled && !(duration <= 0f))
			{
				RaceTimePause.Acquire(this);
				_hitStopActive = true;
				_hitStopEndsAt = Math.Max(_hitStopEndsAt, Time.realtimeSinceStartupAsDouble + (double)duration);
			}
		}

		public void PlayShake(float duration, float degrees)
		{
			if (isActiveAndEnabled && !(duration <= 0f) && !(degrees <= 0f))
			{
				_shakeStartedAt = Time.realtimeSinceStartupAsDouble;
				_shakeDuration = duration;
				_shakeDegrees = degrees;
			}
		}

		private void Update()
		{
			if (_hitStopActive && Time.realtimeSinceStartupAsDouble >= _hitStopEndsAt)
			{
				EndHitStop();
			}
		}

		private void OnCameraUpdated(CinemachineBrain brain)
		{
			if (!(brain != _brain) && !(brain.ControlledObject != gameObject))
			{
				float num = (float)(Time.realtimeSinceStartupAsDouble - _shakeStartedAt);
				if (num >= _shakeDuration || (brain.State.BlendHint & CameraState.BlendHints.NoOrientation) != 0)
				{
					ClearShakeOffset();
					return;
				}
				float num2 = 1f - num / _shakeDuration;
				float num3 = _shakeDegrees * num2 * num2;
				float x = Mathf.Cos(num * 67f) * num3 * 0.65f;
				float y = Mathf.Sin(num * 81f) * num3;
				float z = Mathf.Cos(num * 51f) * num3 * 0.35f;
				_unshakenRotation = brain.State.GetFinalOrientation();
				_shakenRotation = _unshakenRotation * Quaternion.Euler(x, y, z);
				transform.rotation = _shakenRotation;
				_shakeApplied = true;
			}
		}

		private void ClearShakeOffset()
		{
			if (_shakeApplied && transform.rotation == _shakenRotation)
			{
				transform.rotation = _unshakenRotation;
			}
			_shakeApplied = false;
		}

		private void EndHitStop()
		{
			RaceTimePause.Release(this);
			_hitStopActive = false;
			_hitStopEndsAt = 0.0;
		}

		private void OnDisable()
		{
			CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated);
			ClearShakeOffset();
			_shakeDuration = 0f;
			EndHitStop();
		}
	}
}
