using HorseRace.Racing.CoreSystem;
using UnityEngine;

namespace HorseRace.Racing
{
	[CreateAssetMenu(fileName = "HorseKick", menuName = "SO/Horse Events/Horse Kick")]
	public sealed class HorseKickEventSO : HorseEventSO
	{
		private sealed class KickInstance : Instance
		{
			private enum Phase
			{
				Approaching,
				Kicking,
				Recovering,
				Finished
			}

			private const float AlignmentTolerance = 0.2f;

			private const float FacingToleranceDegrees = 3f;

			private readonly HorseLapRunner _attacker;

			private readonly HorseKickEventSO _definition;

			private HorseLapRunner _target;

			private HorseRagdollModule _targetRagdoll;

			private Vector3 _right;

			private float _targetSide;

			private Quaternion _originalLocalRotation;

			private Phase _phase;

			private float _phaseTime;

			private bool _hasControl;

			private bool _kickStatePlayed;

			public override bool IsFinished => _phase == Phase.Finished;

			public KickInstance(HorseLapRunner attacker, HorseKickEventSO definition)
			{
				_attacker = attacker;
				_definition = definition;
			}

			public override void Begin()
			{
				_target = FindTarget(_attacker, out _targetRagdoll);
				if (_target == null)
				{
					_phase = Phase.Finished;
					return;
				}
				_right = Vector3.Cross(Vector3.up, _attacker.RaceForward);
				Vector3 lhs = _attacker.MovementRoot.position - _target.MovementRoot.position;
				_targetSide = ((Vector3.Dot(lhs, _right) < 0f) ? (-1f) : 1f);
				_originalLocalRotation = _attacker.transform.localRotation;
				_attacker.LapCompleted += OnLapCompleted;
				_hasControl = true;
			}

			public override void Tick(float deltaTime)
			{
				if (IsFinished || deltaTime <= 0f || Time.timeScale <= 0f)
				{
					return;
				}
				_phaseTime += deltaTime;
				if (_phase == Phase.Recovering)
				{
					if (_phaseTime >= _definition._recoveryDuration)
					{
						_phase = Phase.Finished;
					}
					return;
				}
				if (!IsRacingOpponent(_attacker, _target) || IsAscending(_target) || _targetRagdoll == null || _targetRagdoll.IsRagdoll)
				{
					_phase = Phase.Finished;
					return;
				}
				Vector3 direction = MatchTarget(deltaTime, out var forwardError, out var sideError);
				bool flag = Mathf.Abs(forwardError) <= 0.2f && Mathf.Abs(sideError) <= 0.2f;
				if (_phase == Phase.Approaching)
				{
					if (_phaseTime >= _definition._approachTimeout || (flag && FaceTarget(direction, deltaTime)))
					{
						_phase = Phase.Kicking;
						_phaseTime = 0f;
						_kickStatePlayed = _definition._kickState != null && _attacker.TryPlayRunningAnimation(_definition._kickState);
					}
					return;
				}
				FaceTarget(direction, deltaTime);
				if (!(_phaseTime < _definition._hitDelay))
				{
					_phase = Phase.Recovering;
					_phaseTime = 0f;
					_attacker.SetMoveSpeedOverride(null);
					Hit(direction.normalized);
				}
			}

			private Vector3 MatchTarget(float deltaTime, out float forwardError, out float sideError)
			{
				Transform movementRoot = _attacker.MovementRoot;
				Vector3 vector = _target.MovementRoot.position - movementRoot.position;
				forwardError = Vector3.Dot(vector, _attacker.RaceForward);
				float num = Mathf.Clamp(forwardError / deltaTime, 0f - _definition._catchUpSpeed, _definition._catchUpSpeed);
				_attacker.SetMoveSpeedOverride(Mathf.Max(0f, _target.CurrentMoveSpeed + num));
				sideError = Vector3.Dot(vector, _right) + _targetSide * _definition._sideDistance;
				float num2 = Mathf.MoveTowards(0f, sideError, _definition._sideApproachSpeed * deltaTime);
				movementRoot.position += _right * num2;
				sideError -= num2;
				return Vector3.ProjectOnPlane(vector - _right * num2, Vector3.up);
			}

			private bool FaceTarget(Vector3 direction, float deltaTime)
			{
				if (direction.sqrMagnitude < 0.0001f)
				{
					return false;
				}
				Transform transform = _attacker.transform;
				Quaternion quaternion = Quaternion.LookRotation(direction);
				transform.rotation = Quaternion.RotateTowards(transform.rotation, quaternion, _definition._turnSpeed * deltaTime);
				return Quaternion.Angle(transform.rotation, quaternion) <= 3f;
			}

