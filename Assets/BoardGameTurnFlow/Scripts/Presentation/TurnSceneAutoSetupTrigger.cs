using UnityEngine;

namespace HaemulBibim.TurnFlow
{
    /// <summary>
    /// 패키지 임포트 직후 TurnFlowScene을 아직 에디터 빌더로 굽기 전에 열었을 때 안내를 표시합니다.
    /// Tools > HaemulBibim > Turn Flow Setup에서 1회 빌드하면 정식 씬으로 교체됩니다.
    /// </summary>
    public sealed class TurnSceneAutoSetupTrigger : MonoBehaviour
    {
        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(40, 40, 640, 170), GUI.skin.box);
            GUILayout.Label("HaemulBibim Turn Flow 패키지 초기 안내");
            GUILayout.Space(8);
            GUILayout.Label("Unity 6.7.1 + NGO 3.3.1 NetworkObject의 고유 해시(GlobalObjectIdHash)를 생성하기 위해");
            GUILayout.Label("상단 메뉴 [Tools > HaemulBibim > Build Turn Flow Scene & Prefabs]를 1회 실행해 주세요.");
            GUILayout.Space(6);
            GUILayout.Label("또는 Hierarchy에서 이 오브젝트(TurnFlowSetupGuide)를 선택하고 Inspector의 빌드 버튼을 누르세요.");
            GUILayout.EndArea();
        }
    }
}
