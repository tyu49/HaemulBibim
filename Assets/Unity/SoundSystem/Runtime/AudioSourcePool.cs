using System.Collections.Generic;
using UnityEngine;

namespace SoundSystem
{
    internal sealed class AudioSourcePool
    {
        readonly Transform root;
        readonly int maximum;
        readonly Stack<AudioSource> free = new Stack<AudioSource>();
        internal int Count { get; private set; }

        internal AudioSourcePool(Transform root, int initial, int maximum)
        {
            this.root = root;
            this.maximum = Mathf.Max(1, maximum);
            for (int i = 0; i < Mathf.Min(initial, this.maximum); i++) free.Push(Create());
        }

        AudioSource Create()
        {
            var go = new GameObject($"Voice {++Count}");
            go.transform.SetParent(root, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.dopplerLevel = 0;
            return source;
        }

        internal AudioSource Rent()
        {
            while (free.Count > 0)
            {
                var source = free.Pop();
                if (source) return source;
                Count--;
            }
            return Count < maximum ? Create() : null;
        }

        internal void Release(AudioSource source)
        {
            if (source) free.Push(source);
            else Count--;
        }
    }
}
