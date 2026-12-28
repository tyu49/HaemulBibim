using UnityEngine;

namespace SoundSystem
{
    [DefaultExecutionOrder(-1000)]
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public sealed class AudioManager : MonoBehaviour
    {
        public AudioConfig config;
        public bool persistent = true;
        static AudioManager instance;
        AudioService service;
        AudioHandle music;
        SoundData currentMusic;
        public int ActiveCount => service?.Count ?? 0;
        public int PoolSize => service?.Capacity ?? 0;
        public static AudioManager Instance
        {
            get
            {
                if (!Application.isPlaying) return null;
                if (!instance)
                {
                    instance = FindAnyObjectByType<AudioManager>();
                    if (!instance) instance = new GameObject("Audio Manager").AddComponent<AudioManager>();
                    instance.Initialize();
                }
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        void Awake()
        {
            if (instance && instance != this) { enabled = false; return; }
            instance = this;
            Initialize();
        }

        void Initialize()
        {
            if (service != null) return;
            if (!config) config = Resources.Load<AudioConfig>("SoundSystem/AudioConfig");
            if (config && config.database) config.database.Rebuild();
            service = new AudioService(transform, config);
            if (persistent && !transform.parent) DontDestroyOnLoad(gameObject);
        }

        void Start()
        {
            if (config && config.saveVolumes && config.volumeParameters != null)
                foreach (string key in config.volumeParameters)
                    if (PlayerPrefs.HasKey("SoundSystem." + key))
                        SetVolume(key, PlayerPrefs.GetFloat("SoundSystem." + key));
        }

        public void SetVolume(string parameter, float linear)
        {
            if (!config || !config.mixer || string.IsNullOrEmpty(parameter)) return;
            linear = Mathf.Clamp01(linear);
            if (config.mixer.SetFloat(parameter, 20 * Mathf.Log10(Mathf.Max(.0001f, linear))) && config.saveVolumes)
                PlayerPrefs.SetFloat("SoundSystem." + parameter, linear);
        }

        void Update() => service?.Tick();
        void OnDestroy()
        {
            if (instance != this) return;
            service?.StopAll();
            instance = null;
        }

        public static SoundData Resolve(string id)
        {
            var manager = Instance;
            var sound = manager && manager.config && manager.config.database ? manager.config.database.Find(id) : null;
            if (!sound) Debug.LogWarning($"Missing or ambiguous sound ID: {id}");
            return sound;
        }

        public static AudioHandle Play(string id) => Play(Resolve(id));
        public static AudioHandle Play(string id, Vector3 position) => Play(Resolve(id), position);
        public static AudioHandle Play(SoundData data) => Play(data, Vector3.zero);
        public static AudioHandle Play(SoundData data, Vector3 position) =>
            data && Instance ? instance.service.Play(data, position) : default;
        public static AudioHandle PlayAttached(string id, Transform target) => PlayAttached(Resolve(id), target);
        public static AudioHandle PlayAttached(SoundData data, Transform target) =>
            data && target && Instance ? instance.service.Play(data, target.position, target) : default;

        internal AudioHandle Emit(SoundData data, Vector3 position, Transform target, PlaybackOverride settings,
            System.Action<bool> notify, float fade) => service.Play(data, position, target, settings, notify, fade);

        public void PlaySound(string id) => Play(id);
        public void StopAll() => service?.StopAll();
        public SoundData CurrentMusic => music.IsValid ? currentMusic : null;

        readonly System.Collections.Generic.List<AudioZone> zones = new System.Collections.Generic.List<AudioZone>();
        SoundData baseMusic;

        internal void SetZone(AudioZone zone, bool entered)
        {
            if (entered) zones.Add(zone);
            else if (!zones.Remove(zone)) return;
            AudioZone best = null;
            foreach (var candidate in zones)
                if (candidate && (!best || candidate.priority >= best.priority)) best = candidate;
            Transition(best ? best.sound : baseMusic, zone.crossfade);
        }

        public void PlayMusic(SoundData sound, float seconds)
        {
            baseMusic = sound;
            if (zones.Count == 0) Transition(sound, seconds);
        }

        void Transition(SoundData sound, float seconds)
        {
            if (CurrentMusic == sound) return;
            if (sound && service != null)
            {
                var next = service.Play(sound, Vector3.zero, fade: seconds);
                if (!next.IsValid) return;
                music.FadeOut(seconds);
                music = next;
            }
            else music.FadeOut(seconds);
            currentMusic = sound;
        }
    }
}
