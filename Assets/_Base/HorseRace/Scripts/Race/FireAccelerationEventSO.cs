using GGMLib.CoreLibrary;
using GGMLib.EventSystem;
using HorseRace.Racing.CoreSystem;
using UnityEngine;

namespace HorseRace.Racing
{
	[CreateAssetMenu(fileName = "FireAcceleration", menuName = "SO/Horse Events/Fire Acceleration")]
	public class FireAccelerationEventSO : HorseEventSO
	{
		private sealed class FireInstance : Instance
		{
			private readonly HorseEffectModule _owner;

			private readonly float _interval;

			private readonly float _speedPerTick;

			private readonly FeedbackPlayer _prefab;

			private readonly GameEventChannelSO _soundChannel;

			private readonly SoundClipSO _loopSound;

			private FeedbackPlayer _feedback;

			private float _elapsed;

			private float _bonus;

			public FireInstance(HorseEffectModule owner, FireAccelerationEventSO definition)
			{
				_owner = owner;
				_interval = Mathf.Max(0.01f, definition._tickInterval);
				_speedPerTick = Mathf.Max(0f, definition._speedPerTick);
				_prefab = definition._feedbackPrefab;
				_soundChannel = definition._soundChannel;
				_loopSound = definition._loopSound;
			}

			public override void Begin()
			{
				_owner.Stats.SetSpeedBonus(this, 0f);
				if (_prefab != null)
				{
					_feedback = Object.Instantiate(_prefab, _owner.RearAnchor, worldPositionStays: false);
					_feedback.gameObject.SetActive(value: true);
					_feedback.PlayAllFeedbacks();
				}
				if (_soundChannel != null && _loopSound != null)
				{
					_soundChannel.RaiseEvent(new PlaySoundEvent(_loopSound, this));
				}
			}

			public override void Tick(float deltaTime)
			{
				_elapsed += deltaTime;
				int num = Mathf.FloorToInt(_elapsed / _interval);
				if (num > 0)
				{
					_elapsed -= (float)num * _interval;
					_bonus += (float)num * _speedPerTick;
					_owner.Stats.SetSpeedBonus(this, _bonus);
				}
			}

			public override void Dispose()
			{
				if (_soundChannel != null)
				{
					_soundChannel.RaiseEvent(new StopLoopSoundEvent(this));
				}
				if (_owner != null && _owner.Stats != null)
				{
					_owner.Stats.RemoveSpeedBonus(this);
				}
				if (_feedback != null)
				{
					_feedback.StopAllFeedbacks();
					Object.Destroy(_feedback.gameObject);
					_feedback = null;
				}
			}
		}

		[SerializeField]
		[Min(0.01f)]
		private float _tickInterval = 0.1f;

		[SerializeField]
		[Min(0f)]
		private float _speedPerTick = 0.1f;

		[SerializeField]
		private FeedbackPlayer _feedbackPrefab;

		[SerializeField]
		private GameEventChannelSO _soundChannel;

		[SerializeField]
		private SoundClipSO _loopSound;

		public override HorseEventCategory Category => HorseEventCategory.DirectEffect;

		public override Instance CreateInstance(HorseEffectModule owner)
		{
			return new FireInstance(owner, this);
		}
	}
}
