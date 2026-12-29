using HaemulBibim.Tyu.MiniGame.Audio;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public sealed class FiveSecondTimerAudio : MonoBehaviour
    {
        [Header("볼륨 설정")]
        [Range(0f, 1f)] [SerializeField] private float masterVolume = 0.85f;
        [Range(0f, 1f)] [SerializeField] private float tickLoopVolume = 0.35f;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource tickLoopSource;

        [Header("게임 진행 효과음")]
        [SerializeField] private AudioClip guideOpenClip;
        [SerializeField] private AudioClip buzzerReadyClip;
        [SerializeField] private AudioClip buzzerStopClip;
        [SerializeField] private AudioClip countdownTickClip;
        [SerializeField] private AudioClip countdownGoClip;
        [SerializeField] private AudioClip tickTockClip;
        [SerializeField] private AudioClip resultRevealClip;
        [SerializeField] private AudioClip allTiedClip;
        [SerializeField] private AudioClip matchEndClip;

        [Header("데스모션 효과음")]
        [SerializeField] private AudioClip blackHoleClip;
        [SerializeField] private AudioClip roadRollerFallClip;
        [SerializeField] private AudioClip roadRollerImpactClip;
        [SerializeField] private AudioClip angelAscendClip;
        [SerializeField] private AudioClip truckWarningClip;
        [SerializeField] private AudioClip truckImpactClip;
        [SerializeField] private AudioClip truckScreamClip;

        private MiniGameAudioChannel channel;

        public static FiveSecondTimerAudio Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            EnsureChannel();

            // 기존 씬 직렬화 AudioSource가 켜져 자동 재생되지 않도록 정리
            if (sfxSource == null)
                sfxSource = GetComponent<AudioSource>();

            if (sfxSource != null)
            {
                sfxSource.playOnAwake = false;
                sfxSource.spatialBlend = 0f;
            }

            if (tickLoopSource != null)
            {
                tickLoopSource.playOnAwake = false;
                tickLoopSource.loop = true;
                tickLoopSource.spatialBlend = 0f;
            }
        }

        private void OnDisable()
        {
            channel?.StopAllImmediate();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void PlayGuideOpen() => PlaySfx(guideOpenClip, 0.75f, 1.0f, maxDuration: 1.4f);
        public void PlayReadyBuzzer() => PlaySfx(buzzerReadyClip, 0.85f, 1.0f, maxDuration: 0.65f);
        public void PlayStopBuzzer() => PlaySfx(buzzerStopClip, 0.9f, 1.0f, maxDuration: 0.55f);

        public void PlayCountdownTick(int remainingSec = 3)
        {
            float pitch = 1.0f + (3 - Mathf.Clamp(remainingSec, 1, 3)) * 0.08f;
            PlaySfx(countdownTickClip, 0.88f, pitch, maxDuration: 0.65f);
        }

        public void PlayCountdownGo() => PlaySfx(countdownGoClip, 0.95f, 1.0f, maxDuration: 1.2f);
        public void PlayResultReveal() => PlaySfx(resultRevealClip, 0.9f, 1.0f, maxDuration: 1.0f);
        public void PlayAllTied() => PlaySfx(allTiedClip, 0.92f, 1.0f, maxDuration: 0.9f);

        public void PlayMatchEnd()
        {
            StopDefeatAudio(0.15f);
            PlaySfx(matchEndClip, 0.92f, 1.0f, maxDuration: 3.5f, fadeOut: 0.45f);
        }

        public void StartPlayingTickLoop()
        {
            // 5초를 마음속으로 맞추는 게임이므로 진행 중 틱톡 사운드는 재생하지 않음
        }

        public void StopPlayingTickLoop()
        {
            if (tickLoopSource != null && tickLoopSource.isPlaying)
                tickLoopSource.Stop();
            channel?.StopTickAudio();
        }

        public void PlayBlackHole() => PlayDeathSfx(blackHoleClip, 0.9f, 1.0f, maxDuration: 2.8f, fadeOut: 0.35f);
        public void PlayRoadRollerFall() => PlayDeathSfx(roadRollerFallClip, 0.82f, 1.0f, maxDuration: 1.6f, fadeOut: 0.15f);

        public void PlayRoadRollerImpact()
        {
            StopDefeatAudio(0.05f);
            PlayDeathSfx(roadRollerImpactClip, 1.0f, 1.0f, maxDuration: 2.0f, fadeOut: 0.3f);
        }

        public void PlayAngelAscend() => PlayDeathSfx(angelAscendClip, 0.85f, 1.0f, maxDuration: 3.8f, fadeOut: 0.5f);
        public void PlayTruckWarning() => PlayDeathSfx(truckWarningClip, 0.85f, 1.0f, maxDuration: 2.2f, fadeOut: 0.2f);

        public void PlayTruckImpact()
        {
            StopDefeatAudio(0.05f);
            PlayDeathSfx(truckImpactClip, 1.0f, 1.0f, maxDuration: 0.9f, fadeOut: 0.12f);
        }

        public void PlayTruckScream() => PlayDeathSfx(truckScreamClip, 0.78f, 1.0f, maxDuration: 2.5f, fadeOut: 0.4f);

        public void StopDefeatAudio(float fadeOutSeconds = 0.25f)
        {
            channel?.StopDeathAudio(fadeOutSeconds);
        }

        public void StopAll()
        {
            channel?.StopAll(0.15f);
            StopPlayingTickLoop();
        }

        private void EnsureChannel()
        {
            if (channel == null)
                channel = GetComponent<MiniGameAudioChannel>();

            if (channel == null)
                channel = gameObject.AddComponent<MiniGameAudioChannel>();

            channel.Initialize();
        }

        private void PlaySfx(AudioClip clip, float volumeScale, float pitch, float maxDuration = 0f, float fadeOut = 0.08f)
        {
            if (clip == null)
                return;

            EnsureChannel();
            channel.PlaySfx(clip, Mathf.Clamp01(masterVolume * volumeScale), pitch, maxDuration, fadeOut);
        }

        private void PlayDeathSfx(AudioClip clip, float volumeScale, float pitch, float maxDuration = 0f, float fadeOut = 0.22f)
        {
            if (clip == null)
                return;

            EnsureChannel();
            channel.PlayDeathSfx(clip, Mathf.Clamp01(masterVolume * volumeScale), pitch, maxDuration, fadeOut);
        }
    }
}
