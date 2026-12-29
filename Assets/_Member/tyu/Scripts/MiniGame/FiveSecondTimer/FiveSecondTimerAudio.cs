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

        public static FiveSecondTimerAudio Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            if (sfxSource == null)
                sfxSource = GetComponent<AudioSource>();
            if (sfxSource == null)
                sfxSource = gameObject.AddComponent<AudioSource>();

            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;

            if (tickLoopSource == null)
            {
                tickLoopSource = gameObject.AddComponent<AudioSource>();
                tickLoopSource.playOnAwake = false;
                tickLoopSource.loop = true;
                tickLoopSource.spatialBlend = 0f;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void PlayGuideOpen() => PlayClip(guideOpenClip, 0.7f);
        public void PlayReadyBuzzer() => PlayClip(buzzerReadyClip, 0.85f);
        public void PlayStopBuzzer() => PlayClip(buzzerStopClip, 0.9f);
        public void PlayCountdownTick() { }
        public void PlayCountdownGo() => PlayClip(countdownGoClip, 0.95f);
        public void PlayResultReveal() => PlayClip(resultRevealClip, 0.9f);
        public void PlayAllTied() => PlayClip(allTiedClip, 0.95f);
        public void PlayMatchEnd() => PlayClip(matchEndClip, 0.95f);

        public void StartPlayingTickLoop()
        {
            // 5초를 마음속으로 맞추는 게임이므로 진행 중 틱톡 사운드는 재생하지 않음
        }

        public void StopPlayingTickLoop()
        {
            if (tickLoopSource != null && tickLoopSource.isPlaying)
                tickLoopSource.Stop();
        }

        public void PlayBlackHole() => PlayClip(blackHoleClip, 0.9f);
        public void PlayRoadRollerFall() => PlayClip(roadRollerFallClip, 0.8f);
        public void PlayRoadRollerImpact() => PlayClip(roadRollerImpactClip, 1.0f);
        public void PlayAngelAscend() => PlayClip(angelAscendClip, 0.9f);
        public void PlayTruckWarning() => PlayClip(truckWarningClip, 0.85f);
        public void PlayTruckImpact() => PlayClip(truckImpactClip, 1.0f);
        public void PlayTruckScream() => PlayClip(truckScreamClip, 0.8f);

        public void StopAll()
        {
            if (sfxSource != null)
                sfxSource.Stop();
            StopPlayingTickLoop();
        }

        private void PlayClip(AudioClip clip, float volumeScale)
        {
            if (clip == null || sfxSource == null)
                return;

            sfxSource.PlayOneShot(clip, Mathf.Clamp01(masterVolume * volumeScale));
        }
    }
}
