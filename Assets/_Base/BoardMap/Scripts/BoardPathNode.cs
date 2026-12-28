using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 보드 칸 하나의 길 정보. 칸의 종류와 이벤트는 같은 오브젝트의 BoardTile이 갖고,
    /// 여기에는 "다음에 갈 수 있는 칸"만 저장한다. next가 2개 이상이면 갈림길이다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BoardPathNode : MonoBehaviour
    {
        [Header("다음 칸 (2개 이상이면 갈림길)")]
        [SerializeField] private List<BoardPathNode> next = new List<BoardPathNode>();

        [Header("말이 서는 위치")]
        [SerializeField] private Transform standPoint;

        [Header("시작 칸 여부")]
        [SerializeField] private bool isStart;

        [Header("특수 칸과 연결된 건물 (없으면 비움)")]
        [SerializeField] private Transform landmark;

        public IReadOnlyList<BoardPathNode> Next => next;
        public Transform StandPoint => standPoint != null ? standPoint : transform;
        public bool IsStart => isStart;
        public bool IsBranch => next.Count > 1;
        public Transform Landmark => landmark;

#if UNITY_EDITOR
        // 씬 뷰에서 길 연결을 확인하기 위한 표시. 갈림길은 빨간색으로 그린다.
        private void OnDrawGizmos()
        {
            Gizmos.color = IsBranch ? Color.red : Color.white;
            Vector3 from = StandPoint.position + Vector3.up * 0.3f;

            foreach (BoardPathNode node in next)
            {
                if (node == null) continue;

                Vector3 to = node.StandPoint.position + Vector3.up * 0.3f;
                Gizmos.DrawLine(from, to);
                Gizmos.DrawSphere(Vector3.Lerp(from, to, 0.7f), 0.2f);
            }

            if (!isStart) return;

            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(from, 2f);
        }
#endif
    }
}
