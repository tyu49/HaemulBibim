using GGMLib.EventSystem;

namespace HorseRace.Racing.CoreSystem
{
	public sealed class StopLoopSoundEvent : GameEvent
	{
		public object LoopOwner { get; }

		public StopLoopSoundEvent(object loopOwner)
		{
			LoopOwner = loopOwner;
		}
	}
}
