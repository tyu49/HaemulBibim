using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorseRace.Racing
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(HorseLapRunner))]
	public class HorseRagdollModule : MonoBehaviour
	{
		[Serializable]
		public struct BoneBinding
		{
			public Transform bone;

			public Transform end;

			[Min(0.01f)]
			public float radius;

			[Min(0.01f)]
			public float mass;
		}

		private struct BonePose
		{
			public Transform bone;

			public Vector3 position;

			public Quaternion rotation;

			public Vector3 scale;
		}

		[SerializeField]
		[Tooltip("첫 번째 뼈는 몸통과 꼬리가 함께 따라갈 공통 루트로 지정하세요. 현재 말 모델은 hipsMain입니다.")]
		private BoneBinding[] _bones;

		private HorseLapRunner _runner;

		private Animator _animator;

		private readonly List<Rigidbody> _bodies = new List<Rigidbody>();

		private readonly List<CapsuleCollider> _colliders = new List<CapsuleCollider>();

		private readonly List<CharacterJoint> _joints = new List<CharacterJoint>();

		private readonly List<HorseReplicaRagdoll> _replicas = new List<HorseReplicaRagdoll>();

		private Collider[] _rootColliders;

		private bool[] _rootColliderStates;

		private SkinnedMeshRenderer[] _renderers;

		private bool[] _rendererStates;

		private BonePose[] _poses;

		private Vector3? _scaleBeforeStretchRagdoll;

		private bool _animatorWasEnabled;

		private float _tumbleRemaining;

		private float _tumbleAcceleration;

		private float _tumbleDirectionTimer;

		private Vector3 _tumbleTorque;

		private readonly RaycastHit[] _groundHits = new RaycastHit[32];

		public bool IsRagdoll { get; private set; }

		public bool CanRagdoll => _bodies.Count > 1;

		internal event Action<HorseLapRunner, Transform> RagdollStarted;

		private void Awake()
		{
			_runner = GetComponent<HorseLapRunner>();
			_animator = GetComponent<Animator>();
			_rootColliders = GetComponents<Collider>();
			_rootColliderStates = new bool[_rootColliders.Length];
			_renderers = GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
			_rendererStates = new bool[_renderers.Length];
			BuildRagdoll();
		}

		private void OnEnable()
		{
			_runner.LapStarting += OnLapStarting;
		}

		private void BuildRagdoll()
		{
			RagdollPhysics.Build(transform, _bones, _bodies, _colliders, _joints);
		}

		public bool Launch(Vector3 localVelocity, float inheritedSpeedFactor, float explosionVelocity, float explosionRadius, float tumbleSpeed = 20f, float limbSpin = 6f, float tumbleAcceleration = 35f, float tumbleDuration = 1.5f, HorseEventSO eliminationCause = null, bool allowStopped = false, Transform eliminationSource = null)
		{
			if (!CanRagdoll || IsRagdoll || _runner.HasFinished || _runner.IsEliminated || (!_runner.IsRunning && !allowStopped))
			{
				return false;
			}
			Vector3 velocity = _runner.MovementRoot.forward * (_runner.CurrentMoveSpeed * inheritedSpeedFactor) + transform.TransformDirection(localVelocity);
			Vector3 center = transform.position + Vector3.up * 0.5f;
			Vector3? vector = ((TryGetComponent<HorseLengthModule>(out var component) && component.HasLengthEffect && component.LengthMultiplier > 1f) ? new Vector3?(component.LengthenedScale) : ((Vector3?)null));
			CachePose();
			PrepareReplicaRagdolls();
			_runner.Eliminate(eliminationCause, allowStopped, eliminationSource);
			if (!_runner.IsEliminated)
			{
				RemoveReplicaRagdolls();
				return false;
			}
			if (vector.HasValue)
			{
				_scaleBeforeStretchRagdoll = transform.localScale;
			}
			_animatorWasEnabled = _animator.enabled;
			_animator.enabled = false;
			if (vector.HasValue)
			{
				transform.localScale = vector.Value;
			}
			IsRagdoll = true;
			for (int i = 0; i < _rootColliders.Length; i++)
			{
				_rootColliderStates[i] = _rootColliders[i].enabled;
				_rootColliders[i].enabled = false;
			}
			for (int j = 0; j < _renderers.Length; j++)
			{
				_rendererStates[j] = _renderers[j].updateWhenOffscreen;
				_renderers[j].updateWhenOffscreen = true;
			}
			Physics.SyncTransforms();
			RagdollPhysics.Launch(_bodies, _colliders, _joints, velocity, center, explosionVelocity, explosionRadius, tumbleSpeed, limbSpin);
			foreach (HorseReplicaRagdoll replica in _replicas)
			{
				Vector3 center2 = replica.Root.transform.position + Vector3.up * 0.5f;
				RagdollPhysics.Launch(replica.Bodies, replica.Colliders, replica.Joints, velocity, center2, explosionVelocity, explosionRadius, tumbleSpeed, limbSpin);
			}
			_tumbleRemaining = Mathf.Max(0f, tumbleDuration);
			_tumbleAcceleration = Mathf.Max(0f, tumbleAcceleration);
			_tumbleDirectionTimer = 0f;
			RagdollStarted?.Invoke(_runner, _bodies[0].transform);
			return true;
		}

		private void PrepareReplicaRagdolls()
		{
			HorseReplicaChain replicaChain = _runner.ReplicaChain;
			if (replicaChain == null)
			{
				return;
			}
			int drawnCopies = replicaChain.GetDrawnCopies(out var step);
			if (drawnCopies == 0)
			{
				return;
			}
			BoneBinding[] array = new BoneBinding[_bones.Length];
			for (int i = 1; i <= drawnCopies; i++)
			{
				HorseReplicaRagdoll horseReplicaRagdoll = new HorseReplicaRagdoll(transform, step * i, _renderers);
				_replicas.Add(horseReplicaRagdoll);
				for (int j = 0; j < _bones.Length; j++)
				{
					BoneBinding boneBinding = _bones[j];
					boneBinding.bone = horseReplicaRagdoll.CopyTransform(boneBinding.bone);
					array[j] = boneBinding;
				}
				RagdollPhysics.Build(horseReplicaRagdoll.Root.transform, array, horseReplicaRagdoll.Bodies, horseReplicaRagdoll.Colliders, horseReplicaRagdoll.Joints, _colliders);
			}
		}

		private void FixedUpdate()
		{
			if (!IsRagdoll || _tumbleRemaining <= 0f)
			{
				return;
			}
			RagdollPhysics.GetMassCenter(_bodies, out var averageVelocity);
			if (averageVelocity.y <= 0f && IsTouchingGround())
			{
				_tumbleRemaining = 0f;
				return;
			}
			_tumbleRemaining = Mathf.Max(0f, _tumbleRemaining - Time.fixedDeltaTime);
			_tumbleDirectionTimer -= Time.fixedDeltaTime;
			if (_tumbleDirectionTimer <= 0f)
			{
				_tumbleTorque = RagdollPhysics.RandomTumbleAxis() * _tumbleAcceleration;
				_tumbleDirectionTimer = UnityEngine.Random.Range(0.15f, 0.3f);
			}
			foreach (Rigidbody body in _bodies)
			{
				body.AddTorque(_tumbleTorque, ForceMode.Acceleration);
			}
		}

		private bool IsTouchingGround()
		{
			Bounds bounds = _colliders[0].bounds;
			for (int i = 1; i < _colliders.Count; i++)
			{
				bounds.Encapsulate(_colliders[i].bounds);
			}
			int num = Physics.RaycastNonAlloc(bounds.center, Vector3.down, _groundHits, bounds.extents.y + 0.1f, -1, QueryTriggerInteraction.Ignore);
			for (int j = 0; j < num; j++)
			{
				if (!_groundHits[j].transform.IsChildOf(transform) && _groundHits[j].normal.y > 0.25f)
				{
					return true;
				}
			}
			return false;
		}

		private void CachePose()
		{
			Transform[] componentsInChildren = GetComponentsInChildren<Transform>(includeInactive: true);
			_poses = new BonePose[componentsInChildren.Length];
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				_poses[i] = new BonePose
				{
					bone = componentsInChildren[i],
					position = componentsInChildren[i].localPosition,
					rotation = componentsInChildren[i].localRotation,
					scale = componentsInChildren[i].localScale
				};
			}
		}

		public void ResetRagdoll()
		{
			RemoveReplicaRagdolls();
			_tumbleRemaining = 0f;
			_tumbleTorque = Vector3.zero;
			if (!IsRagdoll)
			{
				return;
			}
			foreach (Rigidbody body in _bodies)
			{
				body.linearVelocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
				body.maxAngularVelocity = 15f;
				body.angularDamping = 0.15f;
				body.collisionDetectionMode = CollisionDetectionMode.Discrete;
				body.interpolation = RigidbodyInterpolation.None;
				body.isKinematic = true;
				body.detectCollisions = false;
			}
			foreach (CapsuleCollider collider in _colliders)
			{
				collider.enabled = false;
			}
			BonePose[] poses = _poses;
			for (int i = 0; i < poses.Length; i++)
			{
				BonePose bonePose = poses[i];
				if (!(bonePose.bone == null) && !(bonePose.bone == transform))
				{
					bonePose.bone.localPosition = bonePose.position;
					bonePose.bone.localRotation = bonePose.rotation;
					bonePose.bone.localScale = bonePose.scale;
				}
			}
			if (_scaleBeforeStretchRagdoll.HasValue)
			{
				transform.localScale = _scaleBeforeStretchRagdoll.Value;
				_scaleBeforeStretchRagdoll = null;
			}
			for (int j = 0; j < _rootColliders.Length; j++)
			{
				_rootColliders[j].enabled = _rootColliderStates[j];
			}
			for (int k = 0; k < _renderers.Length; k++)
			{
				_renderers[k].updateWhenOffscreen = _rendererStates[k];
			}
			Physics.SyncTransforms();
			IsRagdoll = false;
			_animator.enabled = _animatorWasEnabled;
			if (_animator.isActiveAndEnabled)
			{
				_animator.Rebind();
				_animator.Update(0f);
			}
		}

		private void OnLapStarting(HorseLapRunner runner)
		{
			ResetRagdoll();
		}

		private void OnDestroy()
		{
			RemoveReplicaRagdolls();
		}

		private void RemoveReplicaRagdolls()
		{
			foreach (HorseReplicaRagdoll replica in _replicas)
			{
				if (!(replica.Root == null))
				{
					replica.Root.SetActive(value: false);
					UnityEngine.Object.Destroy(replica.Root);
				}
			}
			_replicas.Clear();
		}

		private void OnDisable()
		{
			_tumbleRemaining = 0f;
			if (_runner != null)
			{
				_runner.LapStarting -= OnLapStarting;
			}
		}
	}
}
