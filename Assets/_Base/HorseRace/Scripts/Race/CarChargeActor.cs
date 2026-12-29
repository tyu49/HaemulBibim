using System;
using UnityEngine;

namespace HorseRace.Racing
{
	[DisallowMultipleComponent]
	[DefaultExecutionOrder(200)]
	public class CarChargeActor : MonoBehaviour
	{
		private enum Phase
		{
			Inactive,
			Pending,
			Approaching,
			Passing,
			Retained,
			Cancelled
		}

		private const int SpawnDistanceSteps = 4;

		private const int SpawnDirections = 24;

		[SerializeField]
		[Tooltip("차 모델을 넣는 컨테이너입니다. 임시 메시들을 실제 차량 모델로 교체하세요. 로컬 +Z가 전방입니다.")]
		private Transform _modelRoot;

		private HorseEffectModule _target;

		private RaceFlowController _race;

		private CarChargeEventSO _definition;

		private Camera _viewCamera;

		private Renderer[] _renderers;

		private bool[] _rendererStates;

		private float _spawnRadius;

		private float _modelCenterHeight;

		private Bounds _hitBounds;

		private Phase _phase;

		private Vector3 _previousTargetPosition;

		private Vector3 _direction;

		private float _speed;

		private float _age;

		private float _passingRemaining;

		public bool IsResolved
		{
			get
			{
				if (_phase != Phase.Pending)
				{
					return _phase != Phase.Approaching;
				}
				return false;
			}
		}

		private static readonly RaycastHit[] _sceneryHits = new RaycastHit[32];

		private void Awake()
		{
			Transform transform = ((_modelRoot != null) ? _modelRoot : base.transform);
			_renderers = transform.GetComponentsInChildren<Renderer>(includeInactive: true);
			_rendererStates = new bool[_renderers.Length];
			for (int i = 0; i < _renderers.Length; i++)
			{
				_rendererStates[i] = _renderers[i].enabled;
			}
			Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
			for (int j = 0; j < componentsInChildren.Length; j++)
			{
				componentsInChildren[j].enabled = false;
			}
			Rigidbody[] componentsInChildren2 = GetComponentsInChildren<Rigidbody>(includeInactive: true);
			foreach (Rigidbody obj in componentsInChildren2)
			{
				obj.collisionDetectionMode = CollisionDetectionMode.Discrete;
				obj.isKinematic = true;
				obj.detectCollisions = false;
			}
		}

		internal void Initialize(HorseEffectModule target, CarChargeEventSO definition, Camera viewCamera)
		{
			_target = target;
			_race = target.Runner.BoundRace;
			_definition = definition;
			_viewCamera = viewCamera;
			Bounds bounds = default;
			bool flag = false;
			for (int i = 0; i < _renderers.Length; i++)
			{
				if (_rendererStates[i] && _renderers[i].gameObject.activeInHierarchy)
				{
					if (flag)
					{
						bounds.Encapsulate(_renderers[i].bounds);
					}
					else
					{
						bounds = _renderers[i].bounds;
					}
					flag = true;
				}
				_renderers[i].enabled = false;
			}
			if (!flag)
			{
				bounds.center = transform.position;
			}
			_hitBounds = new Bounds(Quaternion.Inverse(transform.rotation) * (bounds.center - transform.position), bounds.size);
			bounds.Encapsulate(transform.position);
			Vector3 vector = bounds.center - transform.position;
			_modelCenterHeight = vector.y;
			_spawnRadius = bounds.extents.magnitude + Vector3.ProjectOnPlane(vector, Vector3.up).magnitude;
			_phase = Phase.Pending;
		}

		private void LateUpdate()
		{
			if (_phase != Phase.Pending)
			{
				return;
			}
			if (!HasValidTarget() || _viewCamera == null)
			{
				CancelIfApproaching();
				return;
			}
			Vector3 position = _target.Runner.MovementRoot.position;
			Vector3 vector = position + Vector3.up * _definition.GroundOffset;
			if (!TryFindVisibleSpawn(vector, out var spawn))
			{
				Debug.LogWarning("카메라에 보이는 차량 스폰 위치를 찾을 수 없어 돌진 이벤트를 취소했습니다.", this);
				CancelIfApproaching();
				return;
			}
			if (_race != null && !_race.TryRegisterCarChargeSpawn())
			{
				CancelIfApproaching();
				return;
			}
			_direction = vector - spawn;
			_direction.y = 0f;
			float magnitude = _direction.magnitude;
			_direction.Normalize();
			transform.SetPositionAndRotation(spawn, Quaternion.LookRotation(_direction, Vector3.up));
			_speed = Mathf.Max(_definition.ChargeSpeed, magnitude / Mathf.Max(0.25f, _definition.ApproachTimeout * 0.5f));
			_previousTargetPosition = position;
			_phase = Phase.Approaching;
			for (int i = 0; i < _renderers.Length; i++)
			{
				_renderers[i].enabled = _rendererStates[i];
			}
			_race?.PlaySound(_definition.SpawnSound);
		}

