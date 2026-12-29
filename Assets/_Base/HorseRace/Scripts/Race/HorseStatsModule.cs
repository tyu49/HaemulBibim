using System.Collections.Generic;
using UnityEngine;

namespace HorseRace.Racing
{
	[DisallowMultipleComponent]
	public class HorseStatsModule : MonoBehaviour
	{
		private readonly Dictionary<object, float> _speedBonuses = new Dictionary<object, float>();

		public float SpeedBonus { get; private set; }

		public void SetSpeedBonus(object source, float bonus)
		{
			if (source != null && !float.IsNaN(bonus) && !float.IsInfinity(bonus))
			{
				_speedBonuses[source] = bonus;
				Recalculate();
			}
		}

		public void RemoveSpeedBonus(object source)
		{
			if (source != null && _speedBonuses.Remove(source))
			{
				Recalculate();
			}
		}

		private void Recalculate()
		{
			SpeedBonus = 0f;
			foreach (float value in _speedBonuses.Values)
			{
				SpeedBonus += value;
			}
		}

		private void OnDisable()
		{
			_speedBonuses.Clear();
			SpeedBonus = 0f;
		}
	}
}
