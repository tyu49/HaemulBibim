using UnityEngine;

namespace SoundSystem
{
    public sealed class MusicController : MonoBehaviour
    {
        public SoundData music;
        [Min(0)] public float crossfade = 1;
        public bool playOnStart = true;
        void Start() { if (playOnStart) Play(); }
        public void Play() => AudioManager.Instance.PlayMusic(music, crossfade);
        public void Stop() => AudioManager.Instance.PlayMusic(null, crossfade);
    }
}
