using HorseRace.Racing.CoreSystem;
using UnityEngine;

namespace HorseRace.Racing
{
	[CreateAssetMenu(fileName = "RunningAcceleration", menuName = "SO/Horse Events/Running Acceleration")]
	public class RunningAccelerationEventSO : HorseEventSO
	{
		private sealed class RunningInstance : Instance
		{
			private readonly HorseEffectModule _owner;

			private readonly AnimParamSO _runningState;

			private readonly float _moveAcceleration;

			private float _elapsed;

			private bool _isActive;

			public override bool IsFinished => !_isActive;

			public RunningInstance(HorseEffectModule owner, AnimParamSO runningState, float moveAcceleration)
			{
				_owner = owner;
				_runningState = runningState;
				_moveAcceleration = moveAcceleration;
			}

			public override void Begin()
			{
				_isActive = _owner.Runner.TryPlayRunningAnimation(_runningState);
			}

			public override void Tick(float deltaTime)
			{
				if (!IsFinished)
				{
					_elapsed += deltaTime;
					_owner.Stats.SetSpeedBonus(this, _elapsed * _moveAcceleration);
				}
			}

			public override void Dispose()
			{
				if (!_isActive)
				{
					return;
				}
				_isActive = false;
				if (!(_owner == null))
				{
					if (_owner.Stats != null)
					{
						_owner.Stats.RemoveSpeedBonus(this);
					}
					if (_owner.Runner != null)
					{
						_owner.Runner.RestoreRunningAnimation();
					}
				}
			}
		}

		[SerializeField]
		[Tooltip("가속 중 재생할 달리기 Animator 상태입니다.")]
		private AnimParamSO _runningState;

		[SerializeField]
		[Min(0f)]
		[Tooltip("매초 증가하는 이동 속도입니다.")]
		private float _moveAcceleration = 1f;

		public override HorseEventCategory Category => HorseEventCategory.DirectEffect;

		public override bool CanApply(HorseEffectModule owner)
		{
			return _runningState != null;
		}

		public override Instance CreateInstance(HorseEffectModule owner)
		{
			return new RunningInstance(owner, _runningState, Mathf.Max(0f, _moveAcceleration));
		}
	}
}
