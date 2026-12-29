using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.Audio
{
    public sealed class MiniGameAudioChannel : MonoBehaviour
    {
        private readonly List<AudioSource> sfxPool = new List<AudioSource>();
        private readonly List<AudioSource> deathPool = new List<AudioSource>();
        private readonly Dictionary<AudioSource, Coroutine> activeFades = new Dictionary<AudioSource, Coroutine>();

        private AudioSource deathLoopSource;
        private AudioSource tickSource;
        private int sfxCursor;
        private int deathCursor;
        private bool initialized;

        public AudioSource DeathLoopSource => deathLoopSource;

        public void Initialize(int sfxPoolSize = 8, int deathPoolSize = 4)
        {
            if (initialized)
                return;

            initialized = true;
            int safeSfxSize = Mathf.Max(2, sfxPoolSize);
            int safeDeathSize = Mathf.Max(2, deathPoolSize);

            for (int i = 0; i < safeSfxSize; i++)
                sfxPool.Add(CreateSource($"SfxVoice_{i}", loop: false));

            for (int i = 0; i < safeDeathSize; i++)
                deathPool.Add(CreateSource($"DeathVoice_{i}", loop: false));

            deathLoopSource = CreateSource("DeathLoopVoice", loop: true);
            tickSource = CreateSource("TickVoice", loop: false);
        }

        private void OnDisable()
        {
            StopAllImmediate();
        }

        public AudioSource PlaySfx(AudioClip clip, float volume, float pitch = 1f, float maxDuration = 0f, float fadeOut = 0.08f)
        {
            if (clip == null)
                return null;

            EnsureInitialized();
            AudioSource voice = AcquireVoice(sfxPool, ref sfxCursor);
            return PlayOnVoice(voice, clip, volume, pitch, maxDuration, fadeOut);
        }

        public AudioSource PlayDeathSfx(AudioClip clip, float volume, float pitch = 1f, float maxDuration = 0f, float fadeOut = 0.2f)
        {
            if (clip == null)
                return null;

            EnsureInitialized();
            AudioSource voice = AcquireVoice(deathPool, ref deathCursor);
            return PlayOnVoice(voice, clip, volume, pitch, maxDuration, fadeOut);
        }

        public void PlayTick(AudioClip clip, float volume, float pitch = 1f, float maxDuration = 0f, float fadeOut = 0.03f)
        {
            if (clip == null)
                return;

            EnsureInitialized();
            PlayOnVoice(tickSource, clip, volume, pitch, maxDuration, fadeOut);
        }

        public void StartDeathLoop(AudioClip clip, float volume, float pitch = 1f)
        {
            EnsureInitialized();
            StopVoice(deathLoopSource, 0f);
            if (clip == null)
                return;

            deathLoopSource.clip = clip;
            deathLoopSource.volume = Mathf.Clamp01(volume);
            deathLoopSource.pitch = Mathf.Clamp(pitch, 0.25f, 3f);
            deathLoopSource.loop = true;
            deathLoopSource.Play();
        }

        public void StopVoice(AudioSource voice, float fadeOutSeconds = 0f)
        {
            if (voice == null)
                return;

            CancelFade(voice);
            if (!voice.isPlaying)
                return;

            if (fadeOutSeconds <= 0.001f || !isActiveAndEnabled)
            {
                voice.Stop();
                voice.clip = null;
                return;
            }

            activeFades[voice] = StartCoroutine(FadeOutAndStopRoutine(voice, fadeOutSeconds));
        }

        public void StopDeathAudio(float fadeOutSeconds = 0.22f)
        {
            if (!initialized)
                return;

            StopVoice(deathLoopSource, fadeOutSeconds);
            for (int i = 0; i < deathPool.Count; i++)
                StopVoice(deathPool[i], fadeOutSeconds);
        }

        public void StopTickAudio()
        {
            if (!initialized)
                return;

            StopVoice(tickSource, 0f);
        }

        public void StopAll(float fadeOutSeconds = 0f)
        {
            if (!initialized)
                return;

            StopDeathAudio(fadeOutSeconds);
            StopTickAudio();
            for (int i = 0; i < sfxPool.Count; i++)
                StopVoice(sfxPool[i], fadeOutSeconds);
        }

        public void StopAllImmediate()
        {
            if (!initialized)
                return;

            foreach (KeyValuePair<AudioSource, Coroutine> kv in activeFades)
            {
                if (kv.Value != null)
                    StopCoroutine(kv.Value);
            }
            activeFades.Clear();

            StopImmediate(deathLoopSource);
            StopImmediate(tickSource);
            for (int i = 0; i < sfxPool.Count; i++)
                StopImmediate(sfxPool[i]);
            for (int i = 0; i < deathPool.Count; i++)
                StopImmediate(deathPool[i]);
        }

        private void EnsureInitialized()
        {
            if (!initialized)
                Initialize();
        }

        private AudioSource PlayOnVoice(
            AudioSource voice,
            AudioClip clip,
            float volume,
            float pitch,
            float maxDuration,
            float fadeOut)
        {
            if (voice == null || clip == null)
                return null;

            CancelFade(voice);
            voice.Stop();
            voice.clip = clip;
            voice.loop = false;
            voice.volume = Mathf.Clamp01(volume);
            voice.pitch = Mathf.Clamp(pitch, 0.25f, 3f);
            voice.time = 0f;
            voice.Play();

            if (maxDuration > 0.02f && isActiveAndEnabled)
            {
                float safePitch = Mathf.Max(0.25f, voice.pitch);
                float clipDuration = clip.length / safePitch;
                if (clipDuration > maxDuration)
                    activeFades[voice] = StartCoroutine(AutoStopAfterDurationRoutine(voice, maxDuration, fadeOut));
            }

            return voice;
        }

        private AudioSource AcquireVoice(List<AudioSource> pool, ref int cursor)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                int idx = (cursor + i) % pool.Count;
                if (!pool[idx].isPlaying)
                {
                    cursor = (idx + 1) % pool.Count;
                    return pool[idx];
                }
            }

            AudioSource fallback = pool[cursor % pool.Count];
            cursor = (cursor + 1) % pool.Count;
            return fallback;
        }

        private IEnumerator AutoStopAfterDurationRoutine(AudioSource voice, float maxDuration, float fadeOut)
        {
            float safeFade = Mathf.Clamp(fadeOut, 0.01f, maxDuration * 0.6f);
            float holdTime = Mathf.Max(0f, maxDuration - safeFade);

            if (holdTime > 0f)
                yield return new WaitForSecondsRealtime(holdTime);

            yield return FadeOutAndStopRoutine(voice, safeFade);
        }

        private IEnumerator FadeOutAndStopRoutine(AudioSource voice, float duration)
        {
            if (voice == null)
                yield break;

            float startVolume = voice.volume;
            float elapsed = 0f;
            float safeDuration = Mathf.Max(0.01f, duration);

            while (elapsed < safeDuration && voice != null && voice.isPlaying)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / safeDuration);
                voice.volume = Mathf.Lerp(startVolume, 0f, t);
                yield return null;
            }

            if (voice != null)
            {
                voice.Stop();
                voice.clip = null;
                voice.volume = startVolume;
                activeFades.Remove(voice);
            }
        }

        private void CancelFade(AudioSource voice)
        {
            if (voice != null && activeFades.TryGetValue(voice, out Coroutine routine))
            {
                if (routine != null)
                    StopCoroutine(routine);
                activeFades.Remove(voice);
            }
        }

        private static void StopImmediate(AudioSource voice)
        {
            if (voice == null)
                return;
            voice.Stop();
            voice.clip = null;
        }

        private AudioSource CreateSource(string childName, bool loop)
        {
            GameObject child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            return source;
        }
    }
}
