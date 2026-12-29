using System;
using System.Collections.Generic;
using HorseRace.Racing.CoreSystem;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;

namespace HorseRace.Racing
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Animator))]
	[RequireComponent(typeof(HorseStatsModule))]
	public class HorseLapRunner : MonoBehaviour
	{
		private const float AnimationBlendDuration = 0.2f;

		private static readonly HashSet<HorseLapRunner> _activeRunners = new HashSet<HorseLapRunner>();

		[SerializeField]
		[Tooltip("출발 위치와 전진 방향의 기준입니다. 외형을 따로 회전할 때 부모 이동 루트를 연결하세요.")]
		private Transform _movementRoot;

		[SerializeField]
		[Tooltip("달리는 동안 라인과 물리 충돌하는 몸통 콜라이더입니다.")]
		private BoxCollider _lineContactCollider;

		[SerializeField]
		private bool _startOnPlay = true;

		[SerializeField]
		[Tooltip("골인 후에도 경주 방향으로 계속 전진합니다.")]
		private bool _continueAfterFinish;

		[SerializeField]
		private bool _useRootMotion;

		[SerializeField]
		[Min(0f)]
		[Tooltip("랜덤 변화의 기준이 되는 기본 이동 속도입니다.")]
		private float _moveSpeed = 10f;

		[SerializeField]
		[Min(0.01f)]
		[Tooltip("달리기 애니메이션을 1배속으로 재생할 기준 이동 속도입니다.")]
		private float _animationReferenceSpeed = 10f;

		[SerializeField]
		[Tooltip("기본 완주 판정용 몸 크기(월드 m)입니다. HorseLengthModule이 있으면 기본 Z는 Base Body Length를 사용합니다.")]
		private Vector3 _finishBodySize = new Vector3(1f, 2f, 4f);

		[SerializeField]
		[Tooltip("이동 루트 기준 완주 판정 몸 중심의 오프셋(월드 m)입니다.")]
		private Vector3 _finishBodyCenter = new Vector3(0f, 1f, 0f);

		[SerializeField]
		private bool _randomizeSpeed = true;

		[SerializeField]
		[Min(0f)]
		[Tooltip("기본 속도를 기준으로 목표 속도가 변하는 최대 폭입니다.")]
		private float _speedVariation = 2f;

		[SerializeField]
		[Tooltip("목표 속도를 다시 선택하기까지의 최소·최대 시간(초)입니다.")]
		private Vector2 _speedChangeInterval = new Vector2(1f, 3f);

		[SerializeField]
		[Min(0f)]
		private float _speedTransitionDuration = 0.5f;

		[FormerlySerializedAs("_runningParameter")]
		[SerializeField]
		private AnimParamSO _runningState;

		[SerializeField]
		private AnimParamSO _idleState;

		[SerializeField]
		[Tooltip("골인 후 재생할 Animator 상태입니다.")]
		private AnimParamSO _finishState;

		[SerializeField]
		private AnimParamSO _runningSpeedParameter;

		[SerializeField]
		[Min(0f)]
		private int _animationLayer;

		[SerializeField]
		private UnityEvent _onLapCompleted = new UnityEvent();

		[SerializeField]
		private UnityEvent _onEliminated = new UnityEvent();

		private Animator _animator;

		private HorseStatsModule _stats;

		private HorseLengthModule _length;

		private RaceFinishLine _finishLine;

		private Vector3 _startPosition;

		private Quaternion _startRotation;

		private Quaternion _raceRotation;

		private Vector3 _raceForward;

		private bool _hasStartingPose;

		private bool _preparedForStart;

		private bool _finishContactBlocked;

		private bool _isCastingInPlace;

		private int _unscaledMovementFrame = -1;

		private Vector3 _previousFinishCenter;

		private Vector3 _previousFinishExtents;

		private Vector3 _currentFinishCenter;

		private Vector3 _currentFinishExtents;

		private int _finishSampleFrame = -1;

		private float _currentMoveSpeed;

		private float? _moveSpeedOverride;

		private float _targetMoveSpeed;

		private float _transitionStartSpeed;

		private float _transitionElapsed;

		private float _speedChangeTimer;

		private bool _wasRandomSpeedEnabled;

		private Renderer[] _hiddenRenderers;

		private Transform _eliminationSource;

		internal static IReadOnlyCollection<HorseLapRunner> ActiveRunners => _activeRunners;

		private bool IsCelebrating
		{
			get
			{
				if (HasFinished)
				{
					return _finishState != null;
				}
				return false;
			}
		}

		private bool UsesRootMotion
		{
			get
			{
				if (_useRootMotion && !IsCelebrating)
				{
					return !_moveSpeedOverride.HasValue;
				}
				return false;
			}
		}

		public bool IsRunning { get; private set; }

		/// <summary>말 번호. 난수를 말마다 따로 뽑는 데 쓴다.</summary>
		internal int RaceNumber { get; set; }

		public bool HasFinished { get; private set; }

		public bool IsEliminated { get; private set; }

		public Transform MovementRoot
		{
			get
			{
				if (!(_movementRoot != null))
				{
					return transform;
				}
				return _movementRoot;
			}
		}

		internal BoxCollider LineContactCollider => _lineContactCollider;

		internal Vector3 RaceForward => _raceForward;

		internal HorseReplicaChain ReplicaChain { get; set; }

		public HorseEventSO EliminationCause { get; private set; }

		internal bool KeepEliminationSource { get; private set; }

		public bool StartOnPlay
		{
			get
			{
				return _startOnPlay;
			}
			set
			{
				_startOnPlay = value;
			}
		}

		public bool ContinueAfterFinish
		{
			get
			{
				return _continueAfterFinish;
			}
			set
			{
				_continueAfterFinish = value;
			}
		}

		public float DistanceTravelled { get; private set; }

		public float RacePosition => Vector3.Dot(MovementRoot.position - ((_finishLine != null) ? _finishLine.Center : Vector3.zero), _raceForward);

		public float FinishReachBonus
		{
			get
			{
				if (!(_length != null))
				{
					return 0f;
				}
				return _length.FrontExtension;
			}
		}

		public float CurrentMoveSpeed
		{
			get
			{
				if (!IsRunning || _isCastingInPlace)
				{
					return 0f;
				}
				return _moveSpeedOverride ?? Mathf.Max(0f, _currentMoveSpeed + ((_stats != null) ? _stats.SpeedBonus : 0f));
			}
		}

		public float MoveSpeed
		{
			get
			{
				return _moveSpeed;
			}
			set
			{
				_moveSpeed = Mathf.Max(0f, value);
				ResetSpeedVariation();
			}
		}

		internal RaceFlowController BoundRace
		{
			get
			{
				if (!(_finishLine != null))
				{
					return null;
				}
				return _finishLine.BoundRace;
			}
		}

		public event Action<HorseLapRunner> LapCompleted;

		public event Action<HorseLapRunner> LapStopped;

		public event Action<HorseLapRunner> LapStarting;

		public event Action<HorseLapRunner> Eliminated;

		private void Awake()
		{
			_animator = GetComponent<Animator>();
			_stats = GetComponent<HorseStatsModule>();
			_length = GetComponent<HorseLengthModule>();
			_animator.applyRootMotion = true;
			_animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
			if (_lineContactCollider != null)
			{
				_lineContactCollider.enabled = false;
			}
			ResetSpeedVariation();
		}

		private void Start()
		{
			if (_startOnPlay)
			{
				StartLap();
			}
			else
			{
				PlayAnimationState(_idleState);
			}
		}

		private void OnEnable()
		{
			_activeRunners.Add(this);
		}

		private void Update()
		{
			if (!IsEliminated && !(Time.timeScale <= 0f) && _unscaledMovementFrame != Time.frameCount)
			{
				float deltaTime = Time.deltaTime;
				UpdateSpeedVariation(deltaTime);
				float currentMoveSpeed = CurrentMoveSpeed;
				UpdateAnimationSpeed(currentMoveSpeed);
				if (!UsesRootMotion)
				{
					AdvanceStraight(currentMoveSpeed * deltaTime);
				}
			}
		}

		public void StartLap()
		{
			if (PrepareLap(playIdle: false))
			{
				BeginRunning();
			}
		}

		internal void StartPreparedLap()
		{
			if (!_preparedForStart)
			{
				StartLap();
				return;
			}
			MovementRoot.SetPositionAndRotation(_startPosition, _startRotation);
			ResetFinishSample();
			BeginRunning();
		}

		private void BeginRunning()
		{
			_preparedForStart = false;
			IsRunning = true;
			if (_lineContactCollider != null)
			{
				_lineContactCollider.enabled = true;
			}
			ResetSpeedVariation();
			UpdateAnimationSpeed();
			PlayAnimationState(_runningState);
		}

		public bool PrepareLap()
		{
			return PrepareLap(playIdle: true);
		}

		private bool PrepareLap(bool playIdle)
		{
			if (!_hasStartingPose)
			{
				Vector3 vector = Vector3.ProjectOnPlane(MovementRoot.forward, Vector3.up);
				if (vector.sqrMagnitude < 1E-06f)
				{
					Debug.LogError("Movement Root의 앞 방향을 XZ 평면으로 향하게 배치하세요.", this);
					return false;
				}
				_startPosition = MovementRoot.position;
				_startRotation = MovementRoot.rotation;
				_raceForward = vector.normalized;
				_raceRotation = Quaternion.LookRotation(_raceForward, Vector3.up);
				_hasStartingPose = true;
			}
			StopRunning();
			if (_hiddenRenderers != null)
			{
				Renderer[] hiddenRenderers = _hiddenRenderers;
				foreach (Renderer renderer in hiddenRenderers)
				{
					if (renderer != null)
					{
						renderer.enabled = true;
					}
				}
				_hiddenRenderers = null;
			}
			IsEliminated = false;
			EliminationCause = null;
			_eliminationSource = null;
			KeepEliminationSource = false;
			HasFinished = false;
			DistanceTravelled = 0f;
			LapStarting?.Invoke(this);
			MovementRoot.SetPositionAndRotation(_startPosition, _startRotation);
			ResetFinishSample();
			ResetSpeedVariation();
			UpdateAnimationSpeed();
			if (playIdle)
			{
				PlayAnimationState(_idleState);
			}
			_preparedForStart = true;
			return true;
		}

		public void StopLap()
		{
			StopLap(_idleState);
		}

		private void StopLap(AnimParamSO state)
		{
			StopRunning();
			PlayAnimationState(state);
		}

		private void StopRunning()
		{
			_preparedForStart = false;
			IsRunning = false;
			if (_lineContactCollider != null)
			{
				_lineContactCollider.enabled = false;
			}
			LapStopped?.Invoke(this);
			ResetSpeedVariation();
			UpdateAnimationSpeed();
		}

		public void Eliminate(HorseEventSO cause = null, bool allowStopped = false)
		{
			Eliminate(cause, allowStopped, null);
		}

		internal void Eliminate(HorseEventSO cause, bool allowStopped, Transform eliminationSource)
		{
			if ((IsRunning || allowStopped) && !HasFinished && !IsEliminated)
			{
				IsEliminated = true;
				EliminationCause = cause;
				_eliminationSource = eliminationSource;
				StopLap();
				Eliminated?.Invoke(this);
				_onEliminated.Invoke();
			}
		}

		internal Transform PreserveEliminationSource()
		{
			KeepEliminationSource = _eliminationSource != null;
			return _eliminationSource;
		}

		internal void EliminateAndHide(HorseEventSO cause)
		{
			if (IsRunning && !HasFinished && !IsEliminated)
			{
				_hiddenRenderers = Array.FindAll(GetComponentsInChildren<Renderer>(includeInactive: true), (Renderer renderer) => renderer.enabled);
				Renderer[] hiddenRenderers = _hiddenRenderers;
				for (int num = 0; num < hiddenRenderers.Length; num++)
				{
					hiddenRenderers[num].enabled = false;
				}
				Eliminate(cause);
			}
		}

		internal void SetFinishLine(RaceFinishLine finishLine)
		{
			_finishLine = finishLine;
		}

		internal bool SharesRaceWith(HorseLapRunner other)
		{
			return _finishLine == other._finishLine;
		}

		internal void SetMoveSpeedOverride(float? speed)
		{
			_moveSpeedOverride = speed;
		}

		internal bool IsRaceLeader()
		{
			RaceFlowController boundRace = BoundRace;
			if (boundRace != null)
			{
				return boundRace.GetRacingLeader() == this;
			}
			return false;
		}

		internal bool TryPlayRunningAnimation(AnimParamSO state)
		{
			if (isActiveAndEnabled && IsRunning && !HasFinished)
			{
				return TryPlayAnimationState(state);
			}
			return false;
		}

		internal void RestoreRunningAnimation()
		{
			TryPlayRunningAnimation(_runningState);
		}

		internal bool TryBeginStationaryCast(AnimParamSO state)
		{
			if (!TryPlayRunningAnimation(state))
			{
				return false;
			}
			_isCastingInPlace = true;
			UpdateAnimationSpeed();
			return true;
		}

		internal void EndStationaryCast()
		{
			_isCastingInPlace = false;
			UpdateAnimationSpeed();
			RestoreRunningAnimation();
		}

		internal void AdvanceDuringTimeStop(float unscaledDeltaTime)
		{
			_unscaledMovementFrame = Time.frameCount;
			UpdateAnimationSpeed();
			AdvanceStraight(CurrentMoveSpeed * unscaledDeltaTime);
		}

		private void OnAnimatorMove()
		{
			ApplyRootMotion(_animator.deltaPosition);
		}

		public void ApplyRootMotion(Vector3 deltaPosition)
		{
			if (UsesRootMotion && !_isCastingInPlace && !(Time.timeScale <= 0f) && _unscaledMovementFrame != Time.frameCount)
			{
				AdvanceStraight(Vector3.Dot(deltaPosition, transform.forward));
			}
		}

		private void AdvanceStraight(float distance)
		{
			if (isActiveAndEnabled && IsRunning && !float.IsNaN(distance) && !float.IsInfinity(distance) && !(distance <= 0f))
			{
				MovementRoot.position += _raceForward * distance;
				DistanceTravelled += distance;
			}
		}

		internal bool TryGetFinishContact(RaceFinishLine finishLine, out float fraction)
		{
			fraction = 0f;
			if (!_finishContactBlocked)
			{
				return TryGetLineContact(finishLine, out fraction);
			}
			return false;
		}

		internal bool TryGetLineContact(FallingLine line, out float fraction)
		{
			int frameCount = Time.frameCount;
			if (_finishSampleFrame != frameCount)
			{
				_previousFinishCenter = _currentFinishCenter;
				_previousFinishExtents = _currentFinishExtents;
				GetFinishSample(out _currentFinishCenter, out _currentFinishExtents);
				if (_finishSampleFrame >= 0 && _finishSampleFrame < frameCount - 1)
				{
					_previousFinishCenter = _currentFinishCenter;
					_previousFinishExtents = _currentFinishExtents;
				}
				_finishSampleFrame = frameCount;
			}
			return line.TryGetContact(_previousFinishCenter, _currentFinishCenter, _raceRotation, _previousFinishExtents, _currentFinishExtents, out fraction);
		}

		internal bool CompleteRace(RaceFinishLine finishLine)
		{
			if (finishLine == null || finishLine != _finishLine || !isActiveAndEnabled || !IsRunning || HasFinished || IsEliminated || _finishContactBlocked)
			{
				return false;
			}
			HasFinished = true;
			finishLine.Fall();
			if (!_continueAfterFinish)
			{
				StopLap(IsCelebrating ? _finishState : _idleState);
			}
			else if (IsCelebrating)
			{
				UpdateAnimationSpeed();
				PlayAnimationState(_finishState);
			}
			LapCompleted?.Invoke(this);
			_onLapCompleted.Invoke();
			return true;
		}

		internal void SetFinishContactBlocked(bool blocked)
		{
			_finishContactBlocked = blocked;
			ResetFinishSample();
		}

		private void GetFinishSample(out Vector3 center, out Vector3 extents)
		{
			center = MovementRoot.position + _raceRotation * _finishBodyCenter;
			float num = ((_length != null) ? _length.BaseBodyLength : Mathf.Max(0.01f, _finishBodySize.z));
			extents = new Vector3(Mathf.Max(0.01f, _finishBodySize.x) * 0.5f, Mathf.Max(0.01f, _finishBodySize.y) * 0.5f, num * 0.5f + FinishReachBonus);
			if (ReplicaChain != null && ReplicaChain.TryGetLeadDepth(center, out var rear, out var front))
			{
				center += _raceForward * ((rear + front) * 0.5f);
				extents.z = (front - rear) * 0.5f;
			}
		}

		private void ResetFinishSample()
		{
			GetFinishSample(out _currentFinishCenter, out _currentFinishExtents);
			_finishSampleFrame = -1;
		}

		private void UpdateAnimationSpeed()
		{
			UpdateAnimationSpeed(CurrentMoveSpeed);
		}

		private void UpdateAnimationSpeed(float moveSpeed)
		{
			if (!(_animator == null))
			{
				float num = (IsRunning ? (moveSpeed / Mathf.Max(0.01f, _animationReferenceSpeed)) : 1f);
				if (_runningSpeedParameter != null)
				{
					_animator.speed = 1f;
					_animator.SetFloat(_runningSpeedParameter.ParamHash, num);
				}
				else
				{
					_animator.speed = ((IsCelebrating || _isCastingInPlace) ? 1f : num);
				}
			}
		}

		private void ResetSpeedVariation()
		{
			_currentMoveSpeed = Mathf.Max(0f, _moveSpeed);
			_targetMoveSpeed = _currentMoveSpeed;
			_transitionStartSpeed = _currentMoveSpeed;
			_transitionElapsed = 0f;
			_wasRandomSpeedEnabled = _randomizeSpeed;
			_speedChangeTimer = ((IsRunning && _randomizeSpeed) ? GetSpeedChangeInterval() : 0f);
		}

		private void UpdateSpeedVariation(float deltaTime)
		{
			if (!IsRunning)
			{
				return;
			}
			if (_randomizeSpeed != _wasRandomSpeedEnabled)
			{
				ResetSpeedVariation();
			}
			if (!_randomizeSpeed)
			{
				_currentMoveSpeed = Mathf.Max(0f, _moveSpeed);
				return;
			}
			_speedChangeTimer -= deltaTime;
			if (_speedChangeTimer <= 0f)
			{
				float num = Mathf.Max(0f, _moveSpeed);
				float num2 = Mathf.Max(0f, _speedVariation);
				_transitionStartSpeed = _currentMoveSpeed;
				_targetMoveSpeed = RaceClock.Range(RaceNumber, Mathf.Max(0f, num - num2), num + num2);
				_transitionElapsed = 0f;
				_speedChangeTimer = GetSpeedChangeInterval();
			}
			float num3 = Mathf.Max(0f, _speedTransitionDuration);
			if (num3 <= 0f)
			{
				_currentMoveSpeed = _targetMoveSpeed;
				return;
			}
			_transitionElapsed = Mathf.Min(_transitionElapsed + deltaTime, num3);
			float t = Mathf.SmoothStep(0f, 1f, _transitionElapsed / num3);
			_currentMoveSpeed = Mathf.Lerp(_transitionStartSpeed, _targetMoveSpeed, t);
		}

		private float GetSpeedChangeInterval()
		{
			float num = Mathf.Max(0.01f, Mathf.Min(_speedChangeInterval.x, _speedChangeInterval.y));
			float maxInclusive = Mathf.Max(num, Mathf.Max(_speedChangeInterval.x, _speedChangeInterval.y));
			return RaceClock.Range(RaceNumber, num, maxInclusive);
		}

		private void PlayAnimationState(AnimParamSO state)
		{
			TryPlayAnimationState(state);
		}

		private bool TryPlayAnimationState(AnimParamSO state)
		{
			if (_animator == null)
			{
				_animator = GetComponent<Animator>();
			}
			if (IsEliminated || !_animator.isActiveAndEnabled || _animator.runtimeAnimatorController == null)
			{
				return false;
			}
			if (state == null || string.IsNullOrWhiteSpace(state.ParamName))
			{
				Debug.LogWarning("재생할 Animator 상태 경로를 지정한 AnimParamSO를 연결하세요.", this);
				return false;
			}
			if (_animationLayer < 0 || _animationLayer >= _animator.layerCount)
			{
				Debug.LogWarning($"Animator에 Animation Layer 인덱스 {_animationLayer}가 없습니다.", this);
				return false;
			}
			if (!_animator.HasState(_animationLayer, state.ParamHash))
			{
				Debug.LogWarning($"Animator 레이어 {_animationLayer}에 '{state.ParamName}' 노드가 없습니다.", this);
				return false;
			}
			_animator.CrossFadeInFixedTime(state.ParamHash, 0.2f, _animationLayer);
			return true;
		}

		private void OnDisable()
		{
			_activeRunners.Remove(this);
			StopLap();
		}
	}
}
