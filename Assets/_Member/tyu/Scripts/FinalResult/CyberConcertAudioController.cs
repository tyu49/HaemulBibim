using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.Tyu.FinalResult
{
    public sealed class CyberConcertAudioController : MonoBehaviour
    {
        [Header("참조 (비워두면 자동 탐색)")]
        [SerializeField] private CyberConcertCutsceneController cutsceneController;

        [Header("볼륨 설정")]
        [SerializeField, Range(0f, 1.5f)] private float masterVolume = 0.9f;
        [SerializeField, Range(0f, 1f)] private float ambienceVolume = 0.42f;
        [SerializeField, Range(0f, 1f)] private float tensionBgmVolume = 0.26f;
        [SerializeField] private float tensionFadeInDuration = 1.0f;
        [SerializeField, Range(0f, 1f)] private float finaleMusicVolume = 0.58f;
        [SerializeField] private float finaleMusicFadeInDuration = 1.2f;

        [Header("컷씬 SFX 클립 (비워두면 프로시저럴 보완)")]
        [SerializeField] private AudioClip dollyRiseClip;
        [SerializeField] private AudioClip loserSpotlightClip;
        [SerializeField] private AudioClip drumrollLoopClip;
        [SerializeField] private AudioClip winnerBurstHitClip;
        [SerializeField] private AudioClip winnerFanfareClip;
        [SerializeField] private AudioClip pyroBurstClip;
        [SerializeField] private AudioClip pyroFountainLoopClip;
        [SerializeField] private AudioClip crowdAmbienceLoopClip;
        [SerializeField] private AudioClip crowdFinaleCheerLoopClip;
        [SerializeField] private AudioClip emotePanelOpenClip;
        [SerializeField] private AudioClip emotePickClip;

        [Header("긴장감 고조 인트로 BGM & 1등 피날레 위닝 라이브 음악")]
        [SerializeField] private AudioClip tensionIntroMusicClip;
        [SerializeField] private AudioClip finaleConcertMusicClip;

        private AudioSource sfxSource;
        private AudioSource crowdSource;
        private AudioSource drumrollSource;
        private AudioSource tensionMusicSource;
        private AudioSource musicSource;

        private readonly List<AudioClip> runtimeProceduralClips = new List<AudioClip>(4);
        private AudioClip proceduralAmbience;
        private AudioClip proceduralDrumroll;
        private AudioClip proceduralDomeCheer;
        private AudioClip proceduralPyroSizzle;
        private Coroutine musicFadeRoutine;
        private Coroutine tensionFadeRoutine;
        private Coroutine crowdFadeRoutine;

        private void Awake()
        {
            sfxSource = CreateSource("Concert_SfxSource", loop: false);
            crowdSource = CreateSource("Concert_CrowdSource", loop: true);
            drumrollSource = CreateSource("Concert_DrumrollSource", loop: false);
            tensionMusicSource = CreateSource("Concert_TensionBgmSource", loop: true);
            musicSource = CreateSource("Concert_FinaleMusicSource", loop: true);

            ResolveReferences();
            EnsureProceduralClips();
        }

        private void OnEnable()
        {
            ResolveReferences();
            if (cutsceneController != null)
            {
                cutsceneController.AudioCueTriggered -= HandleAudioCue;
                cutsceneController.AudioCueTriggered += HandleAudioCue;
            }
        }

        private void OnDisable()
        {
            if (cutsceneController != null)
                cutsceneController.AudioCueTriggered -= HandleAudioCue;

            StopAllConcertAudio();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < runtimeProceduralClips.Count; i++)
            {
                if (runtimeProceduralClips[i] != null)
                    Destroy(runtimeProceduralClips[i]);
            }
            runtimeProceduralClips.Clear();
        }

        private void HandleAudioCue(CyberConcertAudioCue cue, int stepIndex)
        {
            switch (cue)
            {
                case CyberConcertAudioCue.CutsceneStopped:
                    StopAllConcertAudio();
                    break;

                case CyberConcertAudioCue.BlackoutStart:
                    StopAllConcertAudio();
                    StartCrowdLoop(crowdAmbienceLoopClip != null ? crowdAmbienceLoopClip : proceduralAmbience, ambienceVolume * 0.65f, 0.8f);
                    StartTensionMusic();
                    break;

                case CyberConcertAudioCue.DollyStart:
                    PlayOneShot(dollyRiseClip, 0.55f, 0.92f);
                    FadeCrowdVolume(ambienceVolume * 0.95f, 2.8f);
                    break;

                case CyberConcertAudioCue.LoserSpotlightOn:
                    // 꼴등에서 2등으로 올라갈수록 스포트라이트 점등 피치 상승
                    float pitch = 0.95f + Mathf.Clamp(stepIndex, 0, 4) * 0.11f;
                    PlayOneShot(loserSpotlightClip, 0.95f, pitch);
                    break;

                case CyberConcertAudioCue.WinnerDrumrollStart:
                    float delay = cutsceneController != null ? cutsceneController.WinnerRevealDelay : 1.45f;
                    FadeOutTensionMusic(Mathf.Max(0.2f, delay * 0.75f));
                    StartDrumroll(drumrollLoopClip != null ? drumrollLoopClip : proceduralDrumroll);
                    break;

                case CyberConcertAudioCue.WinnerSpotlightBurst:
                    StopDrumroll();
                    PlayOneShot(winnerBurstHitClip, 1.05f, 1.0f);
                    PlayOneShot(winnerFanfareClip, 0.95f, 1.0f);
                    break;

                case CyberConcertAudioCue.DomeFinaleLightsUp:
                    StopTensionMusic();
                    StartCrowdLoop(crowdFinaleCheerLoopClip != null ? crowdFinaleCheerLoopClip : proceduralDomeCheer, ambienceVolume * 1.15f, 0.6f);
                    StartFinaleMusic();
                    break;

                case CyberConcertAudioCue.PyroBurst:
                    float pyroPitch = 1.10f + (stepIndex % 5) * 0.06f + Random.Range(-0.03f, 0.03f);
                    PlayOneShot(pyroBurstClip, 0.88f, pyroPitch);
                    break;

                case CyberConcertAudioCue.PyroFountainSizzle:
                    PlayOneShot(pyroFountainLoopClip != null ? pyroFountainLoopClip : proceduralPyroSizzle, 0.55f, 1.0f);
                    break;

                case CyberConcertAudioCue.EmoteUiOpened:
                    PlayOneShot(emotePanelOpenClip, 0.72f, 1.05f);
                    break;

                case CyberConcertAudioCue.EmoteDancePicked:
                    PlayOneShot(emotePickClip, 0.85f, Random.Range(0.96f, 1.08f));
                    break;
            }
        }

        private void PlayOneShot(AudioClip clip, float volume, float pitch)
        {
            if (clip == null || sfxSource == null)
                return;

            sfxSource.pitch = pitch;
            sfxSource.PlayOneShot(clip, volume * masterVolume);
        }

        private void StartDrumroll(AudioClip clip)
        {
            StopDrumroll();
            if (clip == null || drumrollSource == null)
                return;

            drumrollSource.clip = clip;
            drumrollSource.volume = 0.82f * masterVolume;
            drumrollSource.pitch = 1.0f;
            drumrollSource.Play();
        }

        private void StopDrumroll()
        {
            if (drumrollSource != null && drumrollSource.isPlaying)
                drumrollSource.Stop();
        }

        private void StartCrowdLoop(AudioClip clip, float targetVol, float fadeDur)
        {
            if (clip == null || crowdSource == null)
                return;

            if (crowdFadeRoutine != null)
                StopCoroutine(crowdFadeRoutine);

            crowdSource.clip = clip;
            crowdSource.volume = 0f;
            crowdSource.pitch = 1f;
            crowdSource.Play();
            crowdFadeRoutine = StartCoroutine(FadeSourceVolumeRoutine(crowdSource, targetVol * masterVolume, fadeDur));
        }

        private void FadeCrowdVolume(float targetVol, float fadeDur)
        {
            if (crowdSource == null || !crowdSource.isPlaying)
                return;

            if (crowdFadeRoutine != null)
                StopCoroutine(crowdFadeRoutine);

            crowdFadeRoutine = StartCoroutine(FadeSourceVolumeRoutine(crowdSource, targetVol * masterVolume, fadeDur));
        }

        private void StartTensionMusic()
        {
            if (tensionIntroMusicClip == null || tensionMusicSource == null)
                return;

            if (tensionFadeRoutine != null)
                StopCoroutine(tensionFadeRoutine);

            tensionMusicSource.clip = tensionIntroMusicClip;
            tensionMusicSource.volume = 0f;
            tensionMusicSource.pitch = 1f;
            tensionMusicSource.Play();
            tensionFadeRoutine = StartCoroutine(FadeSourceVolumeRoutine(tensionMusicSource, tensionBgmVolume * masterVolume, tensionFadeInDuration));
        }

        private void FadeOutTensionMusic(float duration)
        {
            if (tensionMusicSource == null || !tensionMusicSource.isPlaying)
                return;

            if (tensionFadeRoutine != null)
                StopCoroutine(tensionFadeRoutine);

            tensionFadeRoutine = StartCoroutine(FadeOutAndStopRoutine(tensionMusicSource, duration));
        }

        private void StopTensionMusic()
        {
            if (tensionFadeRoutine != null)
            {
                StopCoroutine(tensionFadeRoutine);
                tensionFadeRoutine = null;
            }
            if (tensionMusicSource != null && tensionMusicSource.isPlaying)
                tensionMusicSource.Stop();
        }

        private static IEnumerator FadeOutAndStopRoutine(AudioSource src, float duration)
        {
            yield return FadeSourceVolumeRoutine(src, 0f, duration);
            if (src != null && src.isPlaying)
                src.Stop();
        }

        private void StartFinaleMusic()
        {
            if (finaleConcertMusicClip == null || musicSource == null)
                return;

            if (musicFadeRoutine != null)
                StopCoroutine(musicFadeRoutine);

            musicSource.clip = finaleConcertMusicClip;
            musicSource.volume = 0f;
            musicSource.pitch = 1f;
            musicSource.Play();
            musicFadeRoutine = StartCoroutine(FadeSourceVolumeRoutine(musicSource, finaleMusicVolume * masterVolume, finaleMusicFadeInDuration));
        }

        private static IEnumerator FadeSourceVolumeRoutine(AudioSource src, float targetVol, float duration)
        {
            if (src == null)
                yield break;

            float startVol = src.volume;
            float dur = Mathf.Max(0.05f, duration);
            float elapsed = 0f;
            while (elapsed < dur && src != null)
            {
                elapsed += Time.deltaTime;
                src.volume = Mathf.Lerp(startVol, targetVol, Mathf.Clamp01(elapsed / dur));
                yield return null;
            }
            if (src != null)
                src.volume = targetVol;
        }

        private void StopAllConcertAudio()
        {
            if (musicFadeRoutine != null) { StopCoroutine(musicFadeRoutine); musicFadeRoutine = null; }
            if (tensionFadeRoutine != null) { StopCoroutine(tensionFadeRoutine); tensionFadeRoutine = null; }
            if (crowdFadeRoutine != null) { StopCoroutine(crowdFadeRoutine); crowdFadeRoutine = null; }
            if (drumrollSource != null && drumrollSource.isPlaying) drumrollSource.Stop();
            if (crowdSource != null && crowdSource.isPlaying) crowdSource.Stop();
            if (tensionMusicSource != null && tensionMusicSource.isPlaying) tensionMusicSource.Stop();
            if (musicSource != null && musicSource.isPlaying) musicSource.Stop();
        }

        private AudioSource CreateSource(string childName, bool loop)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            return src;
        }

        private void ResolveReferences()
        {
            if (cutsceneController == null)
                cutsceneController = GetComponent<CyberConcertCutsceneController>() ?? FindAnyObjectByType<CyberConcertCutsceneController>();
        }

        private void EnsureProceduralClips()
        {
            if (crowdAmbienceLoopClip == null && proceduralAmbience == null)
            {
                proceduralAmbience = CreateDomeAmbienceClip();
                runtimeProceduralClips.Add(proceduralAmbience);
            }

            if (drumrollLoopClip == null && proceduralDrumroll == null)
            {
                float drumDur = cutsceneController != null && cutsceneController.WinnerRevealDelay > 0.2f
                    ? cutsceneController.WinnerRevealDelay
                    : 1.45f;
                proceduralDrumroll = CreateDrumrollClip(drumDur);
                runtimeProceduralClips.Add(proceduralDrumroll);
            }

            if (crowdFinaleCheerLoopClip == null && proceduralDomeCheer == null)
            {
                proceduralDomeCheer = CreateDomeCheerLoopClip();
                runtimeProceduralClips.Add(proceduralDomeCheer);
            }

            if (pyroFountainLoopClip == null && proceduralPyroSizzle == null)
            {
                proceduralPyroSizzle = CreatePyroSizzleClip();
                runtimeProceduralClips.Add(proceduralPyroSizzle);
            }
        }

        // 암전된 대형 돔 속 관중 웅성거림 + 낮은 공간 공명
        private static AudioClip CreateDomeAmbienceClip()
        {
            const int sr = 22050;
            const float dur = 3.0f;
            int len = Mathf.CeilToInt(sr * dur);
            float[] data = new float[len];
            var rng = new System.Random(4109);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 = lp1 * 0.965f + n * 0.035f;
                lp2 = lp2 * 0.94f + lp1 * 0.06f;
                float swell = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * (t / dur));
                float subHum = Mathf.Sin(2f * Mathf.PI * 58f * t) * 0.08f;
                data[i] = Mathf.Clamp((lp2 * 2.4f + subHum) * swell, -1f, 1f) * 0.45f;
            }
            var clip = AudioClip.Create("Procedural_DomeAmbience", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        // 1위 발표 직전 긴장감 고조 스네어 드럼롤 (대기 시간과 정확히 일치, 마지막 구간 가속 후 깔끔히 마감)
        private static AudioClip CreateDrumrollClip(float durationSeconds)
        {
            const int sr = 22050;
            float dur = Mathf.Max(0.4f, durationSeconds);
            int len = Mathf.CeilToInt(sr * dur);
            float[] data = new float[len];
            var rng = new System.Random(9013);
            float lp = 0f;
            double hitAccum = 0.0;
            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                // 초반 16타/초 → 마지막 0.15초 구간 28타/초로 가속
                float rush = u > 0.85f ? Mathf.InverseLerp(0.85f, 1.0f, u) : 0f;
                float hitRate = Mathf.Lerp(16f, 28f, rush);
                hitAccum += hitRate / sr;
                float hitPhase = (float)(hitAccum % 1.0);
                float hitEnv = Mathf.Exp(-hitPhase * 9.5f);
                float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(175f, 235f, u) * hitPhase) * 0.45f;
                float snare = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.65f + snare * 0.35f;
                float crescendo = Mathf.Lerp(0.40f, 1.0f, u);
                // 마지막 0.03초 페이드 아웃으로 뚝 끊기는 클릭음 방지
                float tailFade = (len - i) < (sr * 0.03f) ? Mathf.Clamp01((len - i) / (sr * 0.03f)) : 1f;
                data[i] = Mathf.Clamp((body + lp * 0.72f) * hitEnv * crescendo, -1f, 1f) * 0.75f * tailFade;
            }
            var clip = AudioClip.Create("Procedural_WinnerDrumroll", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        // 돔 전체가 환호하고 박수치는 대형 콘서트 환호성 루프
        private static AudioClip CreateDomeCheerLoopClip()
        {
            const int sr = 22050;
            const float dur = 3.0f;
            int len = Mathf.CeilToInt(sr * dur);
            float[] data = new float[len];
            var rng = new System.Random(7741);
            float bp1 = 0f, lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.88f + n * 0.12f;
                bp1 = bp1 * 0.96f + (n - lp) * 0.18f;
                float wave = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * (t / dur) * 2f);
                float clap = rng.NextDouble() > 0.975 ? (float)(rng.NextDouble() * 0.6 - 0.3) : 0f;
                data[i] = Mathf.Clamp((lp * 1.45f + bp1 * 0.85f + clap) * wave, -1f, 1f) * 0.52f;
            }
            var clip = AudioClip.Create("Procedural_DomeCheer", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        // 고압 스파크 분출 쉬이익+타닥타닥 화염음
        private static AudioClip CreatePyroSizzleClip()
        {
            const int sr = 22050;
            const float dur = 2.8f;
            int len = Mathf.CeilToInt(sr * dur);
            float[] data = new float[len];
            var rng = new System.Random(5527);
            float hp = 0f, prev = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                hp = 0.85f * (hp + n - prev);
                prev = n;
                float crackle = rng.NextDouble() > 0.985 ? (float)(rng.NextDouble() * 1.4 - 0.7) : 0f;
                float env = Mathf.Sin(Mathf.Min(1f, u * 10f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - u, 0.55f);
                data[i] = Mathf.Clamp((hp * 0.7f + crackle * 0.6f) * env, -1f, 1f) * 0.52f;
            }
            var clip = AudioClip.Create("Procedural_PyroSizzle", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
