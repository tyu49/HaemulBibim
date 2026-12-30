using System;
using UnityEngine;
using UnityEngine.Audio;

// 설정창의 전체·음악·효과음 음량을 게임의 모든 AudioSource에 적용하고 기기에 저장한다.
public sealed class AudioLevels : MonoBehaviour
{
    public enum Kind { Master, Music, Effects }

    // 슬라이더가 기본 위치일 때 각 장면에서 맞춰 둔 음량 그대로 들린다.
    private static readonly float[] Defaults = { 0.8f, 0.6f, 0.85f };
    private static readonly float[] values = new float[3];
    private const float LongClip = 15f, SweepSeconds = 0.25f;

    private AudioMixer mixer;
    private AudioMixerGroup music, effects;
    private float nextSweep;
    private static bool dirty;

    public static float Get(Kind kind) => values[(int)kind];

    public static void Set(Kind kind, float value)
    {
        values[(int)kind] = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(Key(kind), values[(int)kind]);
        dirty = true;
    }

    private static string Key(Kind kind) => "HaemulBibim.Volume." + kind;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        foreach (Kind kind in Enum.GetValues(typeof(Kind)))
            values[(int)kind] = Mathf.Clamp01(PlayerPrefs.GetFloat(Key(kind), Defaults[(int)kind]));
        DontDestroyOnLoad(new GameObject("Audio Levels", typeof(AudioLevels)));
    }

    private void Awake()
    {
        mixer = Resources.Load<AudioMixer>("GameMixer");
        if (!mixer) return;
        music = mixer.FindMatchingGroups("Master/Music")[0];
        effects = mixer.FindMatchingGroups("Master/Effects")[0];
    }

    // 믹서 값은 첫 프레임이 지나야 먹는다.
    private void Start() => dirty = true;

    private void LateUpdate()
    {
        if (dirty)
        {
            dirty = false;
            Apply();
        }
        if (Time.unscaledTime < nextSweep) return;
        nextSweep = Time.unscaledTime + SweepSeconds;
        Route();
    }

    private void Apply()
    {
        AudioListener.volume = Get(Kind.Master);
        if (!mixer) return;
        mixer.SetFloat("MusicVolume", Decibels(Kind.Music));
        mixer.SetFloat("EffectsVolume", Decibels(Kind.Effects));
    }

    private static float Decibels(Kind kind)
    {
        float gain = Get(kind) / Defaults[(int)kind] / Defaults[(int)Kind.Master];
        return Mathf.Clamp(20f * Mathf.Log10(Mathf.Max(gain, 0.0001f)), -80f, 20f);
    }

    // 실행 중에 만들어지는 소리도 많아서 주기적으로 나눠 담는다.
    private void Route()
    {
        if (!mixer) return;
        foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
        {
            AudioMixerGroup now = source.outputAudioMixerGroup;
            if (now && now != music && now != effects) continue;
            AudioMixerGroup wanted = IsMusic(source) ? music : effects;
            if (now != wanted) source.outputAudioMixerGroup = wanted;
        }
    }

    private static bool IsMusic(AudioSource source) =>
        (HaemulAudio.Clips ? HaemulAudio.Clips.IsMusic(source.clip) : source.clip && source.clip.length >= LongClip) ||
        source.name == "Star cut" ||
        source.name.IndexOf("Music", StringComparison.OrdinalIgnoreCase) >= 0 ||
        source.name.IndexOf("Bgm", StringComparison.OrdinalIgnoreCase) >= 0;

    private void OnApplicationQuit() => PlayerPrefs.Save();
}
