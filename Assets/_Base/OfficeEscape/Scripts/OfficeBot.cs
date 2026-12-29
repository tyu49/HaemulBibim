using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.OfficeEscape
{
    /// <summary>혼자 시험할 때의 상대. 켜진 버튼을 찾아가 누르고, 부장님이 오면 보이지 않는 곳으로 도망친다.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(OfficePlayer))]
    public sealed class OfficeBot : MonoBehaviour
    {
        private const float EyeHeight = 0.5f;

        // 얼마나 가까우면 도망칠지, 버튼을 누른 뒤 숨어 있는 시간, 다시 생각하는 간격
        private float fear, hideSeconds, thinkSeconds;
        private OfficePlayer player;
        private OfficePatrolMap map;
        private BossPatrol boss;
        private OfficeButton[] buttons;
        private OfficeButton goal;
        private int target;
        private int[] next;
        private float hideUntil, thinkAt;
        private Vector3 danger;

        public void Setup(OfficePatrolMap office, BossPatrol chaser)
        {
            player = GetComponent<OfficePlayer>();
            map = office;
            boss = chaser;
            buttons = map.GetComponentsInChildren<OfficeButton>();
            fear = Random.Range(2.6f, 3.8f);
            hideSeconds = Random.Range(0.8f, 2f);
            thinkSeconds = Random.Range(0.18f, 0.35f);
            target = map.NearestNode(transform.position);
            next = map.PathsTo(target, out _);
        }

        private void Update()
        {
            if (!player.IsWorking) return;
            if (Time.time >= thinkAt)
            {
                thinkAt = Time.time + thinkSeconds;
                Think();
            }
            Walk();
            if (!goal || !goal.IsReady || !player.CanTouch(goal, -0.3f)) return;
            player.PressButton();
            // 부장님이 달려올 이 자리에서 보이지 않는 곳으로 숨는다.
            danger = goal.Spot.position;
            hideUntil = Time.time + 0.6f + hideSeconds;
            goal = null;
        }

        private void Think()
        {
            bool chased = boss.Target == player;
            float distance = Vector3.Distance(boss.transform.position, transform.position);
            bool near = chased || distance < fear && Sees(boss.transform.position, transform.position);
            if (near) danger = boss.transform.position;
            if (near || Time.time < hideUntil)
            {
                goal = null;
                int refuge = Refuge();
                if (refuge >= 0) Head(refuge);
                return;
            }
            float best = float.PositiveInfinity;
            int[] paths = map.PathsTo(map.NearestNode(transform.position), out float[] length);
            goal = null;
            foreach (OfficeButton button in buttons)
            {
                if (!button.IsReady || Vector3.Distance(button.Spot.position, boss.transform.position) < 4f) continue;
                float cost = length[map.NearestNode(button.Spot.position)];
                if (cost >= best) continue;
                best = cost;
                goal = button;
            }
            if (goal) Head(map.NearestNode(goal.Spot.position));
        }

        private void Head(int node)
        {
            target = node;
            next = map.PathsTo(node, out _);
        }

        // 부장님에게서 멀어지는 길로 갈 수 있는, 부장님이 볼 수 없는 가장 가까운 칸
        private int Refuge()
        {
            int here = map.NearestNode(transform.position);
            float gap = Vector3.Distance(map.nodes[here].position, danger);
            float bossGap = Vector3.Distance(map.nodes[here].position, boss.transform.position);
            var queue = new Queue<int>();
            var seen = new HashSet<int> { here };
            queue.Enqueue(here);
            while (queue.Count > 0)
            {
                int node = queue.Dequeue();
                if (!Sees(danger, map.nodes[node].position) && !Sees(boss.transform.position, map.nodes[node].position)) return node;
                foreach (OfficePatrolMap.Link link in map.nodes[node].links)
                {
                    Vector3 way = map.nodes[link.to].position;
                    if (Vector3.Distance(way, danger) > gap * 0.75f && Vector3.Distance(way, boss.transform.position) > Mathf.Min(bossGap * 0.75f, 3f) && seen.Add(link.to)) queue.Enqueue(link.to);
                }
            }
            return -1;
        }

        // 부장님이 from에 서면 point가 보이는가
        private static bool Sees(Vector3 from, Vector3 point)
        {
            Vector3 way = point - from;
            from.y = EyeHeight;
            way.y = 0f;
            foreach (RaycastHit hit in Physics.RaycastAll(from, way.normalized, way.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.GetComponentInParent<OfficePlayer>() && !hit.collider.GetComponentInParent<BossPatrol>()) return false;
            return true;
        }

        private void Walk()
        {
            Vector3 here = transform.position;
            int node = map.NearestNode(here);
            Vector3 aim = goal && node == target ? goal.Spot.position : map.nodes[node].position;
            if (node != target)
            {
                Vector3 center = map.nodes[node].position, gate = map.GateBetween(node, next[node]), ahead = map.nodes[next[node]].position;
                bool passed = Vector3.Distance(here, ahead) < Vector3.Distance(center, ahead) - 0.1f || Vector3.Distance(here, center) < 0.25f;
                aim = !passed ? center : Vector3.Distance(here, gate) < 0.2f ? ahead : gate;
            }
            player.SetMove((aim - here) * 6f);
        }
    }
}
