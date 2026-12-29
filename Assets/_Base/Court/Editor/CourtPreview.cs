using UnityEditor;
using UnityEditor.SceneManagement;

namespace HaemulBibim.Court.EditorTools
{
    /// <summary>10% 확률의 역전을 바로 재생하는 메뉴. 열어 둔 씬은 그대로 두고, Play를 끝내면 원래 상태로 돌아온다.</summary>
    [InitializeOnLoad]
    public static class CourtPreview
    {
        private const string Menu = "Tools/HaemulBibim/법원 10% 역전 보기";

        static CourtPreview()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem(Menu, priority = 30)]
        public static void Play()
        {
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(CourtBuilder.ScenePath);
            SessionState.SetBool(CourtGame.PreviewKey, true);
            EditorApplication.EnterPlaymode();
        }

        [MenuItem(Menu, true)]
        private static bool CanPlay() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            // 다음에 그냥 Play를 누르면 평소처럼 열어 둔 씬이 시작되게 한다.
            if (change != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(CourtGame.PreviewKey, false)) return;
            SessionState.EraseBool(CourtGame.PreviewKey);
            EditorSceneManager.playModeStartScene = null;
        }
    }
}
