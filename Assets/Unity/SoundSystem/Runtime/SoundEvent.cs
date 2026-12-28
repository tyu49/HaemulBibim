using System;
using UnityEngine;

namespace SoundSystem
{
    [CreateAssetMenu(menuName = "Sound System/Sound Event")]
    public sealed class SoundEvent : ScriptableObject
    {
        internal event Action<SoundEvent> Raised;
        public void Raise() => Raised?.Invoke(this);
    }
}
