using System.Collections;
using PrimeTween;
using GGMLib.EventSystem;
using HorseRace.Racing.CoreSystem;
using UnityEngine;

namespace HorseRace.Racing
{
	[CreateAssetMenu(fileName = "WingAscension", menuName = "SO/Horse Events/Wing Ascension")]
	public sealed class WingAscensionEventSO : HorseEventSO
	{
		private sealed class Ascension : Instance
		{
			private const float PlaneApproachDistance = 300f;

			private const float PlaneExitTime = 0.7f;

			private const float PlaneSpeed = 150f;

			private const float PlaneLength = 3f;

			private const float ImpactUpSpeed = 20f;

			private const float ImpactTumbleSpeed = 9f;

			private const float ImpactLimbSpin = 2.5f;

			private readonly HorseEffectModule _owner;

			private readonly WingAscensionEventSO _definition;

			private readonly HorseRagdollModule _ragdoll;

			private readonly GameEventChannelSO _soundChannel;

			private AscensionWings _wings;

			private Coroutine _flyby;

			private GameObject _plane;

			private float _elapsed;

			private float _startHeight;

			private float _fallHeight;

			private float _initialClimbSpeed;

			private float _climbAcceleration;

			public Ascension(HorseEffectModule owner, WingAscensionEventSO definition)
			{
				_owner = owner;
				_definition = definition;
				_ragdoll = owner.GetComponent<HorseRagdollModule>();
				_soundChannel = definition._soundChannel;
			}

			public override void Begin()
			{
				HorseLapRunner runner = _owner.Runner;
				_startHeight = runner.MovementRoot.position.y;
				_fallHeight = Mathf.Max(0.1f, _definition._fallHeight);
				_initialClimbSpeed = Mathf.Max(0.1f, _definition._initialClimbSpeed);
				_climbAcceleration = Mathf.Max(0f, _definition._climbAcceleration);
				runner.SetFinishContactBlocked(blocked: true);
				_wings = new AscensionWings(runner.MovementRoot, _definition._wingOffset, _definition._wingMaterial);
				_flyby = _owner.StartCoroutine(PlaneFlyby());
				if (_soundChannel != null && _definition._loopSound != null)
				{
					_soundChannel.RaiseEvent(new PlaySoundEvent(_definition._loopSound, this));
				}
			}

			public override void Tick(float deltaTime)
			{
				_elapsed += deltaTime;
				_owner.Stats.SetSpeedBonus(this, _elapsed * Mathf.Max(0f, _definition._forwardAcceleration));
				float a = _initialClimbSpeed * _elapsed + 0.5f * _climbAcceleration * _elapsed * _elapsed;
				Transform movementRoot = _owner.Runner.MovementRoot;
				Vector3 position = movementRoot.position;
				position.y = _startHeight + Mathf.Min(a, _fallHeight);
				movementRoot.position = position;
				_wings.Flap(_elapsed);
			}

			private IEnumerator PlaneFlyby()
			{
				float impactTime = 2f * _fallHeight / (_initialClimbSpeed + Mathf.Sqrt(_initialClimbSpeed * _initialClimbSpeed + 2f * _climbAcceleration * _fallHeight));
				float approachTime = 2f;
				yield return new WaitUntil(() => _elapsed >= impactTime - approachTime);
				float approachStartedAt = _elapsed;
				HorseLapRunner runner = _owner.Runner;
				RaceFlowController race = runner.BoundRace;
				Transform horse = runner.MovementRoot;
				// 실제 카메라는 컴퓨터마다 다르게 돌아가 있을 수 있어 정해진 시점에서 날아온다.
				Vector3 vector = ((race != null && race.CameraController != null) ? Vector3.ProjectOnPlane(race.CameraController.GetRaceView().rotation * Vector3.forward, Vector3.up) : Vector3.zero);
				Vector3 direction = ((vector.sqrMagnitude > 0.0001f) ? (-vector.normalized) : Vector3.ProjectOnPlane(horse.right, Vector3.up).normalized);
				_plane = CreatePlane();
				Transform plane = _plane.transform;
				Bounds hitBounds = GetPlaneBounds(_plane);
				float noseOffset = hitBounds.max.z;
				plane.rotation = Quaternion.LookRotation(direction);
				race?.PlaySound(_definition._spawnSound);
				Vector3? previousPosition = null;
				while (true)
				{
					float t = Mathf.InverseLerp(impactTime, approachStartedAt, _elapsed);
					float num = Mathf.Lerp(noseOffset + 0.2f, 300f, t);
					Vector3 position = horse.position;
					position.y = _startHeight + _fallHeight + 1.15f;
					Vector3 vector2 = position - direction * num;
					if (TryHitShark(race, plane, hitBounds, previousPosition ?? vector2, vector2, direction))
					{
						yield break;
					}
					plane.position = vector2;
					previousPosition = vector2;
					if (_elapsed >= impactTime)
					{
						break;
					}
					yield return null;
				}
				GameObject plane2 = _plane;
				_plane = null;
				_flyby = null;
				bool flag = runner.IsRaceLeader();
				Vector3 direction2 = direction * 150f + Vector3.up * 20f;
				bool num2 = _ragdoll != null && _ragdoll.Launch(_ragdoll.transform.InverseTransformDirection(direction2), 0.6f, 0f, 1f, 9f, 2.5f, 35f, 0f, _definition, allowStopped: false, plane);
				if (!num2)
				{
					runner.Eliminate(_definition, allowStopped: false, plane);
				}
				if (num2 || runner.EliminationCause == _definition)
				{
					race?.PlaySound(_definition._hitSound);
				}
				if (!runner.KeepEliminationSource)
				{
					Depart(plane2, race, hitBounds, direction);
				}
				if (num2 & flag)
				{
					RaceCameraFeedbackManager.PlayImpact(Camera.main);
				}
			}

