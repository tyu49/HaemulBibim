using HorseRace.Racing.CoreSystem;
using UnityEngine;

namespace HorseRace.Racing
{
	[CreateAssetMenu(fileName = "FartBoost", menuName = "SO/Horse Events/Fart Boost")]
	public sealed class FartBoostEventSO : HorseEventSO
	{
		private sealed class FartBoost : Instance
		{
			private readonly HorseEffectModule _owner;

			private readonly FartBoostEventSO _definition;

			private readonly float _intervalDecrease;

			private readonly float _minimumInterval;

			private readonly float _dashDuration;

			private readonly float _dashSpeedBonus;

			private ParticleSystem _puff;

			private float _nextInterval;

			private float _untilNextPuff;

			private float _dashRemaining;

			private bool _isFinished;

			public override bool IsFinished => _isFinished;

			public FartBoost(HorseEffectModule owner, FartBoostEventSO definition)
			{
				_owner = owner;
				_definition = definition;
				_nextInterval = Mathf.Max(0.1f, definition._interval);
				_minimumInterval = Mathf.Clamp(definition._minimumInterval, 0.1f, _nextInterval);
				_intervalDecrease = Mathf.Max(0f, definition._intervalDecrease);
				_dashDuration = Mathf.Max(0.01f, definition._dashDuration);
				_dashSpeedBonus = Mathf.Max(0f, definition._dashSpeedBonus);
			}

			public override void Begin()
			{
				if (_definition._puffPrefab != null)
				{
					CreatePuff();
				}
				_owner.Runner.LapCompleted += OnLapCompleted;
				PuffAndDash();
			}

			public override void Tick(float deltaTime)
			{
				if (_isFinished || deltaTime <= 0f)
				{
					return;
				}
				if (_dashRemaining > 0f)
				{
					_dashRemaining -= deltaTime;
					if (_dashRemaining <= 0f)
					{
						_owner.Stats.RemoveSpeedBonus(this);
					}
				}
				_untilNextPuff -= deltaTime;
				if (_untilNextPuff <= 0f)
				{
					PuffAndDash();
				}
			}

			private void CreatePuff()
			{
				_puff = Object.Instantiate(_definition._puffPrefab, _owner.RearAnchor, worldPositionStays: false);
				_puff.name = "Fart Puff";
				_puff.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
				_puff.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
				ParticleSystem.MainModule main = _puff.main;
				main.loop = false;
				main.playOnAwake = false;
				main.stopAction = ParticleSystemStopAction.None;
				main.simulationSpace = ParticleSystemSimulationSpace.World;
				main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 0.9f);
				main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3f);
				main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
				main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.48f, 0.64f, 0.15f), new Color(0.78f, 0.88f, 0.31f));
				ParticleSystem.ShapeModule shape = _puff.shape;
				shape.enabled = true;
				shape.shapeType = ParticleSystemShapeType.Cone;
				shape.position = Vector3.zero;
				shape.rotation = new Vector3(-12f, 180f, 0f);
				shape.angle = 28f;
				shape.radius = 0.24f;
				_puff.gameObject.SetActive(value: true);
			}

			private void PuffAndDash()
			{
				_untilNextPuff = _nextInterval;
				_nextInterval = Mathf.Max(_minimumInterval, _nextInterval - _intervalDecrease);
				_dashRemaining = _dashDuration;
				_owner.Stats.SetSpeedBonus(this, _dashSpeedBonus);
				if (_puff != null)
				{
					_puff.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
					_puff.Play(withChildren: true);
				}
				_owner.Runner.BoundRace?.PlaySound(_definition._puffSound);
			}

			private void OnLapCompleted(HorseLapRunner runner)
			{
				Dispose();
			}

			public override void Dispose()
			{
				if (_isFinished)
				{
					return;
				}
				_isFinished = true;
				if (_owner != null)
				{
					if (_owner.Runner != null)
					{
						_owner.Runner.LapCompleted -= OnLapCompleted;
					}
					if (_owner.Stats != null)
					{
						_owner.Stats.RemoveSpeedBonus(this);
					}
				}
				if (_puff != null)
				{
					_puff.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
					Object.Destroy(_puff.gameObject);
				}
			}
		}

		[SerializeField]
		[Min(0.1f)]
		[Tooltip("첫 방귀를 뀐 뒤 다음 방귀까지의 간격입니다.")]
		private float _interval = 3f;

		[SerializeField]
		[Min(0f)]
		[Tooltip("방귀를 한 번 뀔 때마다 줄어드는 간격(초)입니다.")]
		private float _intervalDecrease = 0.35f;

		[SerializeField]
		[Min(0.1f)]
		private float _minimumInterval = 0.9f;

		[SerializeField]
		[Min(0.01f)]
		private float _dashDuration = 0.35f;

		[SerializeField]
		[Min(0f)]
		private float _dashSpeedBonus = 12f;

		[SerializeField]
		private ParticleSystem _puffPrefab;

		[SerializeField]
		private SoundClipSO _puffSound;

		public override HorseEventCategory Category => HorseEventCategory.DirectEffect;

		public override Instance CreateInstance(HorseEffectModule owner)
		{
			return new FartBoost(owner, this);
		}
	}
}
