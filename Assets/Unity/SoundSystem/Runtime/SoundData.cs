using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace SoundSystem
{
    [CreateAssetMenu(menuName = "Sound System/Sound Data")]
    public sealed class SoundData : ScriptableObject
    {
        public string id;
        public AudioClip[] clips = new AudioClip[0];
        public ClipOrder order;
        public bool avoidRepeat = true;
        public AudioMixerGroup output;
        [Range(0, 1)] public float volume = 1;
        [Range(.1f, 3)] public float pitch = 1;
        [Range(0, 256)] public int priority = 128;
        public bool loop;
        [SerializeReference] public List<SoundModule> modules = new List<SoundModule>();

        public T Get<T>() where T : SoundModule
        {
            foreach (var module in modules)
                if (module is T value && value.enabled) return value;
            return null;
        }

        public AudioHandle Play() => AudioManager.Play(this);
        public AudioHandle Play(Vector3 position) => AudioManager.Play(this, position);
        public AudioHandle PlayAttached(Transform target) => AudioManager.PlayAttached(this, target);
        public void PlaySound() => Play();
    }
}
