using GGMLib.EventSystem;

namespace HorseRace.Racing.CoreSystem
{
	public sealed class PlaySoundEvent : GameEvent
	{
		public SoundClipSO Sound { get; }

		public object LoopOwner { get; }

		public bool IgnoreListenerPause { get; }

		public PlaySoundEvent(SoundClipSO sound, object loopOwner = null, bool ignoreListenerPause = false)
		{
			Sound = sound;
			LoopOwner = loopOwner;
			IgnoreListenerPause = ignoreListenerPause;
		}
	}
}
