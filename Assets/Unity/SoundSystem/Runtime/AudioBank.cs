using UnityEngine;

namespace SoundSystem
{
    public sealed class AudioBank : MonoBehaviour
    {
        [System.Serializable] public struct Entry
        {
            public string key;
            public SoundData sound;
        }
        public Entry[] entries = new Entry[0];

        public void PlaySound(string key)
        {
            foreach (var entry in entries)
                if (entry.key == key && entry.sound) { entry.sound.Play(transform.position); return; }
            Debug.LogWarning($"Unknown bank key: {key}", this);
        }
    }
}
