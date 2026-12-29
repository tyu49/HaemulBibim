using UnityEngine;

namespace HorseRace.Racing
{
	[CreateAssetMenu(fileName = "Blank", menuName = "SO/Horse Events/Blank")]
	public class BlankEventSO : HorseEventSO
	{
		private sealed class BlankInstance : Instance
		{
			public override bool IsInstant => true;

			public override void Begin()
			{
			}

			public override void Tick(float deltaTime)
			{
			}

			public override void Dispose()
			{
			}
		}

		public override HorseEventCategory Category => HorseEventCategory.Blank;

		public override Instance CreateInstance(HorseEffectModule owner)
		{
			return new BlankInstance();
		}
	}
}
