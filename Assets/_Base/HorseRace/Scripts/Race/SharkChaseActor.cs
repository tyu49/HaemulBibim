using System.Collections.Generic;
using HorseRace.Racing.CoreSystem;
using UnityEngine;

namespace HorseRace.Racing
{
	[DefaultExecutionOrder(200)]
	[DisallowMultipleComponent]
	public sealed class SharkChaseActor : MonoBehaviour
	{
		private const float LungeDuration = 0.3f;

		private const float CatchUpSpeed = 20f;

		private const float AnimationBlendDuration = 0.1f;

		private const float ApproachTurnSpeed = 180f;

		private const float RagdollLifetime = 4f;

		private SharkChaseEventSO _definition;

		private IReadOnlyList<HorseEffectModule> _horses;

		private HorseLapRunner _target;

		private float _targetChangedAt = float.NegativeInfinity;

		private Vector3 _targetBlendOffset;

		private Quaternion _targetBlendRotation;

		private float _biteTimer;

		private Animator _animator;

		private SharkRagdoll _ragdoll;

		private Bounds _hitBounds;

		private bool _lunging;

		private bool _playingAttack;

		private bool _resolvingBite;

		private bool _stopAfterAttack;

		private bool _approaching = true;

		internal bool HasWon { get; private set; }

		internal bool CanBeHit
		{
			get
			{
				if (isActiveAndEnabled && !HasWon && !_stopAfterAttack)
				{
					return !IsRagdoll;
				}
				return false;
			}
		}

		private bool IsRagdoll { get; set; }

		internal string WinnerMessage => _definition.NoWinnerMessage;

		private Vector3 PreviousHitCenter { get; set; }

		private Vector3 HitCenter => transform.position + transform.rotation * _hitBounds.center;

		internal void Initialize(SharkChaseEventSO definition, IReadOnlyList<HorseEffectModule> horses)
		{
			_definition = definition;
			_horses = horses;
			_animator = GetComponentInChildren<Animator>();
			_ragdoll = GetComponentInChildren<SharkRagdoll>();
			_hitBounds = MeasureHitBounds();
			PreviousHitCenter = HitCenter;
			_biteTimer = definition.NextBiteInterval();
		}

		private void LateUpdate()
		{
			if (IsRagdoll)
			{
				return;
			}
			PreviousHitCenter = HitCenter;
			UpdateAttackAnimation();
			if (HasWon)
			{
				return;
			}
			if (_stopAfterAttack)
			{
				if (!_playingAttack)
				{
					Remove();
				}
				return;
			}
			HorseLapRunner horseLapRunner = FindTrailingHorse(_horses);
			if (horseLapRunner == null)
			{
				Remove();
				return;
			}
			float maxStep = (horseLapRunner.CurrentMoveSpeed + 20f) * Time.deltaTime;
			if (_approaching)
			{
				ApproachTarget(horseLapRunner, maxStep);
				return;
			}
			_biteTimer -= Time.deltaTime;
			if (BlendTarget(horseLapRunner))
			{
				if (_lunging && _playingAttack)
				{
					_playingAttack = false;
					TryPlayAnimation(_definition.IdleState);
				}
				_lunging = false;
				_biteTimer = Mathf.Max(_biteTimer, 0.3f);
				return;
			}
			if (!_lunging && _biteTimer <= 0.3f)
			{
				_lunging = true;
				_playingAttack = TryPlayAnimation(_definition.AttackState);
			}
			float distance = _definition.FollowDistance * Mathf.Clamp01(_biteTimer / 0.3f);
			if (_biteTimer > 0f)
			{
				Follow(horseLapRunner, distance, maxStep);
				return;
			}
			Follow(horseLapRunner, 0f, float.PositiveInfinity);
			_biteTimer = _definition.NextBiteInterval();
			_lunging = false;
			RaceFlowController boundRace = horseLapRunner.BoundRace;
			_resolvingBite = true;
			horseLapRunner.EliminateAndHide(_definition);
			_resolvingBite = false;
			if (horseLapRunner.EliminationCause == _definition)
			{
				boundRace?.PlaySound(_definition.BiteSound);
			}
		}

		private void ApproachTarget(HorseLapRunner horse, float maxStep)
		{
			Pose followPose = GetFollowPose(horse, _definition.FollowDistance);
			Vector3 forward = Vector3.ProjectOnPlane(followPose.position - transform.position, Vector3.up);
			Quaternion to = ((forward.sqrMagnitude > 0.0001f) ? Quaternion.LookRotation(forward) : followPose.rotation);
			Vector3 vector = Vector3.MoveTowards(transform.position, followPose.position, maxStep);
			Quaternion rotation = Quaternion.RotateTowards(transform.rotation, to, 180f * Time.deltaTime);
			transform.SetPositionAndRotation(vector, rotation);
			_approaching = (vector - followPose.position).sqrMagnitude > 0.0001f;
		}

		private bool TryPlayAnimation(AnimParamSO state)
		{
			if (state == null || !HasAnimator() || !_animator.HasState(0, state.ParamHash))
			{
				return false;
			}
			_animator.CrossFadeInFixedTime(state.ParamHash, 0.1f, 0, 0f);
			return true;
		}

		private void UpdateAttackAnimation()
		{
			if (!_playingAttack)
			{
				return;
			}
			if (HasAnimator())
			{
				AnimatorStateInfo currentAnimatorStateInfo = _animator.GetCurrentAnimatorStateInfo(0);
				if (_animator.IsInTransition(0) || (currentAnimatorStateInfo.fullPathHash == _definition.AttackState.ParamHash && currentAnimatorStateInfo.normalizedTime < 1f))
				{
					return;
				}
			}
			_playingAttack = false;
			if (!_stopAfterAttack)
			{
				TryPlayAnimation(_definition.IdleState);
			}
		}

