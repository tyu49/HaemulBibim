using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Menu
{
    /// <summary>설정창의 음량 슬라이더와 전체 화면 스위치. 메인 메뉴와 보드가 같은 프리팹을 쓴다.</summary>
    public sealed class SettingsControls : MonoBehaviour
    {
        [SerializeField] private Slider master, music, effects;
        [SerializeField] private Toggle fullscreen;

        private void Awake()
        {
            Bind(master, AudioLevels.Kind.Master);
            Bind(music, AudioLevels.Kind.Music);
            Bind(effects, AudioLevels.Kind.Effects);
            fullscreen.onValueChanged.AddListener(SetFullscreen);
        }

        private void OnEnable()
        {
            master.SetValueWithoutNotify(AudioLevels.Get(AudioLevels.Kind.Master));
            music.SetValueWithoutNotify(AudioLevels.Get(AudioLevels.Kind.Music));
            effects.SetValueWithoutNotify(AudioLevels.Get(AudioLevels.Kind.Effects));
            fullscreen.isOn = Screen.fullScreen;
        }

        private void OnDisable() => PlayerPrefs.Save();

        private static void Bind(Slider slider, AudioLevels.Kind kind) =>
            slider.onValueChanged.AddListener(value => AudioLevels.Set(kind, value));

        private static void SetFullscreen(bool on)
        {
            if (on == Screen.fullScreen) return;
            if (on) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            else Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
        }
    }
}
