using UnityEngine;

namespace HorseRace.Racing
{
	[AddComponentMenu("Racing/External Encounter Director")]
	public sealed class ExternalEncounterDirector : HorseEventDirectorBase
	{
		private float _roundStartedAt = float.NegativeInfinity;

		private bool _sharkSpawned;

		private SharkChaseActor _shark;

		public override HorseEventCategory ManagedCategory => HorseEventCategory.ExternalEncounter;

		protected override bool IncludeBlankInWeightedDraw => true;

		internal SharkChaseActor ActiveShark
		{
			get
			{
				if (!(_shark != null) || !_shark.CanBeHit)
				{
					return null;
				}
				return _shark;
			}
		}

		internal void BeginRound()
		{
			RemoveShark();
			_roundStartedAt = RaceClock.Now;
			_sharkSpawned = false;
		}

		protected override bool HasCandidates(HorseEventSO definition)
		{
			if (!(definition is SharkChaseEventSO shark))
			{
				return base.HasCandidates(definition);
			}
			return FindSharkSpawnTarget(shark) != null;
		}

		protected override bool TryGrant(HorseEventSO definition, HorseEffectModule target = null)
		{
			if (!(definition is SharkChaseEventSO sharkChaseEventSO))
			{
				return base.TryGrant(definition, target);
			}
			HorseLapRunner horseLapRunner = FindSharkSpawnTarget(sharkChaseEventSO);
			if (horseLapRunner == null)
			{
				return false;
			}
			_shark = sharkChaseEventSO.Spawn(transform, Horses);
			_sharkSpawned = true;
			horseLapRunner.BoundRace?.PlaySound(sharkChaseEventSO.SpawnSound);
			return true;
		}

		private HorseLapRunner FindSharkSpawnTarget(SharkChaseEventSO shark)
		{
			if (_sharkSpawned || !(RaceClock.Now - _roundStartedAt <= shark.SpawnWindow))
			{
				return null;
			}
			return SharkChaseActor.FindTrailingHorse(Horses);
		}

		internal SharkChaseActor PreserveSharkWinner()
		{
			if (ActiveShark == null)
			{
				return null;
			}
			_shark.FinishAsWinner();
			return _shark;
		}

		protected override void OnDisable()
		{
			base.OnDisable();
			if (_shark != null && !_shark.HasWon)
			{
				RemoveShark();
			}
		}

		private void RemoveShark()
		{
			if (!(_shark == null))
			{
				_shark.StopEncounter();
				_shark = null;
			}
		}
	}
}
