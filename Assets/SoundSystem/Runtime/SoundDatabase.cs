using System.Collections.Generic;
using UnityEngine;

namespace SoundSystem
{
    [CreateAssetMenu(menuName = "Sound System/Sound Database")]
    public sealed class SoundDatabase : ScriptableObject
    {
        public List<SoundData> sounds = new List<SoundData>();
        Dictionary<string, SoundData> index;

        void OnEnable() => index = null;
        void OnValidate() => index = null;

        public void Rebuild()
        {
            index = new Dictionary<string, SoundData>();
            foreach (var sound in sounds)
            {
                if (!sound || string.IsNullOrWhiteSpace(sound.id)) continue;
                if (!index.TryAdd(sound.id, sound))
                {
                    index[sound.id] = null;
                    Debug.LogWarning($"Duplicate sound ID: {sound.id}", this);
                }
            }
        }

        public SoundData Find(string id)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                SoundData match = null;
                if (string.IsNullOrWhiteSpace(id)) return null;
                foreach (var item in sounds)
                {
                    if (!item || item.id != id) continue;
                    if (match) return null;
                    match = item;
                }
                return match;
            }
#endif
            if (index == null) Rebuild();
            return id != null && index.TryGetValue(id, out var sound) ? sound : null;
        }
    }
}
