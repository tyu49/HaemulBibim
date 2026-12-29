using System;
using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.OfficeEscape
{
    /// <summary>
    /// 사무실 미로에서 걸을 수 있는 길. 값은 Source~/patrol.tsv에서 OfficeEscapeBuilder가 채운다.
    /// 모든 좌표는 이 오브젝트 기준이다.
    /// </summary>
    public sealed class OfficePatrolMap : MonoBehaviour
    {
        [Serializable]
        public struct Link
        {
            public int to;
            [Tooltip("두 칸 사이 통로의 위치. 칸 → 통로 → 칸으로 곧게 걸으면 가구에 걸리지 않는다.")]
            public Vector3 gate;
        }

        [Serializable]
        public struct Node
        {
            public Vector3 position;
            public Link[] links;
        }

        public Node[] nodes = Array.Empty<Node>();

        [Tooltip("상사가 기본으로 도는 칸 번호. 처음과 끝이 같다.")]
        public int[] route = Array.Empty<int>();

        [Tooltip("route에서 멈춰 두리번거릴 순서 번호. 기본값은 버튼 자리에 처음 닿을 때다.")]
        public int[] lookStops = Array.Empty<int>();

        [Tooltip("버튼을 누를 때 서는 자리. 앞(+Z)이 버튼 쪽이다.")]
        public Transform[] stations = Array.Empty<Transform>();

        /// <summary>버튼이 눌리면 stations 순서 번호를 알린다.</summary>
        public event Action<int> ButtonPressed;

        public void ReportButtonPressed(int station) => ButtonPressed?.Invoke(station);

        /// <summary>사무실에 있는 플레이어. OfficePlayer가 스스로 넣고 뺀다.</summary>
        public List<OfficePlayer> Players { get; } = new();

        /// <summary>이 오브젝트 기준 좌표에서 가장 가까운 칸 번호</summary>
        public int NearestNode(Vector3 position)
        {
            int best = 0;
            for (int i = 1; i < nodes.Length; i++)
                if ((nodes[i].position - position).sqrMagnitude < (nodes[best].position - position).sqrMagnitude) best = i;
            return best;
        }

        /// <summary>모든 칸에서 target번 칸으로 가는 가장 짧은 길. 돌려주는 값은 각 칸에서 다음에 갈 칸 번호다.</summary>
        public int[] PathsTo(int target, out float[] distance)
        {
            var next = new int[nodes.Length];
            var done = new bool[nodes.Length];
            distance = new float[nodes.Length];
            Array.Fill(distance, float.PositiveInfinity);
            distance[target] = 0f;
            next[target] = target;
            for (int round = 0; round < nodes.Length; round++)
            {
                int node = -1;
                for (int i = 0; i < nodes.Length; i++)
                    if (!done[i] && (node < 0 || distance[i] < distance[node])) node = i;
                done[node] = true;
                foreach (Link link in nodes[node].links)
                {
                    float length = distance[node] + Vector3.Distance(nodes[node].position, link.gate) + Vector3.Distance(link.gate, nodes[link.to].position);
                    if (length >= distance[link.to]) continue;
                    distance[link.to] = length;
                    next[link.to] = node;
                }
            }
            return next;
        }

        /// <summary>월드 좌표 from에서 길을 따라 가장 가까운 칸까지 간 뒤 goal로 가는 꺾이는 점들</summary>
        public Vector3[] WalkTo(Vector3 from, Vector3 goal)
        {
            int target = NearestNode(transform.InverseTransformPoint(goal));
            int node = NearestNode(transform.InverseTransformPoint(from));
            int[] next = PathsTo(target, out _);
            var points = new List<Vector3> { transform.TransformPoint(nodes[node].position) };
            for (; node != target; node = next[node])
            {
                points.Add(transform.TransformPoint(GateBetween(node, next[node])));
                points.Add(transform.TransformPoint(nodes[next[node]].position));
            }
            points.Add(goal);
            return points.ToArray();
        }

        public Vector3 GateBetween(int from, int to)
        {
            foreach (Link link in nodes[from].links)
                if (link.to == to) return link.gate;
            throw new ArgumentException($"{from}번 칸에서 {to}번 칸으로 바로 갈 수 없습니다.");
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Vector3 up = Vector3.up * 0.05f;
            Gizmos.color = new Color(0.2f, 0.8f, 1f);
            foreach (Node node in nodes)
                foreach (Link link in node.links)
                    Gizmos.DrawLine(node.position + up, link.gate + up);

            Gizmos.color = Color.red;
            foreach (int stop in lookStops)
                if (stop < route.Length) Gizmos.DrawWireSphere(nodes[route[stop]].position + up, 0.2f);
        }
#endif
    }
}