		// 어디서 나타나는지가 승부를 바꾸므로 실제 카메라 대신 모두에게 같은 16:9 시점으로 고른다.
		private bool TryFindVisibleSpawn(Vector3 center, out Vector3 spawn)
		{
			LeaderCameraController rig = _race.CameraController;
			Pose view = rig.GetRaceView();
			Matrix4x4 projection = Matrix4x4.Perspective(rig.RaceViewFieldOfView, 16f / 9f, _viewCamera.nearClipPlane, _viewCamera.farClipPlane);
			Plane[] planes = GeometryUtility.CalculateFrustumPlanes(projection * Matrix4x4.TRS(view.position, view.rotation, new Vector3(1f, 1f, -1f)).inverse);
			Vector3 forward = view.rotation * Vector3.forward;
			float num = Mathf.Atan2(forward.x, forward.z) * 57.29578f;
			float num2 = 15f;
			float num3 = num + RaceClock.Range(RaceClock.CarStream, 0f - num2, num2);
			for (int num4 = 4; num4 > 0; num4--)
			{
				float num5 = _definition.PreferredSpawnDistance * (float)num4 / 4f;
				for (int i = 0; i < 24; i++)
				{
					int num6 = ((i % 2 == 0) ? (-i / 2) : ((i + 1) / 2));
					float f = (num3 + (float)num6 * num2) * (MathF.PI / 180f);
					Vector3 vector = center + new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f)) * num5;
					Vector3 vector2 = vector + Vector3.up * _modelCenterHeight;
					if (IsInsideFrustum(planes, vector2) && !IsHiddenByScenery(view.position, vector2))
					{
						spawn = vector;
						return true;
					}
				}
			}
			spawn = default;
			return false;
		}

		// 말과 래그돌은 물리 갱신 시점에 따라 위치가 조금씩 다르므로 움직이지 않는 지형만 본다.
		private static bool IsHiddenByScenery(Vector3 from, Vector3 to)
		{
			Vector3 toTarget = to - from;
			int count = Physics.RaycastNonAlloc(from, toTarget.normalized, _sceneryHits, toTarget.magnitude, -5, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < count; i++)
			{
				Collider collider = _sceneryHits[i].collider;
				if (collider.attachedRigidbody == null && collider.GetComponentInParent<HorseLapRunner>() == null)
				{
					return true;
				}
			}
			return false;
		}

		private bool IsInsideFrustum(Plane[] planes, Vector3 center)
		{
			foreach (Plane plane in planes)
			{
				if (plane.GetDistanceToPoint(center) < _spawnRadius)
				{
					return false;
				}
			}
			return true;
		}

		private bool HasValidTarget()
		{
			if (_target != null && _target.isActiveAndEnabled && _target.Runner != null && _target.Runner.isActiveAndEnabled && _target.Runner.IsRunning && !_target.Runner.HasFinished && !_target.Runner.IsEliminated)
			{
				return !_target.HasActiveEvent<WingAscensionEventSO>();
			}
			return false;
		}

		private void Update()
		{
			float deltaTime = Time.deltaTime;
			if (deltaTime <= 0f || Time.timeScale == 0f)
			{
				return;
			}
			if (_phase == Phase.Passing)
			{
				Vector3 position = transform.position;
				Vector3 vector = position + _direction * (_speed * deltaTime);
				TryHitShark(position, vector, 1f);
				transform.position = vector;
				_passingRemaining -= deltaTime;
				if (_passingRemaining <= 0f)
				{
					UnityEngine.Object.Destroy(gameObject);
				}
			}
			else
			{
				if (_phase != Phase.Approaching)
				{
					return;
				}
				_age += deltaTime;
				if (!HasValidTarget() || _age >= _definition.ApproachTimeout)
				{
					CancelIfApproaching();
					return;
				}
				Vector3 position2 = _target.Runner.MovementRoot.position;
				Vector3 position3 = transform.position;
				Vector3 vector2 = position2 - position3;
				vector2.y = 0f;
				if (vector2.sqrMagnitude > 0.0001f)
				{
					_direction = vector2.normalized;
				}
				_speed = Mathf.Max(_speed, _target.Runner.CurrentMoveSpeed + _definition.SpeedAdvantage);
				Vector3 vector3 = position3 + _direction * (_speed * deltaTime);
				transform.rotation = Quaternion.LookRotation(_direction, Vector3.up);
				bool flag = SweptHit(position3 - _previousTargetPosition, vector3 - position2, _definition.HitRadius, out var fraction);
				TryHitShark(position3, vector3, flag ? fraction : 1f);
				if (flag)
				{
					transform.position = Vector3.Lerp(position3, vector3, fraction);
					_phase = Phase.Passing;
					_passingRemaining = _definition.PassThroughDuration;
					HorseLapRunner runner = _target.Runner;
					if (!_definition.Hit(_target, _direction, _viewCamera, transform))
					{
						_phase = Phase.Cancelled;
						UnityEngine.Object.Destroy(gameObject);
					}
					else if (runner.KeepEliminationSource)
					{
						_phase = Phase.Retained;
					}
					_target = null;
				}
				else
				{
					transform.position = vector3;
					_previousTargetPosition = position2;
				}
			}
		}

		private void TryHitShark(Vector3 start, Vector3 end, float maxFraction)
		{
			SharkChaseActor sharkChaseActor = ((_race != null) ? _race.ActiveShark : null);
			if (sharkChaseActor != null && sharkChaseActor.TryGetImpactContact(start, end, transform.rotation, _hitBounds, out var fraction) && fraction <= maxFraction)
			{
				_definition.HitShark(sharkChaseActor, _direction, _race);
			}
		}

		private static bool SweptHit(Vector3 relativeStart, Vector3 relativeEnd, float radius, out float fraction)
		{
			relativeStart.y = (relativeEnd.y = 0f);
			Vector3 vector = relativeEnd - relativeStart;
			fraction = ((vector.sqrMagnitude > 0.0001f) ? Mathf.Clamp01((0f - Vector3.Dot(relativeStart, vector)) / vector.sqrMagnitude) : 0f);
			return (relativeStart + vector * fraction).sqrMagnitude <= radius * radius;
		}

		public void CancelIfApproaching()
		{
			if (_phase != Phase.Passing && _phase != Phase.Retained && _phase != Phase.Cancelled)
			{
				_phase = Phase.Cancelled;
				gameObject.SetActive(value: false);
				UnityEngine.Object.Destroy(gameObject);
			}
		}
	}
}