		private bool HasAnimator()
		{
			if (_animator != null && _animator.isActiveAndEnabled)
			{
				return _animator.layerCount > 0;
			}
			return false;
		}

		internal void FinishAsWinner()
		{
			HasWon = true;
		}

		internal bool TryGetImpactContact(Vector3 start, Vector3 end, Quaternion rotation, Bounds hitBounds, out float fraction)
		{
			fraction = 0f;
			if (!CanBeHit || hitBounds.size == Vector3.zero)
			{
				return false;
			}
			Vector3 vector = rotation * hitBounds.center;
			Vector3 hitCenter = HitCenter;
			return SweptBoxContact.TryGetContact(start + vector + (hitCenter - PreviousHitCenter), end + vector, rotation, hitBounds.extents, hitBounds.extents, hitCenter, transform.rotation, _hitBounds.extents, out fraction);
		}

		internal void LaunchRagdoll(Vector3 velocity, float tumbleSpeed, float limbSpin)
		{
			if (CanBeHit)
			{
				IsRagdoll = true;
				if (_animator != null)
				{
					_animator.enabled = false;
				}
				if (_ragdoll == null || !_ragdoll.TryLaunch(velocity, tumbleSpeed, limbSpin))
				{
					BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
					boxCollider.center = transform.InverseTransformPoint(HitCenter);
					boxCollider.size = transform.InverseTransformVector(transform.rotation * _hitBounds.size);
					Rigidbody rigidbody = gameObject.AddComponent<Rigidbody>();
					rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
					rigidbody.linearVelocity = velocity;
					rigidbody.angularVelocity = RagdollPhysics.RandomTumbleAxis() * Mathf.Max(0f, tumbleSpeed);
				}
				Object.Destroy(gameObject, 4f);
			}
		}

		private Bounds MeasureHitBounds()
		{
			Bounds bounds = default;
			bool flag = false;
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>();
			foreach (Renderer renderer in componentsInChildren)
			{
				if (renderer.enabled && (renderer is SkinnedMeshRenderer || renderer is MeshRenderer))
				{
					if (flag)
					{
						bounds.Encapsulate(renderer.bounds);
					}
					else
					{
						bounds = renderer.bounds;
					}
					flag = true;
				}
			}
			if (!flag)
			{
				return new Bounds(Vector3.zero, Vector3.one);
			}
			return new Bounds(Quaternion.Inverse(transform.rotation) * (bounds.center - transform.position), bounds.size);
		}

		internal void StopEncounter()
		{
			if (!IsRagdoll)
			{
				if (_resolvingBite && _playingAttack)
				{
					_stopAfterAttack = true;
				}
				else
				{
					Remove();
				}
			}
		}

		private void Remove()
		{
			gameObject.SetActive(value: false);
			Object.Destroy(gameObject);
		}

		private bool BlendTarget(HorseLapRunner horse)
		{
			bool flag = _target != horse;
			if (flag)
			{
				_target = horse;
				_targetChangedAt = RaceClock.Now;
			}
			float num = RaceClock.Now - _targetChangedAt;
			float targetBlendDuration = _definition.TargetBlendDuration;
			if (num >= targetBlendDuration)
			{
				return false;
			}
			Pose followPose = GetFollowPose(horse, _definition.FollowDistance);
			if (flag)
			{
				_targetBlendOffset = transform.position - followPose.position;
				_targetBlendRotation = transform.rotation;
			}
			float num2 = Mathf.SmoothStep(0f, 1f, num / targetBlendDuration);
			Vector3 position = followPose.position + _targetBlendOffset * (1f - num2);
			Quaternion rotation = Quaternion.Slerp(_targetBlendRotation, followPose.rotation, num2);
			transform.SetPositionAndRotation(position, rotation);
			return true;
		}

		private void Follow(HorseLapRunner horse, float distance, float maxStep)
		{
			Pose followPose = GetFollowPose(horse, distance);
			Vector3 position = Vector3.MoveTowards(transform.position, followPose.position, maxStep);
			transform.SetPositionAndRotation(position, followPose.rotation);
		}

		private Pose GetFollowPose(HorseLapRunner horse, float distance)
		{
			Transform movementRoot = horse.MovementRoot;
			Vector3 normalized = Vector3.ProjectOnPlane(movementRoot.forward, Vector3.up).normalized;
			return new Pose(movementRoot.position - normalized * distance + Vector3.up * _definition.HeightOffset, Quaternion.LookRotation(normalized));
		}

		internal static HorseLapRunner FindTrailingHorse(IReadOnlyList<HorseEffectModule> horses)
		{
			if (horses == null)
			{
				return null;
			}
			HorseLapRunner result = null;
			float num = float.PositiveInfinity;
			foreach (HorseEffectModule horse in horses)
			{
				HorseLapRunner horseLapRunner = ((horse != null) ? horse.Runner : null);
				if (!(horseLapRunner == null) && horseLapRunner.isActiveAndEnabled && horseLapRunner.IsRunning && !horseLapRunner.HasFinished && !horseLapRunner.IsEliminated)
				{
					float racePosition = horseLapRunner.RacePosition;
					if (racePosition < num)
					{
						num = racePosition;
						result = horseLapRunner;
					}
				}
			}
			return result;
		}
	}
}
