using System;
using GGMLib.CoreLibrary;
using UnityEngine;

namespace HorseRace.Racing
{
	[CreateAssetMenu(fileName = "ExplosionOut", menuName = "SO/Horse Events/Explosion Out")]
	public class ExplosionEventSO : HorseEventSO
	{
		private sealed class ExplosionInstance : Instance
		{
			private readonly HorseEffectModule _owner;

			private readonly ExplosionEventSO _definition;

			public override bool IsInstant => true;

			public ExplosionInstance(HorseEffectModule owner, ExplosionEventSO definition)
			{
				_owner = owner;
				_definition = definition;
			}

			public override void Begin()
			{
				_definition.TryExplode(_owner.Runner);
			}

			public override void Tick(float deltaTime)
			{
			}

			public override void Dispose()
			{
			}
		}

		[SerializeField]
		private Vector3 _launchVelocity = new Vector3(0f, 12f, 8f);

		[SerializeField]
		private bool _randomizeHorizontalLaunch = true;

		[SerializeField]
		private Vector2 _horizontalLaunchSpeed = new Vector2(8f, 18f);

		[SerializeField]
		[Min(0f)]
		private float _sidewaysVelocity = 5f;

		[SerializeField]
		[Min(0f)]
		private float _inheritedSpeedFactor = 0.5f;

		[SerializeField]
		[Min(0f)]
		private float _explosionVelocity = 3f;

		[SerializeField]
		[Min(0.1f)]
		private float _explosionRadius = 4f;

		[SerializeField]
		[Min(0f)]
		[Tooltip("초기 공중 회전 속도(rad/s)입니다.")]
		private float _tumbleSpeed = 20f;

		[SerializeField]
		[Min(0f)]
		private float _limbSpin = 6f;

		[SerializeField]
		[Min(0f)]
		private float _tumbleAcceleration = 35f;

		[SerializeField]
		[Min(0f)]
		private float _tumbleDuration = 1.5f;

		[SerializeField]
		private FeedbackPlayer _feedbackPrefab;

		[SerializeField]
		[Min(0.1f)]
		private float _feedbackLifetime = 2f;

		public override HorseEventCategory Category => HorseEventCategory.ExternalEncounter;

		public override bool CanApply(HorseEffectModule owner)
		{
			HorseRagdollModule component = owner.GetComponent<HorseRagdollModule>();
			if (component != null && component.CanRagdoll)
			{
				return !component.IsRagdoll;
			}
			return false;
		}

		public override Instance CreateInstance(HorseEffectModule owner)
		{
			return new ExplosionInstance(owner, this);
		}

		public bool TryExplode(HorseLapRunner horse, bool allowStopped = false)
		{
			if (horse == null || !horse.isActiveAndEnabled || horse.HasFinished || horse.IsEliminated || (!horse.IsRunning && !allowStopped))
			{
				return false;
			}
			HorseRagdollModule component = horse.GetComponent<HorseRagdollModule>();
			if (component == null || !component.CanRagdoll || component.IsRagdoll)
			{
				return false;
			}
			Vector3 position = horse.transform.position + Vector3.up;
			Vector3 localVelocity = _launchVelocity;
			float num = Mathf.Max(0f, _inheritedSpeedFactor);
			if (_randomizeHorizontalLaunch)
			{
				float num2 = Mathf.Max(0f, Mathf.Min(_horizontalLaunchSpeed.x, _horizontalLaunchSpeed.y));
				float maxInclusive = Mathf.Max(num2, Mathf.Max(_horizontalLaunchSpeed.x, _horizontalLaunchSpeed.y));
				float f = RaceClock.Range(RaceClock.FlowStream, 0f, MathF.PI * 2f);
				float num3 = RaceClock.Range(RaceClock.FlowStream, num2, maxInclusive) + horse.CurrentMoveSpeed * num;
				Vector3 direction = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num3;
				localVelocity = horse.transform.InverseTransformDirection(direction);
				localVelocity.y = _launchVelocity.y;
				num = 0f;
			}
			else
			{
				localVelocity.x += RaceClock.Range(RaceClock.FlowStream, 0f - _sidewaysVelocity, _sidewaysVelocity);
			}
			if (!component.Launch(localVelocity, num, _explosionVelocity, _explosionRadius, _tumbleSpeed, _limbSpin, _tumbleAcceleration, _tumbleDuration, this, allowStopped))
			{
				return false;
			}
			if (_feedbackPrefab != null)
			{
				FeedbackPlayer feedbackPlayer = UnityEngine.Object.Instantiate(_feedbackPrefab, position, Quaternion.identity);
				feedbackPlayer.PlayAllFeedbacks();
				UnityEngine.Object.Destroy(feedbackPlayer.gameObject, _feedbackLifetime);
			}
			return true;
		}
	}
}
