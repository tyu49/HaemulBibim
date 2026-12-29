using HorseRace.Racing.CoreSystem;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HorseRace.Racing
{
	[CreateAssetMenu(fileName = "TimeStop", menuName = "SO/Horse Events/Time Stop")]
	public sealed class TimeStopEventSO : HorseEventSO
	{
		private sealed class Cast : Instance
		{
			private const float CameraPullbackDuration = 0.55f;

			private const float CameraReturnDuration = 0.8f;

			private const float GrayscaleFadeDuration = 0.2f;

			private readonly TimeStopEventSO _definition;

			private readonly HorseLapRunner _runner;

			private readonly Animator _animator;

			private LeaderCameraController _cameraController;

			private RaceBgmManager _bgmManager;

			private AnimatorUpdateMode _originalAnimatorMode;

			private TimeStopWave _wave;

			private TimeStopGrayscale _grayscale;

			private float _remaining;

			private float _stoppedElapsed;

			private bool _timeStopped;

			private bool _isFinished;

			public override bool IsFinished => _isFinished;

			public Cast(HorseEffectModule owner, TimeStopEventSO definition)
			{
				_definition = definition;
				_runner = owner.Runner;
				_animator = owner.GetComponent<Animator>();
			}

			public override void Begin()
			{
				if (_activeCast != null || !_runner.TryBeginStationaryCast(_definition._castState))
				{
					_isFinished = true;
					return;
				}
				_activeCast = this;
				_remaining = Mathf.Max(0.1f, _definition._castDuration);
				_runner.LapCompleted += OnLapCompleted;
				RaceFlowController boundRace = _runner.BoundRace;
				boundRace?.PlaySound(_definition._castSound);
				_cameraController = ((boundRace != null) ? boundRace.CameraController : null);
				_bgmManager = ((boundRace != null) ? boundRace.BgmManager : null);
				if (_cameraController != null)
				{
					_cameraController.FocusEffectCaster(_runner);
				}
			}

			public override void Tick(float deltaTime)
			{
				if (_isFinished)
				{
					return;
				}
				if (!_timeStopped)
				{
					if (Time.timeScale > 0f)
					{
						_remaining -= deltaTime;
						if (_remaining <= 0f)
						{
							StopTime();
						}
					}
					return;
				}
				float num = Mathf.Min(RaceClock.UnscaledDeltaTime, _remaining);
				_remaining -= num;
				_stoppedElapsed += num;
				_runner.AdvanceDuringTimeStop(num);
				_wave?.Advance(num);
				UpdatePresentation();
				if (_remaining <= 0f)
				{
					_isFinished = true;
				}
			}

			private void StopTime()
			{
				_runner.EndStationaryCast();
				_originalAnimatorMode = _animator.updateMode;
				_animator.updateMode = AnimatorUpdateMode.UnscaledTime;
				_timeStopped = true;
				_remaining = Mathf.Max(0.1f, _definition._stopDuration);
				RaceTimePause.Acquire(this);
				if (_bgmManager != null)
				{
					_bgmManager.BeginTimeStop();
				}
				if (_definition._shockwaveMaterial != null)
				{
					_wave = new TimeStopWave(_runner.MovementRoot.position, _definition._shockwaveMaterial, Mathf.Max(1f, _definition._shockwaveRadius));
					_runner.BoundRace?.PlaySound(_definition._shockwaveSound, ignoreListenerPause: true);
				}
				Camera main = Camera.main;
				if (main != null && main.TryGetComponent<UniversalAdditionalCameraData>(out var component))
				{
					_grayscale = new TimeStopGrayscale(component);
				}
				RaceCameraFeedbackManager.PlayImpact(main, 0f, _definition._shakeDuration, _definition._shakeDegrees);
			}

			private void UpdatePresentation()
			{
				float num = Mathf.Max(0f, _stoppedElapsed - TimeStopWave.Duration);
				float num2 = Mathf.SmoothStep(0f, 1f, _stoppedElapsed / 0.55f);
				float num3 = Mathf.SmoothStep(0f, 1f, num / 0.8f);
				float num4 = num2 * (1f - num3);
				float distanceScale = Mathf.Lerp(1f, Mathf.Max(1f, _definition._cameraPullbackScale), num4);
				if (_cameraController != null)
				{
					_cameraController.SetEffectFocusFraming(_runner, distanceScale, Mathf.Max(0f, _definition._cameraZoomOutDegrees) * num4);
				}
				_grayscale?.SetWeight(Mathf.Clamp01(num / 0.2f));
			}

			private void OnLapCompleted(HorseLapRunner runner)
			{
				Dispose();
			}

			public override void Dispose()
			{
				_isFinished = true;
				if (_activeCast != this)
				{
					return;
				}
				_activeCast = null;
				RaceTimePause.Release(this);
				if (_timeStopped && _bgmManager != null)
				{
					_bgmManager.EndTimeStop();
				}
				_wave?.Dispose();
				_grayscale?.Dispose();
				if (_timeStopped && _animator != null)
				{
					_animator.updateMode = _originalAnimatorMode;
				}
				if (_runner != null)
				{
					_runner.LapCompleted -= OnLapCompleted;
					if (!_timeStopped)
					{
						_runner.EndStationaryCast();
					}
				}
				if (_cameraController != null)
				{
					_cameraController.StopEffectFocus(_runner);
				}
			}
		}

		[SerializeField]
		private AnimParamSO _castState;

		[SerializeField]
		private SoundClipSO _castSound;

		[SerializeField]
		private Material _shockwaveMaterial;

		[SerializeField]
		private SoundClipSO _shockwaveSound;

		[SerializeField]
		[Min(0.1f)]
		private float _castDuration = 2f;

		[SerializeField]
		[Min(0.1f)]
		private float _stopDuration = 7f;

		[SerializeField]
		[Min(1f)]
		private float _shockwaveRadius = 45f;

		[SerializeField]
		[Min(1f)]
		private float _cameraPullbackScale = 4.5f;

		[SerializeField]
		[Min(0f)]
		private float _cameraZoomOutDegrees = 30f;

		[SerializeField]
		[Min(0f)]
		private float _shakeDuration = 0.55f;

		[SerializeField]
		[Min(0f)]
		private float _shakeDegrees = 3f;

		private static Cast _activeCast;

		// Domain Reload가 꺼져 있어 이전 Play의 값을 직접 지운다.
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics() => _activeCast = null;

		public override HorseEventCategory Category => HorseEventCategory.DirectEffect;

		public override bool CanApply(HorseEffectModule owner)
		{
			if (_activeCast == null)
			{
				return _castState != null;
			}
			return false;
		}

		public override Instance CreateInstance(HorseEffectModule owner)
		{
			return new Cast(owner, this);
		}
	}
}
