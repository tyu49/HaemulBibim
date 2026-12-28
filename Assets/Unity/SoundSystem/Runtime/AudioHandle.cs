using System;
using UnityEngine;

namespace SoundSystem
{
    public readonly struct AudioHandle
    {
        internal readonly Voice voice;
        internal AudioHandle(Voice voice) => this.voice = voice;
        public bool IsValid => voice != null && voice.source;
        public bool IsPlaying => IsValid && voice.source.isPlaying;
        public bool IsPaused => IsValid && voice.paused;
        public void Pause() { if (IsValid) voice.Pause(true); }
        public void Resume() { if (IsValid) voice.Pause(false); }
        public void Stop() { if (IsValid) voice.Stop(); }
        public void FadeOut(float seconds) { if (IsValid) voice.Fade(0, seconds); }
        public void FadeIn(float seconds) { if (IsValid) voice.Fade(1, seconds); }
        public void SetVolume(float value) { if (IsValid) voice.Volume = value; }
        public void SetPitch(float value) { if (IsValid) voice.source.pitch = Mathf.Clamp(value, .1f, 3); }
    }

    // A handle owns one playback only. The pooled source is detached on release.
    internal sealed class Voice
    {
        internal AudioSource source;
        internal Action<AudioSource> release;
        internal SoundData sound;
        internal Transform target;
        internal bool attached, paused;
        internal float delay, fadeOut;
        internal Action<bool> notify;
        internal bool pendingStart;
        bool started;
        float gain = 1, volume, from, to, duration, elapsed;

        internal float Volume
        {
            set { volume = Mathf.Clamp01(value); source.volume = volume * gain; }
        }

        internal void Pause(bool value)
        {
            if (paused == value) return;
            paused = value;
            if (!started) return;
            if (value) source.Pause();
            else source.UnPause();
        }

        internal void Stop()
        {
            source.Stop();
            source.clip = null;
            release(source);
            release = null;
            source = null;
        }

        internal void Fade(float end, float seconds)
        {
            if ((!started || paused) && end == 0) { Stop(); return; }
            if (!started && end == 1) gain = 0;
            from = gain;
            to = end;
            duration = Mathf.Max(0, seconds);
            elapsed = 0;
            if (duration == 0) gain = end;
            source.volume = volume * gain;
            if (duration == 0 && end == 0) Stop();
        }

        internal void Tick(float dt)
        {
            if (attached)
            {
                if (!target) { Stop(); return; }
                source.transform.position = target.position;
            }
            if (paused || AudioListener.pause) return;
            if (!started)
            {
                delay -= dt;
                if (delay > 0) return;
                started = true;
                source.Play();
                pendingStart = true;
                return;
            }
            if (!source.isPlaying) { Stop(); return; }
            if (duration <= 0) return;
            elapsed += dt;
            gain = Mathf.Lerp(from, to, elapsed / duration);
            source.volume = volume * gain;
            if (elapsed < duration) return;
            duration = 0;
            if (to == 0) Stop();
        }

        internal void DispatchStart()
        {
            if (!pendingStart) return;
            pendingStart = false;
            notify?.Invoke(true);
        }

        internal void Finish()
        {
            DispatchStart();
            if (started) notify?.Invoke(false);
            notify = null;
        }
    }
}
