using HorseRace.Racing.CoreSystem;
using UnityEngine;
using UnityEngine.Serialization;

namespace HorseRace.Racing
{
	[CreateAssetMenu(fileName = "CarCharge", menuName = "SO/Horse Events/Car Charge")]
	public class CarChargeEventSO : HorseEventSO
	{
		private sealed class ChargeInstance : Instance
		{
			private readonly HorseEffectModule _owner;

			private readonly CarChargeEventSO _definition;

			private CarChargeActor _vehicle;

			public override bool IsFinished
			{
				get
				{
					if (!(_vehicle == null))
					{
						return _vehicle.IsResolved;
					}
					return true;
				}
			}

			public ChargeInstance(HorseEffectModule owner, CarChargeEventSO definition)
			{
				_owner = owner;
				_definition = definition;
			}

			public override void Begin()
			{
				if (!(_definition._vehiclePrefab == null))
				{
					_vehicle = Object.Instantiate(_definition._vehiclePrefab);
					_vehicle.Initialize(_owner, _definition, Camera.main);
				}
			}

			public override void Tick(float deltaTime)
			{
			}

			public override void Dispose()
			{
				if (_vehicle != null)
				{
					_vehicle.CancelIfApproaching();
				}
				_vehicle = null;
			}
		}

		[SerializeField]
		private CarChargeActor _vehiclePrefab;

		[SerializeField]
		private SoundClipSO _spawnSound;

		[SerializeField]
		private SoundClipSO _hitSound;

		[SerializeField]
		[Min(1f)]
		private float _chargeSpeed = 100f;

		[SerializeField]
		[Min(1f)]
		private float _speedAdvantage = 35f;

		[FormerlySerializedAs("_minimumSpawnDistance")]
		[SerializeField]
		[Min(1f)]
		[Tooltip("대상 말에서 차량이 나타날 거리입니다. 카메라에 들어오는 자리가 없으면 더 가까운 위치를 찾습니다.")]
		private float _preferredSpawnDistance = 120f;

		[SerializeField]
		private float _groundOffset = -0.3f;

		[SerializeField]
		[Min(0.1f)]
		private float _hitRadius = 2.5f;

		[SerializeField]
		[Min(0.1f)]
		private float _approachTimeout = 6f;

		[SerializeField]
		[Min(0.1f)]
		private float _passThroughDuration = 1.25f;

		[SerializeField]
		[Min(0f)]
		private float _impactForwardSpeed = 25f;

		[SerializeField]
		[Min(0f)]
		private float _impactUpSpeed = 10f;

		[SerializeField]
		[Min(0f)]
		private float _tumbleSpeed = 20f;

		[SerializeField]
		[Min(0f)]
		private float _limbSpin = 30f;

		[SerializeField]
		[Min(0f)]
		private float _tumbleAcceleration = 35f;

		[SerializeField]
		[Min(0f)]
		private float _tumbleDuration = 1.5f;

		[SerializeField]
		[Min(0f)]
		private float _hitStopDuration = 0.5f;

		[SerializeField]
		[Min(0f)]
		private float _cameraShakeDuration = 0.5f;

		[SerializeField]
		[Min(0f)]
		private float _cameraShakeDegrees = 3f;

		public override HorseEventCategory Category => HorseEventCategory.ExternalEncounter;

		internal SoundClipSO SpawnSound => _spawnSound;

		internal float ChargeSpeed => Mathf.Max(1f, _chargeSpeed);

		internal float SpeedAdvantage => Mathf.Max(1f, _speedAdvantage);

		internal float PreferredSpawnDistance => Mathf.Max(1f, _preferredSpawnDistance);

		internal float GroundOffset => _groundOffset;

		internal float HitRadius => Mathf.Max(0.1f, _hitRadius);

		internal float ApproachTimeout => Mathf.Max(0.1f, _approachTimeout);

		internal float PassThroughDuration => Mathf.Max(0.1f, _passThroughDuration);

		internal override float GetTargetWeightMultiplier(HorseEffectModule target)
		{
			if (!target.HasActiveEvent<FireAccelerationEventSO>())
			{
				return 1f;
			}
			return 8f;
		}

		public override bool CanApply(HorseEffectModule owner)
		{
			RaceFlowController boundRace = owner.Runner.BoundRace;
			if (boundRace != null && !boundRace.CanSpawnCarCharge)
			{
				return false;
			}
			HorseRagdollModule component = owner.GetComponent<HorseRagdollModule>();
			if (_vehiclePrefab != null && Camera.main != null && component != null && component.CanRagdoll && !component.IsRagdoll)
			{
				return !owner.HasActiveEvent<WingAscensionEventSO>();
			}
			return false;
		}

		internal bool Hit(HorseEffectModule target, Vector3 direction, Camera viewCamera, Transform vehicle)
		{
			bool flag = target.Runner.IsRaceLeader();
			HorseRagdollModule component = target.GetComponent<HorseRagdollModule>();
			Vector3 impactVelocity = GetImpactVelocity(direction);
			if (component == null || !component.Launch(target.transform.InverseTransformDirection(impactVelocity), 0f, 0f, 1f, _tumbleSpeed, _limbSpin, _tumbleAcceleration, _tumbleDuration, this, allowStopped: false, vehicle))
			{
				return false;
			}
			target.Runner.BoundRace?.PlaySound(_hitSound);
			if (flag)
			{
				RaceCameraFeedbackManager.PlayImpact(viewCamera, _hitStopDuration, _cameraShakeDuration, _cameraShakeDegrees);
			}
			return true;
		}

		internal void HitShark(SharkChaseActor shark, Vector3 direction, RaceFlowController race)
		{
			shark.LaunchRagdoll(GetImpactVelocity(direction), _tumbleSpeed, _limbSpin);
			race.PlaySound(_hitSound);
		}

		private Vector3 GetImpactVelocity(Vector3 direction)
		{
			return direction * Mathf.Max(0f, _impactForwardSpeed) + Vector3.up * Mathf.Max(0f, _impactUpSpeed);
		}

		public override Instance CreateInstance(HorseEffectModule owner)
		{
			return new ChargeInstance(owner, this);
		}
	}
}
