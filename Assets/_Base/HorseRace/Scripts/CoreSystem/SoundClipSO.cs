using UnityEngine;

namespace HorseRace.Racing.CoreSystem
{
	[CreateAssetMenu(fileName = "SoundClip", menuName = "SO/Audio/Sound Clip")]
	public sealed class SoundClipSO : ScriptableObject
	{
		[SerializeField]
		private AudioClip _clip;

		[SerializeField]
		[Range(0f, 1f)]
		private float _volume = 1f;

		[SerializeField]
		[Range(0.1f, 3f)]
		private float _minPitch = 1f;

		[SerializeField]
		[Range(0.1f, 3f)]
		private float _maxPitch = 1f;

		public AudioClip Clip => _clip;

		public float Volume => Mathf.Clamp01(_volume);

		internal void PreloadAudio()
		{
			if (_clip != null && _clip.loadType != AudioClipLoadType.Streaming && _clip.loadState == AudioDataLoadState.Unloaded)
			{
				_clip.LoadAudioData();
			}
		}

		public float GetRandomPitch()
		{
			float num = Mathf.Clamp(Mathf.Min(_minPitch, _maxPitch), 0.1f, 3f);
			float num2 = Mathf.Clamp(Mathf.Max(_minPitch, _maxPitch), 0.1f, 3f);
			if (!(num < num2))
			{
				return num;
			}
			return Random.Range(num, num2);
		}
	}
}
