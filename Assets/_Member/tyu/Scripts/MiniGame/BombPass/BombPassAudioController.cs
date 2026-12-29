using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    public sealed class BombPassAudioController : MonoBehaviour
    {
        [Header("참조 (비워두면 자동 탐색)")]
        [SerializeField] private BombPassGameController controller;
        [SerializeField] private BombPassDeathEffectPlayer[] deathEffectPlayers;

        [Header("마스터 SFX 볼륨")]
        [SerializeField, Range(0f, 1.5f)] private float masterVolume = 0.9f;

        [Header("UI 및 진행 SFX")]
        [SerializeField] private AudioClip introGuideClip;
        [SerializeField] private AudioClip roundStartClip;
        [SerializeField] private AudioClip countdownTickClip;
        [SerializeField] private AudioClip countdownGoClip;
        [SerializeField] private AudioClip matchVictoryClip;

        [Header("게임플레이 SFX")]
        [SerializeField] private AudioClip bombTickClip;
        [SerializeField] private AudioClip slapSwingClip;
        [SerializeField] private AudioClip bombPassHitClip;
        [SerializeField] private float bombWarningThreshold = 5f;
        [SerializeField] private float minTickInterval = 0.16f;
        [SerializeField] private float maxTickInterval = 0.62f;

        [Header("사망 모션 SFX")]
        [SerializeField] private AudioClip explosionClip;
        [SerializeField] private AudioClip rocketChargeClip;
        [SerializeField] private AudioClip rocketLaunchClip;
        [SerializeField] private AudioClip drillSpinLoopClip;
        [SerializeField] private AudioClip drillHopClip;
        [SerializeField] private AudioClip drillSinkClip;
        [SerializeField] private AudioClip burnAppearClip;
        [SerializeField] private AudioClip burnLoopClip;
        [SerializeField] private AudioClip splitZoomClip;
        [SerializeField] private AudioClip sweatSplashClip;
        [SerializeField] private AudioClip thumbTriggerClip;
        [SerializeField] private AudioClip bodyCrackClip;
        [SerializeField] private AudioClip cartoonExplodeClip;

        private AudioSource sfxSource;
        private AudioSource loopSource;
        private AudioSource tickSource;

        private readonly List<AudioClip> runtimeProceduralClips = new List<AudioClip>(4);
        private AudioClip proceduralDrillSpin;
        private AudioClip proceduralBurnLoop;
        private AudioClip proceduralSweatSplash;
        private AudioClip proceduralBodyCrack;

        private BombPassPhase lastPhase = BombPassPhase.Idle;
        private int lastCountdownNumber = -1;
        private float tickTimer;
        private bool isDeathLoopActive;
        private bool isEliminationActive;
        private bool isDrillSpinRampActive;
        private float drillRampElapsed;

        private void Awake()
        {
            sfxSource = CreateAudioSource("BombPass_SfxSource", loop: false);
            loopSource = CreateAudioSource("BombPass_LoopSource", loop: true);
            tickSource = CreateAudioSource("BombPass_TickSource", loop: false);

            EnsureProceduralFallbacks();
            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            StopLoopAudio();
            StopTickAudio();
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

        private void Update()
        {
            if (isDrillSpinRampActive && loopSource != null && loopSource.isPlaying)
            {
                drillRampElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(drillRampElapsed / 2.0f);
                loopSource.pitch = Mathf.Lerp(0.75f, 2.35f, t * t);
            }

            if (controller == null)
                return;

            BombPassPhase phase = controller.CurrentPhase;
            UpdatePhaseTransitions(phase);
            UpdateCountdownTicks(phase);
            UpdateBombWarningTicks(phase);
        }

        private void UpdatePhaseTransitions(BombPassPhase phase)
        {
            if (phase == lastPhase)
                return;

            if (lastPhase == BombPassPhase.Countdown && phase == BombPassPhase.Playing)
            {
                PlayOneShot(countdownGoClip, 0.95f, 1.0f);
                tickTimer = 0f;
            }
            else if (lastPhase == BombPassPhase.RoundInterval && phase == BombPassPhase.Playing)
            {
                PlayOneShot(roundStartClip, 0.85f, 1.0f);
                tickTimer = 0f;
            }

            if (phase != BombPassPhase.Countdown)
                lastCountdownNumber = -1;

            if (phase != BombPassPhase.Playing)
                StopTickAudio();

            lastPhase = phase;
        }

        private void UpdateCountdownTicks(BombPassPhase phase)
        {
            if (phase != BombPassPhase.Countdown)
                return;

            int ceilSec = Mathf.CeilToInt(controller.PhaseRemainingTime);
            if (ceilSec > 0 && ceilSec != lastCountdownNumber)
            {
                lastCountdownNumber = ceilSec;
                float pitch = 1.0f + (3 - Mathf.Clamp(ceilSec, 1, 3)) * 0.08f;
                PlayOneShot(countdownTickClip, 0.9f, pitch);
            }
        }

        private void UpdateBombWarningTicks(BombPassPhase phase)
        {
            if (phase != BombPassPhase.Playing || isDeathLoopActive || isEliminationActive)
            {
                StopTickAudio();
                return;
            }

            if (controller.BombHolderId == BombPassMatchRules.InvalidParticipantId)
            {
                StopTickAudio();
                return;
            }

            float remaining = controller.BombRemainingTime;
            if (remaining <= 0.05f || remaining > bombWarningThreshold)
            {
                StopTickAudio();
                return;
            }

            tickTimer -= Time.deltaTime;
            if (tickTimer > 0f)
                return;

            float urgency = 1f - Mathf.Clamp01(remaining / Mathf.Max(0.1f, bombWarningThreshold));
            float interval = Mathf.Lerp(maxTickInterval, minTickInterval, urgency * urgency);
            float pitch = Mathf.Lerp(1.0f, 1.48f, urgency);
            float volume = Mathf.Lerp(0.55f, 0.95f, urgency);

            if (bombTickClip != null && tickSource != null)
            {
                tickSource.Stop();
                tickSource.clip = bombTickClip;
                tickSource.pitch = pitch;
                tickSource.volume = volume * masterVolume;
                tickSource.Play();
            }

            tickTimer = interval;
        }

        private void HandleIntroGuideShown()
        {
            PlayOneShot(introGuideClip, 0.85f, 1.0f);
        }

        private void HandleSlapSwing(BombPassParticipant attacker)
        {
            PlayOneShot(slapSwingClip, 0.65f, Random.Range(0.95f, 1.12f));
        }

        private void HandleBombPassed(BombPassParticipant from, BombPassParticipant to)
        {
            PlayOneShot(bombPassHitClip, 0.95f, Random.Range(0.94f, 1.08f));
        }

        private void HandleParticipantEliminated(BombPassParticipant eliminated, int rank)
        {
            isEliminationActive = true;
            StopTickAudio();
        }

        private void HandleMatchFinished(IReadOnlyList<BombPassRankingEntry> rankings)
        {
            isEliminationActive = false;
            StopLoopAudio();
            StopTickAudio();
            PlayOneShot(matchVictoryClip, 0.95f, 1.0f);
        }

        private void HandleDeathAudioCue(BombPassDeathAudioCue cue)
        {
            if (cue != BombPassDeathAudioCue.DeathSequenceEnded)
            {
                isEliminationActive = true;
                StopTickAudio();
            }

            switch (cue)
            {
                case BombPassDeathAudioCue.HeadPopExplode:
                    StopLoopAudio();
                    PlayOneShot(explosionClip, 1.0f, 1.0f);
                    break;

                case BombPassDeathAudioCue.RocketChargeStart:
                    StartLoopAudio(rocketChargeClip, 0.85f, 0.95f, isDrillRamp: false);
                    break;

                case BombPassDeathAudioCue.RocketLaunch:
                    StopLoopAudio();
                    PlayOneShot(rocketLaunchClip, 0.95f, 1.08f);
                    break;

                case BombPassDeathAudioCue.RocketFireworkExplode:
                    StopLoopAudio();
                    PlayOneShot(explosionClip, 1.0f, 1.18f);
                    break;

                case BombPassDeathAudioCue.DrillSpinStart:
                    StartLoopAudio(drillSpinLoopClip != null ? drillSpinLoopClip : proceduralDrillSpin, 0.8f, 0.75f, isDrillRamp: true);
                    break;

                case BombPassDeathAudioCue.DrillHop:
                    PlayOneShot(drillHopClip, 0.9f, 1.15f);
                    break;

                case BombPassDeathAudioCue.DrillSink:
                    StopLoopAudio();
                    PlayOneShot(drillSinkClip, 0.95f, 0.92f);
                    break;

                case BombPassDeathAudioCue.BurnGifAppear:
                    PlayOneShot(burnAppearClip, 0.85f, 1.0f);
                    break;

                case BombPassDeathAudioCue.BurnDissolveStart:
                    StartLoopAudio(burnLoopClip != null ? burnLoopClip : proceduralBurnLoop, 0.8f, 1.0f, isDrillRamp: false);
                    break;

                case BombPassDeathAudioCue.SplitZoomIn:
                    PlayOneShot(splitZoomClip, 0.9f, 1.05f);
                    break;

                case BombPassDeathAudioCue.SplitSweatSplash:
                    PlayOneShot(sweatSplashClip != null ? sweatSplashClip : proceduralSweatSplash, 0.95f, 1.0f);
                    break;

                case BombPassDeathAudioCue.SplitThumbTrigger:
                    PlayOneShot(thumbTriggerClip, 0.95f, 1.55f);
                    break;

                case BombPassDeathAudioCue.SplitBodyCrack:
                    PlayOneShot(bodyCrackClip != null ? bodyCrackClip : proceduralBodyCrack, 0.9f, 1.0f);
                    break;

                case BombPassDeathAudioCue.SplitCartoonExplode:
                    StopLoopAudio();
                    PlayOneShot(cartoonExplodeClip != null ? cartoonExplodeClip : explosionClip, 1.05f, 0.92f);
                    break;

                case BombPassDeathAudioCue.DeathSequenceEnded:
                    isEliminationActive = false;
                    StopLoopAudio();
                    StopTickAudio();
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

        private void StartLoopAudio(AudioClip clip, float volume, float pitch, bool isDrillRamp)
        {
            StopLoopAudio();
            if (clip == null || loopSource == null)
                return;

            isDeathLoopActive = true;
            isDrillSpinRampActive = isDrillRamp;
            drillRampElapsed = 0f;

            loopSource.clip = clip;
            loopSource.volume = volume * masterVolume;
            loopSource.pitch = pitch;
            loopSource.Play();
        }

        private void StopLoopAudio()
        {
            isDeathLoopActive = false;
            isDrillSpinRampActive = false;
            drillRampElapsed = 0f;
            if (loopSource != null && loopSource.isPlaying)
                loopSource.Stop();
        }

        private void StopTickAudio()
        {
            tickTimer = 0f;
            if (tickSource != null && tickSource.isPlaying)
                tickSource.Stop();
        }

        private AudioSource CreateAudioSource(string childName, bool loop)
        {
            GameObject child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            return source;
        }

        private void ResolveReferences()
        {
            if (controller == null)
                controller = FindAnyObjectByType<BombPassGameController>();

            if (deathEffectPlayers == null || deathEffectPlayers.Length == 0)
                deathEffectPlayers = FindObjectsByType<BombPassDeathEffectPlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        private void SubscribeEvents()
        {
            if (controller != null)
            {
                controller.IntroGuideShown -= HandleIntroGuideShown;
                controller.SlapSwingPerformed -= HandleSlapSwing;
                controller.BombPassed -= HandleBombPassed;
                controller.ParticipantEliminated -= HandleParticipantEliminated;
                controller.MatchFinished -= HandleMatchFinished;

                controller.IntroGuideShown += HandleIntroGuideShown;
                controller.SlapSwingPerformed += HandleSlapSwing;
                controller.BombPassed += HandleBombPassed;
                controller.ParticipantEliminated += HandleParticipantEliminated;
                controller.MatchFinished += HandleMatchFinished;
            }

            if (deathEffectPlayers != null)
            {
                for (int i = 0; i < deathEffectPlayers.Length; i++)
                {
                    if (deathEffectPlayers[i] == null)
                        continue;
                    deathEffectPlayers[i].AudioCueTriggered -= HandleDeathAudioCue;
                    deathEffectPlayers[i].AudioCueTriggered += HandleDeathAudioCue;
                }
            }
        }

        private void UnsubscribeEvents()
        {
            if (controller != null)
            {
                controller.IntroGuideShown -= HandleIntroGuideShown;
                controller.SlapSwingPerformed -= HandleSlapSwing;
                controller.BombPassed -= HandleBombPassed;
                controller.ParticipantEliminated -= HandleParticipantEliminated;
                controller.MatchFinished -= HandleMatchFinished;
            }

            if (deathEffectPlayers != null)
            {
                for (int i = 0; i < deathEffectPlayers.Length; i++)
                {
                    if (deathEffectPlayers[i] != null)
                        deathEffectPlayers[i].AudioCueTriggered -= HandleDeathAudioCue;
                }
            }
        }

        private void EnsureProceduralFallbacks()
        {
            if (drillSpinLoopClip == null && proceduralDrillSpin == null)
            {
                proceduralDrillSpin = CreateDrillSpinClip();
                runtimeProceduralClips.Add(proceduralDrillSpin);
            }

            if (burnLoopClip == null && proceduralBurnLoop == null)
            {
                proceduralBurnLoop = CreateBurnCrackleClip();
                runtimeProceduralClips.Add(proceduralBurnLoop);
            }

            if (sweatSplashClip == null && proceduralSweatSplash == null)
            {
                proceduralSweatSplash = CreateWaterDropClip();
                runtimeProceduralClips.Add(proceduralSweatSplash);
            }

            if (bodyCrackClip == null && proceduralBodyCrack == null)
            {
                proceduralBodyCrack = CreateBodyCrackClip();
                runtimeProceduralClips.Add(proceduralBodyCrack);
            }
        }

        private static AudioClip CreateDrillSpinClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.6f;
            int length = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / sampleRate;
                float carrier = Mathf.Sin(2f * Mathf.PI * 165f * t);
                float overtone = Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.45f;
                float pulse = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 14f * t);
                data[i] = (carrier + overtone) * pulse * 0.32f;
            }

            AudioClip clip = AudioClip.Create("Procedural_DrillSpin", length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateBurnCrackleClip()
        {
            const int sampleRate = 22050;
            const float duration = 1.2f;
            int length = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[length];
            var rng = new System.Random(104729);
            float lp = 0f;
            for (int i = 0; i < length; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.86f + white * 0.14f;
                float crackle = rng.NextDouble() > 0.992 ? (float)(rng.NextDouble() * 1.4 - 0.7) : 0f;
                data[i] = Mathf.Clamp(lp * 0.75f + crackle * 0.45f, -1f, 1f) * 0.5f;
            }

            AudioClip clip = AudioClip.Create("Procedural_BurnCrackle", length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateWaterDropClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.18f;
            int length = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[length];
            float phase = 0f;
            for (int i = 0; i < length; i++)
            {
                float u = (float)i / length;
                float freq = Mathf.Lerp(540f, 1520f, u * u);
                phase += 2f * Mathf.PI * freq / sampleRate;
                float env = Mathf.Sin(Mathf.Min(1f, u * 12f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 14f);
                data[i] = Mathf.Sin(phase) * env * 0.65f;
            }

            AudioClip clip = AudioClip.Create("Procedural_SweatDrop", length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateBodyCrackClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.52f;
            int length = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[length];
            var rng = new System.Random(7919);
            for (int i = 0; i < length; i++)
            {
                float u = (float)i / length;
                float t = (float)i / sampleRate;
                float buzz = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 420f, u) * t) * 0.25f;
                float snap = ((i % 1800) < 90) ? (float)(rng.NextDouble() * 2.0 - 1.0) * 0.65f : 0f;
                float env = Mathf.Lerp(0.35f, 1.0f, u);
                data[i] = Mathf.Clamp((buzz + snap) * env, -1f, 1f) * 0.55f;
            }

            AudioClip clip = AudioClip.Create("Procedural_BodyCrack", length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
