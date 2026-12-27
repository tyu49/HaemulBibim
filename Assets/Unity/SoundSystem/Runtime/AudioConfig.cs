using UnityEngine;
using UnityEngine.Audio;

namespace SoundSystem
{
    [CreateAssetMenu(menuName = "Sound System/Audio Config")]
    public sealed class AudioConfig : ScriptableObject
    {
        public SoundDatabase database;
        [Min(0)] public int initialSize = 8;
        [Min(1)] public int maximumSize = 32;
        public bool stealLowerPriority = true;
        public AudioMixer mixer;
        public string[] volumeParameters = { "Master", "Music", "SFX", "UI" };
        public bool saveVolumes = true;
    }
}
