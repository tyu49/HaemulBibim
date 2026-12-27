using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SoundSystem
{
    internal sealed class AudioService
    {
        sealed class History
        {
            internal int last = -1;
            internal double time = double.NegativeInfinity;
        }

        readonly Dictionary<SoundData, History> history = new Dictionary<SoundData, History>();
        readonly List<Voice> active = new List<Voice>();
        readonly Queue<Voice> started = new Queue<Voice>();
        readonly Queue<Voice> finished = new Queue<Voice>();
        readonly AudioSourcePool pool;
        readonly bool steal;
        internal int Count => active.Count;
        internal int Capacity => pool.Count;

        internal AudioService(Transform root, AudioConfig config)
        {
            pool = new AudioSourcePool(root, config ? config.initialSize : 8, config ? config.maximumSize : 32);
            steal = !config || config.stealLowerPriority;
        }

        static int Pick(SoundData data, int last)
        {
            int count = data.clips?.Length ?? 0;
            if (count == 0) return -1;
            int start = data.order == ClipOrder.Sequential ? (last + 1) % count : Random.Range(0, count);
            if (data.order == ClipOrder.Random && data.avoidRepeat && start == last && count > 1)
                start = (start + Random.Range(1, count)) % count;
            for (int i = 0; i < count; i++)
            {
                int index = (start + i) % count;
                if (data.clips[index]) return index;
            }
            return -1;
        }

        bool Accept(SoundData sound, Restrictions rules, History state)
        {
            if (rules == null) return true;
            if (Time.unscaledTimeAsDouble - state.time < rules.cooldown) return false;
            int count = 0;
            Voice first = null;
            foreach (var voice in active)
            {
                if (!voice.source || voice.sound != sound) continue;
                first ??= voice;
                count++;
                if (rules.mode == PlaybackMode.Ignore) return false;
                if (rules.mode == PlaybackMode.Restart) voice.Stop();
            }
            if (rules.mode != PlaybackMode.Limit || count < Mathf.Max(1, rules.maxInstances)) return true;
            if (rules.overflow == Overflow.Ignore) return false;
            first.Stop();
            return true;
        }

        internal AudioHandle Play(SoundData data, Vector3 position, Transform target = null,
            PlaybackOverride settings = null, Action<bool> notify = null, float fade = -1)
        {
            if (!data) return default;
            if (!history.TryGetValue(data, out var state)) history[data] = state = new History();
            int index = Pick(data, state.last);
            if (index < 0) { Debug.LogWarning("Sound has no playable clips.", data); return default; }
            if (!Accept(data, data.Get<Restrictions>(), state)) return default;
            Collect();
            var source = pool.Rent();
            if (!source && steal)
            {
                Voice victim = null;
                foreach (var v in active)
                    if (v.source.priority > (victim == null ? data.priority : victim.source.priority)) victim = v;
                if (victim != null)
                {
                    victim.Stop();
                    Collect();
                    source = pool.Rent();
                }
            }
            if (!source) return default;

            state.last = index;
            state.time = Time.unscaledTimeAsDouble;
            var random = data.Get<Randomization>();
            var spatial = data.Get<SpatialAudio>();
            var fades = data.Get<Fade>();
            source.clip = data.clips[index];
            source.outputAudioMixerGroup = data.output;
            source.transform.position = target ? target.position : position;
            source.priority = data.priority;
            source.loop = settings?.overrideLoop == true ? settings.loop : data.loop;
            source.spatialBlend = settings?.overrideSpatial == true ? settings.spatialBlend : spatial?.blend ?? 0;
            source.minDistance = Mathf.Max(.01f, spatial?.minDistance ?? 1);
            source.maxDistance = Mathf.Max(source.minDistance, spatial?.maxDistance ?? 40);
            source.rolloffMode = spatial?.rolloff ?? AudioRolloffMode.Logarithmic;
            source.pitch = Mathf.Clamp(data.pitch * (settings?.pitchMultiplier ?? 1) * Sample(random?.pitch), .1f, 3);
            var voice = new Voice
            {
                release = pool.Release, source = source, sound = data, target = target, attached = target != null,
                delay = data.Get<Delay>()?.seconds ?? 0, notify = notify,
                fadeOut = fades?.fadeOut ?? 0,
                Volume = data.volume * (settings?.volumeMultiplier ?? 1) * Sample(random?.volume)
            };
            voice.Fade(1, fade >= 0 ? fade : fades?.fadeIn ?? 0);
            active.Add(voice);
            voice.Tick(0);
            return new AudioHandle(voice);
        }

        static float Sample(Vector2? range) => range.HasValue ? Random.Range(range.Value.x, range.Value.y) : 1;

        void Collect()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var voice = active[i];
                if (voice.source) continue;
                active.RemoveAt(i);
                finished.Enqueue(voice);
            }
        }

        internal void Tick()
        {
            int count = active.Count;
            for (int i = 0; i < count && i < active.Count; i++)
                {
                    var voice = active[i];
                    if (voice.source) voice.Tick(Time.unscaledDeltaTime);
                    if (voice.pendingStart) started.Enqueue(voice);
                }
            while (started.Count > 0) started.Dequeue().DispatchStart();
            Collect();
            int ended = finished.Count;
            while (ended-- > 0) finished.Dequeue().Finish();
        }

        internal void StopAll()
        {
            foreach (var voice in active)
                if (voice.source) voice.Stop();
            Collect();
        }
    }
}
