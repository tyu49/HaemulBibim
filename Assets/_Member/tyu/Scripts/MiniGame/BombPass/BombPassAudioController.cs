using System.Collections.Generic;
using HaemulBibim.Tyu.MiniGame.Audio;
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

        private MiniGameAudioChannel channel;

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

        private AudioSource lastSlapVoice, warningVoice;
        private bool warningPlayed;
        private float lastSlapTime = -10f;

        private void Awake()
        {
            EnsureChannel();
            EnsureProceduralFallbacks();
            ResolveReferences();
        }

        private void OnEnable()
        {
            EnsureChannel();
            ResolveReferences();
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            StopAllAudioImmediate();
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
            if (isDrillSpinRampActive && channel != null && channel.DeathLoopSource != null && channel.DeathLoopSource.isPlaying)
            {
                drillRampElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(drillRampElapsed / 2.0f);
                channel.DeathLoopSource.pitch = Mathf.Lerp(0.75f, 2.35f, t * t);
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

            if (phase == BombPassPhase.Countdown || phase == BombPassPhase.Playing)
            {
                isEliminationActive = false;
                isDeathLoopActive = false;
                isDrillSpinRampActive = false;
                channel?.StopDeathAudio(0.18f);
            }

            if (lastPhase == BombPassPhase.Countdown && phase == BombPassPhase.Playing)
            {
                PlaySfx(countdownGoClip, 0.95f, 1.0f, maxDuration: 1.2f);
                tickTimer = 0f;
            }
            else if (lastPhase == BombPassPhase.RoundInterval && phase == BombPassPhase.Playing)
            {
                PlaySfx(roundStartClip, 0.85f, 1.0f, maxDuration: 1.0f);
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
                PlaySfx(countdownTickClip, 0.9f, pitch, maxDuration: 0.65f);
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

            var warning = HaemulAudio.Clips.bombWarning;
            if (!warningPlayed && warning && remaining <= warning.length)
            {
                warningPlayed = true;
                warningVoice = PlaySfx(warning, .74f, 1f, remaining);
            }
            tickTimer -= Time.deltaTime;
            if (tickTimer > 0f)
                return;

            float urgency = 1f - Mathf.Clamp01(remaining / Mathf.Max(0.1f, bombWarningThreshold));
            float interval = Mathf.Lerp(maxTickInterval, minTickInterval, urgency * urgency);
            float pitch = Mathf.Lerp(1.0f, 1.48f, urgency);
            float volume = Mathf.Lerp(0.55f, 0.95f, urgency);

            if (bombTickClip != null && channel != null)
                channel.PlayTick(bombTickClip, Mathf.Clamp01(volume * masterVolume), pitch, maxDuration: 0.16f, fadeOut: 0.03f);

            tickTimer = interval;
        }

        private void HandleIntroGuideShown()
        {
            PlaySfx(introGuideClip, 0.85f, 1.0f, maxDuration: 1.2f);
        }

        private void HandleSlapSwing(BombPassParticipant attacker)
        {
            lastSlapTime = Time.unscaledTime;
            lastSlapVoice = PlaySfx(slapSwingClip, 0.72f, Random.Range(0.96f, 1.10f), maxDuration: 0.35f, fadeOut: 0.05f);
        }

        private void HandleBombPassed(BombPassParticipant from, BombPassParticipant to)
        {
            // 같은 타격 프레임에 슬랩 스윙음이 겹치면 즉시 끊어 이중 재생을 방지한다.
            if (lastSlapVoice != null && (Time.unscaledTime - lastSlapTime) <= 0.06f)
                channel?.StopVoice(lastSlapVoice, 0.02f);

            PlaySfx(bombPassHitClip, 0.95f, Random.Range(0.95f, 1.06f), maxDuration: 0.55f, fadeOut: 0.08f);
        }

        private void HandleParticipantEliminated(BombPassParticipant eliminated, int rank)
        {
            isEliminationActive = true;
            StopTickAudio();
            if (Random.value < .35f) PlaySfx(HaemulAudio.Clips.randomDeath, .68f, 1f);
        }

        private void HandleMatchFinished(IReadOnlyList<BombPassRankingEntry> rankings)
        {
            isEliminationActive = false;
            isDeathLoopActive = false;
            isDrillSpinRampActive = false;
            channel?.StopDeathAudio(0.2f);
            StopTickAudio();
            PlaySfx(matchVictoryClip, 0.92f, 1.0f, maxDuration: 3.5f, fadeOut: 0.45f);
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
                    StopDeathAudio(0.05f);
                    PlayDeathSfx(explosionClip, 0.95f, 1.0f, maxDuration: 1.8f, fadeOut: 0.25f);
                    break;

                case BombPassDeathAudioCue.RocketChargeStart:
                    StartLoopAudio(rocketChargeClip, 0.8f, 0.95f, isDrillRamp: false);
                    break;

                case BombPassDeathAudioCue.RocketLaunch:
                    StopDeathAudio(0.05f);
                    PlayDeathSfx(rocketLaunchClip, 0.9f, 1.08f, maxDuration: 2.4f, fadeOut: 0.3f);
                    break;

                case BombPassDeathAudioCue.RocketFireworkExplode:
                    StopDeathAudio(0.08f);
                    PlayDeathSfx(explosionClip, 0.98f, 1.18f, maxDuration: 2.0f, fadeOut: 0.3f);
                    break;

                case BombPassDeathAudioCue.DrillSpinStart:
                    StartLoopAudio(drillSpinLoopClip != null ? drillSpinLoopClip : proceduralDrillSpin, 0.78f, 0.75f, isDrillRamp: true);
                    break;

                case BombPassDeathAudioCue.DrillHop:
                    PlayDeathSfx(drillHopClip, 0.9f, 1.12f, maxDuration: 0.45f, fadeOut: 0.06f);
                    break;

                case BombPassDeathAudioCue.DrillSink:
                    StopDeathAudio(0.08f);
                    PlayDeathSfx(drillSinkClip, 0.9f, 0.92f, maxDuration: 1.8f, fadeOut: 0.25f);
                    break;

                case BombPassDeathAudioCue.BurnGifAppear:
                    PlayDeathSfx(burnAppearClip, 0.85f, 1.0f, maxDuration: 0.8f, fadeOut: 0.1f);
                    break;

                case BombPassDeathAudioCue.BurnDissolveStart:
                    StartLoopAudio(burnLoopClip != null ? burnLoopClip : proceduralBurnLoop, 0.75f, 1.0f, isDrillRamp: false);
                    break;

                case BombPassDeathAudioCue.SplitZoomIn:
                    PlayDeathSfx(splitZoomClip, 0.88f, 1.05f, maxDuration: 1.4f, fadeOut: 0.2f);
                    break;

                case BombPassDeathAudioCue.SplitSweatSplash:
                    PlayDeathSfx(sweatSplashClip != null ? sweatSplashClip : proceduralSweatSplash, 0.9f, 1.0f, maxDuration: 0.4f, fadeOut: 0.05f);
                    break;

                case BombPassDeathAudioCue.SplitThumbTrigger:
                    PlayDeathSfx(thumbTriggerClip, 0.95f, 1.4f, maxDuration: 0.3f, fadeOut: 0.04f);
                    break;

                case BombPassDeathAudioCue.SplitBodyCrack:
                    PlayDeathSfx(bodyCrackClip != null ? bodyCrackClip : proceduralBodyCrack, 0.88f, 1.0f, maxDuration: 0.7f, fadeOut: 0.08f);
                    break;

                case BombPassDeathAudioCue.SplitCartoonExplode:
                    StopDeathAudio(0.05f);
                    PlayDeathSfx(cartoonExplodeClip != null ? cartoonExplodeClip : explosionClip, 1.0f, 0.92f, maxDuration: 2.0f, fadeOut: 0.3f);
                    break;

                case BombPassDeathAudioCue.DeathSequenceEnded:
                    isEliminationActive = false;
                    isDeathLoopActive = false;
                    isDrillSpinRampActive = false;
                    drillRampElapsed = 0f;
                    StopDeathAudio(0.25f);
                    StopTickAudio();
                    break;
            }
        }

        private AudioSource PlaySfx(AudioClip clip, float volume, float pitch, float maxDuration = 0f, float fadeOut = 0.08f)
        {
            if (clip == null || channel == null)
                return null;

            return channel.PlaySfx(clip, Mathf.Clamp01(volume * masterVolume), pitch, maxDuration, fadeOut);
        }

        private AudioSource PlayDeathSfx(AudioClip clip, float volume, float pitch, float maxDuration = 0f, float fadeOut = 0.2f)
        {
            if (clip == null || channel == null)
                return null;

            return channel.PlayDeathSfx(clip, Mathf.Clamp01(volume * masterVolume), pitch, maxDuration, fadeOut);
        }

        private void StartLoopAudio(AudioClip clip, float volume, float pitch, bool isDrillRamp)
        {
            StopDeathAudio(0.05f);
            if (clip == null || channel == null)
                return;

            isDeathLoopActive = true;
            isDrillSpinRampActive = isDrillRamp;
            drillRampElapsed = 0f;
            channel.StartDeathLoop(clip, Mathf.Clamp01(volume * masterVolume), pitch);
        }

        private void StopDeathAudio(float fadeOutSeconds)
        {
            isDeathLoopActive = false;
            isDrillSpinRampActive = false;
            drillRampElapsed = 0f;
            channel?.StopDeathAudio(fadeOutSeconds);
        }

        private void StopTickAudio()
        {
            tickTimer = 0f;
            if (warningVoice && warningVoice.isPlaying) channel?.StopVoice(warningVoice, .03f);
            warningVoice = null;
            warningPlayed = false;
            channel?.StopTickAudio();
        }

        private void StopAllAudioImmediate()
        {
            isDeathLoopActive = false;
            isDrillSpinRampActive = false;
            drillRampElapsed = 0f;
            tickTimer = 0f;
            StopTickAudio();
            channel?.StopAllImmediate();
        }

        private void EnsureChannel()
        {
            if (channel == null)
                channel = GetComponent<MiniGameAudioChannel>();

            if (channel == null)
                channel = gameObject.AddComponent<MiniGameAudioChannel>();

            channel.Initialize();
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
            int seamSamples = Mathf.Min(256, length / 8);

            for (int i = 0; i < length; i++)
            {
                float t = (float)i / sampleRate;
                float carrier = Mathf.Sin(2f * Mathf.PI * 165f * t);
                float overtone = Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.42f;
                float pulse = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 15f * t);
                float seamEnv = 1f;
                if (i < seamSamples)
                    seamEnv = (float)i / seamSamples;
                else if (i > length - seamSamples)
                    seamEnv = (float)(length - i) / seamSamples;

                data[i] = (carrier + overtone) * pulse * seamEnv * 0.28f;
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
            int seamSamples = Mathf.Min(512, length / 8);

            for (int i = 0; i < length; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.88f + white * 0.12f;
                float crackle = rng.NextDouble() > 0.994 ? (float)(rng.NextDouble() * 1.1 - 0.55) : 0f;
                float seamEnv = 1f;
                if (i < seamSamples)
                    seamEnv = (float)i / seamSamples;
                else if (i > length - seamSamples)
                    seamEnv = (float)(length - i) / seamSamples;

                data[i] = Mathf.Clamp((lp * 0.7f + crackle * 0.4f) * seamEnv, -1f, 1f) * 0.45f;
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
                data[i] = Mathf.Sin(phase) * env * 0.6f;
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
                data[i] = Mathf.Clamp((buzz + snap) * env, -1f, 1f) * 0.52f;
            }

            AudioClip clip = AudioClip.Create("Procedural_BodyCrack", length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
