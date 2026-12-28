using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 씬의 칸 목록. 네트워크에서는 칸을 이 배열의 번호로 주고받으므로 모든 PC에서 순서가 같아야 한다.
    /// 칸을 추가하거나 지웠으면 컴포넌트 메뉴의 "칸 다시 모으기"를 실행한다.
    /// </summary>
    public sealed class BoardGraph : MonoBehaviour
    {
        [SerializeField] private BoardPathNode[] nodes = new BoardPathNode[0];

        private Dictionary<BoardPathNode, int> indices;

        public int Count => nodes.Length;
        public BoardPathNode this[int index] => nodes[index];

        public int IndexOf(BoardPathNode node)
        {
            if (indices == null)
            {
                indices = new Dictionary<BoardPathNode, int>();
                for (int i = 0; i < nodes.Length; i++) indices[nodes[i]] = i;
            }

            return indices[node];
        }

        public int StartIndex => Mathf.Max(0, System.Array.FindIndex(nodes, n => n.IsStart));

        public int[][] BuildLinks()
        {
            var links = new int[nodes.Length][];
            for (int i = 0; i < nodes.Length; i++)
            {
                IReadOnlyList<BoardPathNode> next = nodes[i].Next;
                links[i] = new int[next.Count];
                for (int k = 0; k < next.Count; k++) links[i][k] = IndexOf(next[k]);
            }

            return links;
        }

#if UNITY_EDITOR
        [ContextMenu("칸 다시 모으기")]
        public void Collect()
        {
            nodes = GetComponentsInChildren<BoardPathNode>();
            System.Array.Sort(nodes, (a, b) => string.CompareOrdinal(a.name, b.name));
            indices = null;
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
