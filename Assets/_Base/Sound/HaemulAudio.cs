using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// A single 2D click channel survives panel closure and scene changes.
[DefaultExecutionOrder(-500)]
public sealed class HaemulAudio : MonoBehaviour
{
    public static GameAudioSet Clips { get; private set; }
    static HaemulAudio instance;
    AudioSource effects, menu;
    Selectable[] buffer = new Selectable[64];
    readonly HashSet<Button> buttons = new();
    readonly List<Button> expired = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        quietUntil = 0f;
        Clips = Resources.Load<GameAudioSet>("GameAudioSet");
        if (!Clips || instance) return;
        instance = new GameObject("Game Audio").AddComponent<HaemulAudio>();
        DontDestroyOnLoad(instance.gameObject);
        instance.effects = Channel(instance.gameObject);
        instance.menu = Channel(instance.gameObject, true, .32f);
        SceneManager.activeSceneChanged += instance.SceneChanged;
        instance.SceneChanged(default, SceneManager.GetActiveScene());
    }

    public static AudioSource Channel(GameObject owner, bool loop = false, float volume = 1f)
    {
        var source = owner.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.volume = volume;
        return source;
    }

    void SceneChanged(Scene before, Scene after)
    {
        menu.Stop();
        menu.clip = after.name switch
        {
            "MainMenu" => Clips.mainMenuMusic,
            "Lobby" => Clips.lobbyMusic,
            "BombTag" => Clips.bombMusic,
            "FiveTimer" => Clips.timerMusic,
            "ColorMemory" => Clips.memoryMusic,
            "HorseRace" => Clips.raceWaitMusic,
            _ => null
        };
        menu.volume = after.name switch { "Lobby" => .6f, "FiveTimer" or "ColorMemory" => .22f, _ => .32f };
        if (after.name == "MainMenu") AudioListener.pause = false;
        if (menu.clip) menu.Play();
    }

    // 씬이 자기 음악을 틀 때 공통 배경음을 끈다.
    public static void StopMusic()
    {
        if (instance) instance.menu.Stop();
    }

    public static void OneShot(AudioClip clip, float volume = .7f)
    {
        if (instance && clip) instance.effects.PlayOneShot(clip, volume);
    }

    static float quietUntil;

    // 거래 소리가 난 직후에는 동전 소리를 겹치지 않는다.
    public static void Transaction()
    {
        quietUntil = Time.unscaledTime + 1f;
        OneShot(Clips.transaction);
    }

    public static void Coin()
    {
        if (Time.unscaledTime < quietUntil) return;
        quietUntil = Time.unscaledTime + .15f;
        OneShot(Clips.coin, .4f);
    }

    public static void Click() => OneShot(Clips.uiClick, .6f);

    // Includes runtime-created buttons and keyboard/controller submits, without raycasting.
    void Update()
    {
        foreach (var button in buttons)
            if (!button || !button.isActiveAndEnabled) expired.Add(button);
        foreach (var button in expired)
        {
            if (button) button.onClick.RemoveListener(Click);
            buttons.Remove(button);
        }
        expired.Clear();
        if (Selectable.allSelectableCount > buffer.Length)
            Array.Resize(ref buffer, Selectable.allSelectableCount * 2);
        int count = Selectable.AllSelectablesNoAlloc(buffer);
        for (int i = 0; i < count; i++)
        {
            if (buffer[i] is Button button && buttons.Add(button))
                button.onClick.AddListener(Click);
            buffer[i] = null;
        }
    }

    void OnDestroy()
    {
        SceneManager.activeSceneChanged -= SceneChanged;
        foreach (var button in buttons)
            if (button) button.onClick.RemoveListener(Click);
        if (instance == this) instance = null;
    }
}
