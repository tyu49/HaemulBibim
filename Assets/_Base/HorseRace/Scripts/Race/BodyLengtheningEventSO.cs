using HorseRace.Racing.CoreSystem;
using UnityEngine;

namespace HorseRace.Racing
{
	[CreateAssetMenu(fileName = "BodyLengthening", menuName = "SO/Horse Events/Body Lengthening")]
	public class BodyLengtheningEventSO : HorseEventSO
	{
		private sealed class LengthInstance : Instance
		{
			private readonly HorseLengthModule _length;

			private readonly HorseLapRunner _runner;

			private readonly float _interval;

			private readonly float _perTick;

			private readonly float _maximum;

			private readonly SoundClipSO _stretchSound;

			private float _elapsed;

			private int _tickCount;

			private float _multiplier = 1f;

			public override bool IsFinished
			{
				get
				{
					if (!(_length == null))
					{
						return !_length.IsOwnedBy(this);
					}
					return true;
				}
			}

			public LengthInstance(HorseEffectModule owner, BodyLengtheningEventSO definition)
			{
				_length = owner.GetComponent<HorseLengthModule>();
				_runner = owner.Runner;
				_interval = Mathf.Max(0.01f, definition._tickInterval);
				_perTick = Mathf.Max(0f, definition._lengthMultiplierPerTick);
				_maximum = Mathf.Max(1f, definition._maxLengthMultiplier);
				_stretchSound = definition._stretchSound;
			}

			public override void Begin()
			{
				if (_length != null)
				{
					_length.TryBegin(this);
				}
			}

			public override void Tick(float deltaTime)
			{
				if (IsFinished || _multiplier >= _maximum)
				{
					return;
				}
				_elapsed += deltaTime;
				int num = Mathf.FloorToInt(_elapsed / _interval);
				if (num > 0)
				{
					_elapsed -= (float)num * _interval;
					_tickCount += num;
					float multiplier = _multiplier;
					_multiplier = Mathf.Min(_maximum, 1f + (float)_tickCount * _perTick);
					_length.SetLengthMultiplier(this, _multiplier);
					if (multiplier <= 1f && _multiplier > 1f)
					{
						_runner.BoundRace?.PlaySound(_stretchSound);
					}
				}
			}

			public override void Dispose()
			{
				if (_length != null)
				{
					_length.End(this);
				}
			}
		}

		[SerializeField]
		[Min(0.01f)]
		private float _tickInterval = 0.1f;

		[SerializeField]
		[Min(0f)]
		private float _lengthMultiplierPerTick = 0.01f;

		[SerializeField]
		[Min(1f)]
		private float _maxLengthMultiplier = 3f;

		[SerializeField]
		private SoundClipSO _stretchSound;

		public override HorseEventCategory Category => HorseEventCategory.DirectEffect;

		public override bool CanApply(HorseEffectModule owner)
		{
			HorseLengthModule component = owner.GetComponent<HorseLengthModule>();
			if (component != null && component.isActiveAndEnabled)
			{
				return !component.HasLengthEffect;
			}
			return false;
		}

		public override Instance CreateInstance(HorseEffectModule owner)
		{
			return new LengthInstance(owner, this);
		}
	}
}
