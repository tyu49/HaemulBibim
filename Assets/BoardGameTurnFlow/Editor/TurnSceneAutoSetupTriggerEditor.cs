#if UNITY_EDITOR
using HaemulBibim.TurnFlow;
using UnityEditor;
using UnityEngine;

namespace HaemulBibim.TurnFlow.Editor
{
    [CustomEditor(typeof(TurnSceneAutoSetupTrigger))]
    public sealed class TurnSceneAutoSetupTriggerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox(
                "이 씬은 초기 부트스트랩 상태입니다.\n아래 버튼을 1회 클릭하면 NGO 3.3.1 NetworkObject 프리팹과 16칸 턴 진행 씬이 자동 생성됩니다.",
                MessageType.Info);

            EditorGUILayout.Space(8);

            GUI.backgroundColor = new Color(0.32f, 0.80f, 0.50f);
            if (GUILayout.Button("TurnFlowScene & Prefabs 1클릭 빌드", GUILayout.Height(38)))
            {
                TurnFlowSetupWindow.BuildAllAssetsAndScenes(showCompletionDialog: true);
            }
            GUI.backgroundColor = Color.white;
        }
    }
}
#endif
