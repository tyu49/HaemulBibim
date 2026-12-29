using System.Collections.Generic;
using UnityEngine;

namespace HorseRace.Racing
{
	public abstract class HorseEventDirectorBase : MonoBehaviour
	{
		[SerializeField]
		private HorseEffectModule[] _horses;

		[SerializeField]
		[Tooltip("이 매니저가 담당하는 분류의 이벤트를 추첨합니다. 외부 인카운터는 목록 안의 Blank도 가중치로 추첨합니다.")]
		private HorseEventSO[] _events;

		[SerializeField]
		private BlankEventSO _blankEvent;

		[SerializeField]
		[Range(0f, 100f)]
		[Tooltip("직접 효과에서 일반 이벤트 가중치와 별도로 먼저 추첨할 꽝 확률(%)입니다.")]
		private float _blankChancePercent = 50f;

		[SerializeField]
		private Vector2 _eventInterval = new Vector2(3f, 6f);

		[SerializeField]
		private HorseEffectModule _manualTarget;

		[SerializeField]
		private HorseEventSO _manualEvent;

		private bool _raceActive;

		private float _eventTimer;

		public abstract HorseEventCategory ManagedCategory { get; }

		protected virtual bool IncludeBlankInWeightedDraw => false;

		protected IReadOnlyList<HorseEffectModule> Horses => _horses;

		private int Stream => ManagedCategory == HorseEventCategory.DirectEffect ? RaceClock.EffectStream : RaceClock.EncounterStream;

		internal bool AutomaticDrawsEnabled { get; set; } = true;

		protected virtual void Update()
		{
			if (!AutomaticDrawsEnabled || !HasRunningHorse())
			{
				_raceActive = false;
				return;
			}
			if (!_raceActive)
			{
				_raceActive = true;
				_eventTimer = GetInterval();
			}
			_eventTimer -= Time.deltaTime;
			if (_eventTimer <= 0f)
			{
				TryGrantRandomEvent();
				_eventTimer = GetInterval();
			}
		}

		public bool TryGrantRandomEvent()
		{
			if (!isActiveAndEnabled || _horses == null)
			{
				return false;
			}
			float num = Mathf.Clamp(_blankChancePercent, 0f, 100f);
			if (!IncludeBlankInWeightedDraw && _blankEvent != null && HasCandidates(_blankEvent) && num > 0f && (num >= 100f || RaceClock.Value(Stream) < num * 0.01f))
			{
				return TryGrant(_blankEvent);
			}
			if (_events == null)
			{
				return false;
			}
			float num2 = 0f;
			HorseEventSO[] events = _events;
			foreach (HorseEventSO horseEventSO in events)
			{
				if (IsWeightedCandidate(horseEventSO))
				{
					num2 += horseEventSO.SelectionWeight;
				}
			}
			if (num2 <= 0f)
			{
				return false;
			}
			float num3 = RaceClock.Range(Stream, 0f, num2);
			HorseEventSO horseEventSO2 = null;
			events = _events;
			foreach (HorseEventSO horseEventSO3 in events)
			{
				if (IsWeightedCandidate(horseEventSO3))
				{
					horseEventSO2 = horseEventSO3;
					num3 -= horseEventSO3.SelectionWeight;
					if (num3 <= 0f)
					{
						break;
					}
				}
			}
			if (horseEventSO2 == null)
			{
				return false;
			}
			return TryGrant(horseEventSO2);
		}

		private bool IsWeightedCandidate(HorseEventSO definition)
		{
			if (definition != null && (definition.Category == ManagedCategory || (IncludeBlankInWeightedDraw && definition.Category == HorseEventCategory.Blank)) && definition.SelectionWeight > 0f)
			{
				return HasCandidates(definition);
			}
			return false;
		}

		protected virtual bool HasCandidates(HorseEventSO definition)
		{
			return CountCandidates(definition) > 0;
		}

		protected virtual bool TryGrant(HorseEventSO definition, HorseEffectModule target = null)
		{
			if (!(target == null))
			{
				return target.TryApplyEvent(definition);
			}
			return TryGrantToRandomHorse(definition);
		}