			private void Hit(Vector3 direction)
			{
				bool flag = _target.IsRaceLeader();
				Vector3 direction2 = direction * _definition._launchSpeed + Vector3.up * _definition._launchUpSpeed;
				if (_targetRagdoll.Launch(_targetRagdoll.transform.InverseTransformDirection(direction2), 0.5f, 0f, 1f, 20f, 6f, 35f, 1.5f, _definition))
				{
					_attacker.BoundRace?.PlaySound(_definition._hitSound);
					if (flag)
					{
						RaceCameraFeedbackManager.PlayImpact(Camera.main, _definition._hitStopDuration, _definition._cameraShakeDuration, _definition._cameraShakeDegrees);
					}
				}
			}

			private void OnLapCompleted(HorseLapRunner runner)
			{
				Dispose();
			}

			public override void Dispose()
			{
				_phase = Phase.Finished;
				if (_hasControl && !(_attacker == null))
				{
					_hasControl = false;
					_attacker.LapCompleted -= OnLapCompleted;
					_attacker.SetMoveSpeedOverride(null);
					_attacker.transform.localRotation = _originalLocalRotation;
					if (_kickStatePlayed)
					{
						_attacker.RestoreRunningAnimation();
					}
				}
			}
		}

		[SerializeField]
		[Min(0.5f)]
		private float _sideDistance = 1.6f;

		[SerializeField]
		[Min(0.1f)]
		private float _sideApproachSpeed = 6f;

		[SerializeField]
		[Min(0.1f)]
		private float _catchUpSpeed = 16f;

		[SerializeField]
		[Min(0.1f)]
		[Tooltip("선두에게 접근할 최대 시간(초)입니다. 시간이 지나면 발차기를 시작합니다.")]
		private float _approachTimeout = 8f;

		[SerializeField]
		[Min(1f)]
		private float _turnSpeed = 540f;

		[SerializeField]
		[Tooltip("발차기 Animator 상태 경로입니다. 비워 두면 애니메이션 없이 타격을 검사합니다.")]
		private AnimParamSO _kickState;

		[SerializeField]
		private SoundClipSO _hitSound;

		[SerializeField]
		[Min(0f)]
		[Tooltip("발차기 상태를 시작한 뒤 실제 타격까지의 시간(초)입니다.")]
		private float _hitDelay = 0.35f;

		[SerializeField]
		[Min(0f)]
		[Tooltip("타격 후 달리기 상태로 돌아가기까지의 시간(초)입니다.")]
		private float _recoveryDuration = 0.45f;

		[SerializeField]
		[Min(0f)]
		private float _launchSpeed = 18f;

		[SerializeField]
		[Min(0f)]
		private float _launchUpSpeed = 9f;

		[SerializeField]
		[Min(0f)]
		private float _hitStopDuration = 0.25f;

		[SerializeField]
		[Min(0f)]
		private float _cameraShakeDuration = 0.5f;

		[SerializeField]
		[Min(0f)]
		private float _cameraShakeDegrees = 3f;

		public override HorseEventCategory Category => HorseEventCategory.DirectEffect;

		public override bool CanApply(HorseEffectModule owner)
		{
			HorseRagdollModule targetRagdoll;
			return FindTarget(owner.Runner, out targetRagdoll) != null;
		}

		public override Instance CreateInstance(HorseEffectModule owner)
		{
			return new KickInstance(owner.Runner, this);
		}

		private static HorseLapRunner FindTarget(HorseLapRunner attacker, out HorseRagdollModule targetRagdoll)
		{
			targetRagdoll = null;
			RaceFlowController boundRace = attacker.BoundRace;
			HorseLapRunner horseLapRunner = ((boundRace != null) ? boundRace.GetRacingLeader(IsAscending) : FindStandaloneLeader(attacker));
			if (horseLapRunner == attacker || !IsRacingOpponent(attacker, horseLapRunner) || !horseLapRunner.TryGetComponent<HorseRagdollModule>(out var component) || !component.CanRagdoll || component.IsRagdoll)
			{
				return null;
			}
			targetRagdoll = component;
			return horseLapRunner;
		}

		private static HorseLapRunner FindStandaloneLeader(HorseLapRunner attacker)
		{
			HorseLapRunner horseLapRunner = attacker;
			foreach (HorseLapRunner activeRunner in HorseLapRunner.ActiveRunners)
			{
				if (IsRacingOpponent(attacker, activeRunner) && activeRunner.RacePosition > horseLapRunner.RacePosition && !IsAscending(activeRunner))
				{
					horseLapRunner = activeRunner;
				}
			}
			return horseLapRunner;
		}

		private static bool IsRacingOpponent(HorseLapRunner attacker, HorseLapRunner target)
		{
			if (target != null && target.isActiveAndEnabled && target.IsRunning && !target.HasFinished && !target.IsEliminated)
			{
				return attacker.SharesRaceWith(target);
			}
			return false;
		}

		private static bool IsAscending(HorseLapRunner target)
		{
			if (target.TryGetComponent<HorseEffectModule>(out var component))
			{
				return component.HasActiveEvent<WingAscensionEventSO>();
			}
			return false;
		}
	}
}
