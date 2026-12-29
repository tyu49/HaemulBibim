using System.Collections.Generic;
using UnityEngine;

namespace HorseRace.Racing
{
	internal static class RaceTimePause
	{
		private static readonly HashSet<object> _owners = new HashSet<object>();

		private static float _previousTimeScale;

		// Domain Reload가 꺼져 있어 이전 Play의 값을 직접 지운다.
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics() => _owners.Clear();

		internal static void Acquire(object owner)
		{
			if (_owners.Count == 0)
			{
				_previousTimeScale = Time.timeScale;
			}
			_owners.Add(owner);
			Time.timeScale = 0f;
		}

		internal static void Release(object owner)
		{
			if (_owners.Remove(owner) && _owners.Count == 0 && Time.timeScale == 0f)
			{
				Time.timeScale = _previousTimeScale;
			}
		}
	}
}