			private void Depart(GameObject departingPlane, RaceFlowController race, Bounds hitBounds, Vector3 direction)
			{
				Transform plane = departingPlane.transform;
				Vector3 previousPosition = plane.position;
				bool hitShark = false;
				Tween.Position(plane, previousPosition + direction * 105f, 0.7f, Ease.Linear).OnUpdate(plane, (target, departure) =>
				{
					Vector3 position = target.position;
					hitShark = TryHitShark(race, target, hitBounds, previousPosition, position, direction);
					if (hitShark)
					{
						departure.Stop();
					}
					previousPosition = position;
				}).OnComplete(departingPlane, Object.Destroy);
			}

			private bool TryHitShark(RaceFlowController race, Transform plane, Bounds hitBounds, Vector3 start, Vector3 end, Vector3 direction)
			{
				SharkChaseActor sharkChaseActor = ((race != null && race.State == RaceFlowController.RaceState.Racing) ? race.ActiveShark : null);
				if (sharkChaseActor == null || !sharkChaseActor.TryGetImpactContact(start, end, plane.rotation, hitBounds, out var fraction))
				{
					return false;
				}
				plane.position = Vector3.Lerp(start, end, fraction);
				sharkChaseActor.LaunchRagdoll(direction * 150f + Vector3.up * 20f, 9f, 2.5f);
				race.PlaySound(_definition._hitSound);
				_plane = null;
				_flyby = null;
				string noWinnerMessage = _definition.NoWinnerMessage;
				race.FinishWithEncounterWinner(plane, string.IsNullOrWhiteSpace(noWinnerMessage) ? "비행기 승리!" : noWinnerMessage, HorseRaceBet.Plane);
				return true;
			}

			private GameObject CreatePlane()
			{
				GameObject gameObject;
				if (_definition._planePrefab != null)
				{
					gameObject = Object.Instantiate(_definition._planePrefab, Vector3.zero, Quaternion.identity);
				}
				else
				{
					gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
					gameObject.name = "Ascension Plane (Placeholder)";
					gameObject.transform.localScale = new Vector3(1.6f, 1.3f, 3f);
				}
				Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].enabled = false;
				}
				Rigidbody[] componentsInChildren2 = gameObject.GetComponentsInChildren<Rigidbody>(includeInactive: true);
				foreach (Rigidbody obj in componentsInChildren2)
				{
					obj.collisionDetectionMode = CollisionDetectionMode.Discrete;
					obj.isKinematic = true;
					obj.detectCollisions = false;
				}
				return gameObject;
			}

			private static Bounds GetPlaneBounds(GameObject plane)
			{
				Bounds bounds = default;
				bool flag = false;
				Renderer[] componentsInChildren = plane.GetComponentsInChildren<Renderer>();
				foreach (Renderer renderer in componentsInChildren)
				{
					if (renderer.enabled && (renderer is MeshRenderer || renderer is SkinnedMeshRenderer))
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
					return default;
				}
				return new Bounds(bounds.center - plane.transform.position, bounds.size);
			}

			public override void Dispose()
			{
				if (_soundChannel != null)
				{
					_soundChannel.RaiseEvent(new StopLoopSoundEvent(this));
				}
				if (_flyby != null && _owner != null)
				{
					_owner.StopCoroutine(_flyby);
				}
				_flyby = null;
				if (_plane != null)
				{
					Object.Destroy(_plane);
				}
				_wings?.Dispose();
				if (!(_owner == null))
				{
					if (_owner.Stats != null)
					{
						_owner.Stats.RemoveSpeedBonus(this);
					}
					if (_owner.Runner != null)
					{
						_owner.Runner.SetFinishContactBlocked(blocked: false);
					}
				}
			}
		}

		[SerializeField]
		private Material _wingMaterial;

		[SerializeField]
		private Vector3 _wingOffset = new Vector3(0f, 1.65f, 0.15f);

		[SerializeField]
		[Min(0f)]
		private float _forwardAcceleration = 4f;

		[SerializeField]
		[Min(0.1f)]
		private float _initialClimbSpeed = 1f;

		[SerializeField]
		[Min(0f)]
		private float _climbAcceleration = 3.5f;

		[SerializeField]
		[Min(0.1f)]
		private float _fallHeight = 16f;

		[SerializeField]
		[Tooltip("비행기 프리팹의 로컬 +Z가 기수 방향입니다. 비워두면 임시 큐브를 사용합니다.")]
		private GameObject _planePrefab;

		[SerializeField]
		private SoundClipSO _spawnSound;

		[SerializeField]
		private SoundClipSO _hitSound;

		[SerializeField]
		private GameEventChannelSO _soundChannel;

		[SerializeField]
		private SoundClipSO _loopSound;

		public override HorseEventCategory Category => HorseEventCategory.DirectEffect;

		public override bool CanApply(HorseEffectModule owner)
		{
			if (_wingMaterial != null && owner.TryGetComponent<HorseRagdollModule>(out var component) && component.CanRagdoll)
			{
				return !component.IsRagdoll;
			}
			return false;
		}

		public override Instance CreateInstance(HorseEffectModule owner)
		{
			return new Ascension(owner, this);
		}
	}
}
