using UnityEngine;

namespace HorseRace.Racing
{
	[AddComponentMenu("Racing/Direct Effect Event Director")]
	public sealed class RaceEventDirector : HorseEventDirectorBase
	{
		public override HorseEventCategory ManagedCategory => HorseEventCategory.DirectEffect;
	}
}
