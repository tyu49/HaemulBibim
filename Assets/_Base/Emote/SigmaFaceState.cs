using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// BoardPlayer.controller의 SigmaFace 상태에 붙는다. 이 상태가 시작되면 얼굴 교체를 맡긴다.
    /// 컨트롤러에 있으므로 BoardPlayer를 쓰는 모든 캐릭터에서 따로 연결하지 않아도 동작한다.
    /// </summary>
    public sealed class SigmaFaceState : StateMachineBehaviour
    {
        [Tooltip("Head 뼈 아래에 그대로 붙는 얼굴")]
        [SerializeField] private GameObject facePrefab;
        [Tooltip("Hand.R 뼈 아래에 그대로 붙는 검지")]
        [SerializeField] private GameObject fingerPrefab;

        public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex) =>
            SigmaFaceSwap.Begin(animator, facePrefab, fingerPrefab, stateInfo.fullPathHash);
    }
}
