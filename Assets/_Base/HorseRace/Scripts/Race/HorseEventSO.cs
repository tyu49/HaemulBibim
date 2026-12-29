using System;
using UnityEngine;

namespace HorseRace.Racing
{
	public abstract class HorseEventSO : ScriptableObject
	{
		public abstract class Instance : IDisposable
		{
			public virtual bool IsInstant => false;

			public virtual bool IsFinished => false;

			public abstract void Begin();

			public abstract void Tick(float deltaTime);

			public abstract void Dispose();
		}

		[SerializeField]
		[Min(0f)]
		[Tooltip("일반 이벤트끼리 확률을 나누는 가중치입니다. 꽝은 매니저의 Blank Chance Percent를 사용합니다.")]
		private float _selectionWeight = 1f;

		[SerializeField]
		[Min(1f)]
		[Tooltip("대상 추첨 시 선두에게 적용할 가중치입니다. 나머지 말은 각각 1이며, 1이면 균등 선택합니다.")]
		private float _leaderTargetWeight = 1f;

		[SerializeField]
		[TextArea(2, 4)]
		[Tooltip("이 이벤트로 마지막 말이 탈락해 승자가 없을 때 표시할 문구입니다. 비워 두면 기본 문구를 사용합니다.")]
		private string _noWinnerMessage;

		public float SelectionWeight => _selectionWeight;

		public abstract HorseEventCategory Category { get; }

		public float LeaderTargetWeight => Mathf.Max(0.1f, _leaderTargetWeight);

		public string NoWinnerMessage => _noWinnerMessage;

		public virtual bool CanApply(HorseEffectModule owner)
		{
			return true;
		}

		internal virtual float GetTargetWeightMultiplier(HorseEffectModule target)
		{
			return 1f;
		}

		public abstract Instance CreateInstance(HorseEffectModule owner);
	}
}