		private bool TryGrantToRandomHorse(HorseEventSO definition)
		{
			float num = float.NegativeInfinity;
			HorseEffectModule[] horses = _horses;
			foreach (HorseEffectModule horseEffectModule in horses)
			{
				HorseLapRunner horseLapRunner = ((horseEffectModule != null) ? horseEffectModule.Runner : null);
				if (horseLapRunner != null && horseLapRunner.isActiveAndEnabled && horseLapRunner.IsRunning && !horseLapRunner.IsEliminated && !horseLapRunner.HasFinished)
				{
					num = Mathf.Max(num, horseLapRunner.RacePosition);
				}
			}
			float num2 = 0f;
			horses = _horses;
			foreach (HorseEffectModule horse in horses)
			{
				if (IsTargetCandidate(horse, definition))
				{
					num2 += GetTargetWeight(horse, definition, num);
				}
			}
			if (num2 <= 0f)
			{
				return false;
			}
			float num3 = RaceClock.Range(Stream, 0f, num2);
			HorseEffectModule horseEffectModule2 = null;
			horses = _horses;
			foreach (HorseEffectModule horseEffectModule3 in horses)
			{
				if (IsTargetCandidate(horseEffectModule3, definition))
				{
					horseEffectModule2 = horseEffectModule3;
					num3 -= GetTargetWeight(horseEffectModule3, definition, num);
					if (num3 < 0f)
					{
						return horseEffectModule3.TryApplyEvent(definition);
					}
				}
			}
			if (horseEffectModule2 != null)
			{
				return horseEffectModule2.TryApplyEvent(definition);
			}
			return false;
		}

		private static bool IsAtLead(HorseEffectModule horse, float leaderProgress)
		{
			if (horse.Runner != null)
			{
				return Mathf.Abs(horse.Runner.RacePosition - leaderProgress) <= 0.0001f;
			}
			return false;
		}

		private static float GetTargetWeight(HorseEffectModule horse, HorseEventSO definition, float leaderProgress)
		{
			return (IsAtLead(horse, leaderProgress) ? definition.LeaderTargetWeight : 1f) * definition.GetTargetWeightMultiplier(horse);
		}

		public bool TryGrantEvent(HorseEffectModule target, HorseEventSO definition)
		{
			if (isActiveAndEnabled && target != null && definition != null && (definition.Category == ManagedCategory || definition == _blankEvent))
			{
				return TryGrant(definition, target);
			}
			return false;
		}

		internal bool TryGrantForcedEvent(HorseEventSO definition)
		{
			if (isActiveAndEnabled && _horses != null && definition != null && (definition.Category == ManagedCategory || definition.Category == HorseEventCategory.Blank))
			{
				return TryGrant(definition);
			}
			return false;
		}

		[ContextMenu("Grant Configured Event")]
		public void GrantConfiguredEvent()
		{
			if (Application.isPlaying)
			{
				TryGrantEvent(_manualTarget, _manualEvent);
			}
		}

		private static bool IsTargetCandidate(HorseEffectModule horse, HorseEventSO definition)
		{
			if (horse != null)
			{
				return horse.CanApplyEvent(definition);
			}
			return false;
		}

		private int CountCandidates(HorseEventSO definition)
		{
			int num = 0;
			HorseEffectModule[] horses = _horses;
			for (int i = 0; i < horses.Length; i++)
			{
				if (IsTargetCandidate(horses[i], definition))
				{
					num++;
				}
			}
			return num;
		}

		private bool HasRunningHorse()
		{
			if (_horses == null)
			{
				return false;
			}
			HorseEffectModule[] horses = _horses;
			foreach (HorseEffectModule horseEffectModule in horses)
			{
				if (horseEffectModule != null && horseEffectModule.isActiveAndEnabled && horseEffectModule.Runner != null && horseEffectModule.Runner.IsRunning && !horseEffectModule.Runner.HasFinished && !horseEffectModule.Runner.IsEliminated)
				{
					return true;
				}
			}
			return false;
		}

		private float GetInterval()
		{
			float num = Mathf.Max(0.01f, Mathf.Min(_eventInterval.x, _eventInterval.y));
			float maxInclusive = Mathf.Max(num, Mathf.Max(_eventInterval.x, _eventInterval.y));
			return RaceClock.Range(Stream, num, maxInclusive);
		}

		[ContextMenu("Grant Random Event")]
		protected void GrantFromInspector()
		{
			if (Application.isPlaying)
			{
				TryGrantRandomEvent();
			}
		}

		protected virtual void OnDisable()
		{
			_raceActive = false;
			_eventTimer = 0f;
		}
	}
}
