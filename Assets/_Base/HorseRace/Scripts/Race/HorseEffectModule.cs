using System.Collections.Generic;
using UnityEngine;

namespace HorseRace.Racing
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(HorseLapRunner), typeof(HorseStatsModule))]
	[DefaultExecutionOrder(-10)]
	public class HorseEffectModule : MonoBehaviour
	{
		[SerializeField]
		private Transform _rearAnchor;

		private readonly Dictionary<HorseEventSO, HorseEventSO.Instance> _activeEffects = new Dictionary<HorseEventSO, HorseEventSO.Instance>();

		private readonly List<HorseEventSO> _finishedEffects = new List<HorseEventSO>();

		public HorseLapRunner Runner { get; private set; }

		public HorseStatsModule Stats { get; private set; }

		public Transform RearAnchor
		{
			get
			{
				if (!(_rearAnchor != null))
				{
					return transform;
				}
				return _rearAnchor;
			}
		}

		public int ActiveEventCount => _activeEffects.Count;

		public int ActiveEffectCount => CountActive(HorseEventCategory.DirectEffect);

		public int ActiveEncounterCount => CountActive(HorseEventCategory.ExternalEncounter);

		public bool HasReceivedDirectEffect { get; private set; }

		internal bool HasActiveEvent<T>() where T : HorseEventSO
		{
			foreach (KeyValuePair<HorseEventSO, HorseEventSO.Instance> activeEffect in _activeEffects)
			{
				if (activeEffect.Key is T && !activeEffect.Value.IsFinished)
				{
					return true;
				}
			}
			return false;
		}

		private void Awake()
		{
			Runner = GetComponent<HorseLapRunner>();
			Stats = GetComponent<HorseStatsModule>();
		}

		private void OnEnable()
		{
			Runner.LapStopped += OnLapStopped;
			Runner.LapStarting += OnLapStarting;
		}

		public bool CanApplyEvent(HorseEventSO definition)
		{
			if (definition != null && isActiveAndEnabled && Runner != null && Runner.IsRunning && !Runner.IsEliminated && !Runner.HasFinished && (definition.Category != HorseEventCategory.DirectEffect || !HasReceivedDirectEffect) && !_activeEffects.ContainsKey(definition))
			{
				return definition.CanApply(this);
			}
			return false;
		}

		public bool TryApplyEvent(HorseEventSO definition)
		{
			if (!CanApplyEvent(definition))
			{
				return false;
			}
			HorseEventSO.Instance instance = definition.CreateInstance(this);
			if (instance == null)
			{
				return false;
			}
			bool flag = definition.Category == HorseEventCategory.DirectEffect;
			if (flag)
			{
				HasReceivedDirectEffect = true;
			}
			if (instance.IsInstant)
			{
				try
				{
					instance.Begin();
				}
				catch
				{
					if (flag)
					{
						HasReceivedDirectEffect = false;
					}
					throw;
				}
				finally
				{
					instance.Dispose();
				}
				return true;
			}
			_activeEffects.Add(definition, instance);
			try
			{
				instance.Begin();
			}
			catch
			{
				if (flag)
				{
					HasReceivedDirectEffect = false;
				}
				RemoveEvent(definition);
				throw;
			}
			if (instance.IsFinished)
			{
				RemoveEvent(definition);
				if (flag)
				{
					HasReceivedDirectEffect = false;
				}
				return false;
			}
			return true;
		}

		private int CountActive(HorseEventCategory category)
		{
			int num = 0;
			foreach (HorseEventSO key in _activeEffects.Keys)
			{
				if (key.Category == category)
				{
					num++;
				}
			}
			return num;
		}

		private void Update()
		{
			if (!Runner.IsRunning)
			{
				return;
			}
			foreach (KeyValuePair<HorseEventSO, HorseEventSO.Instance> activeEffect in _activeEffects)
			{
				activeEffect.Value.Tick((Time.timeScale > 0f) ? Time.deltaTime : 0f);
				if (activeEffect.Value.IsFinished)
				{
					_finishedEffects.Add(activeEffect.Key);
				}
			}
			foreach (HorseEventSO finishedEffect in _finishedEffects)
			{
				RemoveEvent(finishedEffect);
			}
			_finishedEffects.Clear();
		}

		public void RemoveEvent(HorseEventSO definition)
		{
			if (definition != null && _activeEffects.TryGetValue(definition, out var value))
			{
				_activeEffects.Remove(definition);
				value.Dispose();
			}
		}

		public void ClearAllEffects()
		{
			foreach (HorseEventSO.Instance value in _activeEffects.Values)
			{
				value.Dispose();
			}
			_activeEffects.Clear();
			_finishedEffects.Clear();
		}

		private void OnLapStopped(HorseLapRunner runner)
		{
			if (!runner.HasFinished)
			{
				ClearAllEffects();
			}
		}

		private void OnLapStarting(HorseLapRunner runner)
		{
			ClearAllEffects();
			HasReceivedDirectEffect = false;
		}

		private void OnDisable()
		{
			if (Runner != null)
			{
				Runner.LapStopped -= OnLapStopped;
				Runner.LapStarting -= OnLapStarting;
			}
			ClearAllEffects();
		}
	}
}
