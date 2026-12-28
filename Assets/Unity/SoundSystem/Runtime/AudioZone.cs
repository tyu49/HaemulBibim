using System.Collections.Generic;
using UnityEngine;

namespace SoundSystem
{
    public sealed class AudioZone : MonoBehaviour
    {
        public SoundData sound;
        public LayerMask listeners = ~0;
        public string requiredTag = "Player";
        public int priority;
        [Min(0)] public float crossfade = 1;
        readonly HashSet<Component> occupants = new HashSet<Component>();
        AudioManager manager;

        void Enter(Component other)
        {
            if (!isActiveAndEnabled || !sound || (listeners.value & (1 << other.gameObject.layer)) == 0) return;
            if (!string.IsNullOrEmpty(requiredTag) && other.tag != requiredTag) return;
            if (!occupants.Add(other) || occupants.Count > 1) return;
            manager = AudioManager.Instance;
            manager.SetZone(this, true);
        }

        void Leave(Component other)
        {
            if (occupants.Remove(other) && occupants.Count == 0) Clear();
        }

        void Clear()
        {
            occupants.Clear();
            if (manager) manager.SetZone(this, false);
            manager = null;
        }

        void LateUpdate()
        {
            if (occupants.Count == 0) return;
            occupants.RemoveWhere(c => !c || !c.gameObject.activeInHierarchy ||
                (c is Collider col && !col.enabled) || (c is Collider2D col2 && !col2.enabled));
            if (occupants.Count == 0) Clear();
        }

        void OnDisable() => Clear();
        void OnTriggerEnter(Collider other) => Enter(other);
        void OnTriggerExit(Collider other) => Leave(other);
        void OnTriggerEnter2D(Collider2D other) => Enter(other);
        void OnTriggerExit2D(Collider2D other) => Leave(other);
    }
}
