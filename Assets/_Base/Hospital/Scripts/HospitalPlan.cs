using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace HaemulBibim.Hospital
{
    /// <summary>
    /// HospitalPlan.txt에서 읽은 병동의 구조. 어디를 걸을 수 있고 어디가 보이는지, 어떻게 가야 하는지를 답한다.
    /// 위치는 모두 (x, z)를 담은 Vector2다. 콜라이더를 쓰지 않으므로 서버와 클라이언트가 늘 같은 답을 얻는다.
    /// </summary>
    public sealed class HospitalPlan
    {
        public const float Cell = 2.4f, Wall = 0.16f, DoorWidth = 1.2f;
        private const float Step = 0.3f, WalkerRadius = 0.32f;

        public readonly struct Item
        {
            public readonly string Kind;
            public readonly Vector2 Position;
            public readonly float Yaw;

            public Item(string kind, Vector2 position, float yaw)
            {
                Kind = kind;
                Position = position;
                Yaw = yaw;
            }

            public Vector2 Forward => new(Mathf.Sin(Yaw * Mathf.Deg2Rad), Mathf.Cos(Yaw * Mathf.Deg2Rad));
        }

        private readonly struct Block
        {
            public readonly Vector2 Min, Max;
            public readonly bool IsTall;

            public Block(Vector2 center, Vector2 half, bool isTall)
            {
                Min = center - half;
                Max = center + half;
                IsTall = isTall;
            }
        }

        // 부딪히는 가구의 절반 크기(x, z)와 시야를 가리는지
        private static readonly Dictionary<string, (Vector2 half, bool tall)> Solids = new()
        {
            ["bed"] = (new Vector2(0.44f, 0.98f), false), ["gurney"] = (new Vector2(0.33f, 0.92f), false), ["screen"] = (new Vector2(0.76f, 0.08f), true),
            ["wheelchair"] = (new Vector2(0.32f, 0.36f), false), ["trolley"] = (new Vector2(0.3f, 0.23f), false), ["cabinet"] = (new Vector2(0.58f, 0.22f), true),
            ["desk"] = (new Vector2(0.75f, 0.36f), false), ["optable"] = (new Vector2(0.42f, 0.98f), false), ["bench"] = (new Vector2(0.8f, 0.24f), false), ["locker"] = (new Vector2(0.38f, 0.29f), true)
        };

        private readonly List<Block> blocks = new();
        private readonly List<Vector2> doorways = new();
        private readonly Dictionary<string, List<Item>> items = new();
        private readonly bool[] walkable;
        private readonly int width, height;
        // 길 찾기를 할 때마다 새로 만들지 않는다.
        private readonly float[] cost;
        private readonly int[] from, stamp;
        private readonly List<(float key, int node)> heap = new();
        private readonly List<Vector2> raw = new();
        private int search;

        public Vector2 Size { get; }
        public IReadOnlyList<Vector2> Doorways => doorways;
        /// <summary>파일에 적힌 순서 그대로의 모든 물건</summary>
        public List<Item> All { get; } = new();
        public IReadOnlyList<Item> Of(string kind) => items.TryGetValue(kind, out List<Item> found) ? found : Array.Empty<Item>();

        public HospitalPlan(string text)
        {
            string[] lines = text.Replace("\r", string.Empty).Split('\n');
            int first = Array.IndexOf(lines, "map") + 1, last = Array.IndexOf(lines, "end");
            int rows = (last - first) / 2, columns = lines[first].Length / 3;
            Size = new Vector2(columns, rows) * Cell;

            for (int r = 0; r <= rows; r++)
                for (int c = 0; c < columns; c++)
                    AddWall(lines[first + r * 2][c * 3 + 1], new Vector2((c + 0.5f) * Cell, (rows - r) * Cell), Vector2.right);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c <= columns; c++)
                    AddWall(lines[first + r * 2 + 1][c * 3], new Vector2(c * Cell, (rows - r - 0.5f) * Cell), Vector2.up);

            for (int i = last + 1; i < lines.Length; i++)
            {
                if (lines[i].Length == 0 || lines[i][0] == '#') continue;
                string[] words = lines[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                float Number(int index) => float.Parse(words[index], CultureInfo.InvariantCulture);
                var item = new Item(words[0], new Vector2(Number(1), rows - Number(2)) * Cell, Number(3));
                All.Add(item);
                if (!items.TryGetValue(item.Kind, out List<Item> list)) items[item.Kind] = list = new List<Item>();
                list.Add(item);
                if (!Solids.TryGetValue(item.Kind, out (Vector2 half, bool tall) solid)) continue;
                bool turned = Mathf.RoundToInt(item.Yaw / 90f) % 2 != 0;
                blocks.Add(new Block(item.Position, turned ? new Vector2(solid.half.y, solid.half.x) : solid.half, solid.tall));
            }

            width = Mathf.CeilToInt(Size.x / Step);
            height = Mathf.CeilToInt(Size.y / Step);
            walkable = new bool[width * height];
            cost = new float[walkable.Length];
            from = new int[walkable.Length];
            stamp = new int[walkable.Length];
            for (int i = 0; i < walkable.Length; i++) walkable[i] = IsFree(CenterOf(i), WalkerRadius);
        }

        private void AddWall(char mark, Vector2 center, Vector2 along)
        {
            if (mark is ' ') return;
            var across = new Vector2(along.y, along.x);
            if (mark != 'd')
            {
                blocks.Add(new Block(center, along * ((Cell + Wall) / 2f) + across * (Wall / 2f), true));
                return;
            }
            doorways.Add(center);
            float side = (Cell + Wall - DoorWidth) / 2f;
            for (int s = -1; s <= 1; s += 2)
                blocks.Add(new Block(center + along * (s * (DoorWidth + side) / 2f), along * (side / 2f) + across * (Wall / 2f), true));
        }

        // ---------- 걷기 ----------

        public bool IsFree(Vector2 point, float radius)
        {
            if (point.x < radius || point.y < radius || point.x > Size.x - radius || point.y > Size.y - radius) return false;
            foreach (Block block in blocks)
                if ((point - Nearest(block, point)).sqrMagnitude < radius * radius) return false;
            return true;
        }

        /// <summary>벽과 가구에 막히면 미끄러지며 움직인 뒤의 위치</summary>
        public Vector2 Move(Vector2 start, Vector2 delta, float radius)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / 0.1f));
            Vector2 point = start;
            for (int i = 0; i < steps; i++) point = PushOut(point + delta / steps, radius);
            return point;
        }

        private Vector2 PushOut(Vector2 point, float radius)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                bool touched = false;
                foreach (Block block in blocks)
                {
                    Vector2 nearest = Nearest(block, point), away = point - nearest;
                    float distance = away.magnitude;
                    if (distance >= radius) continue;
                    touched = true;
                    if (distance > 0.0001f) point = nearest + away / distance * radius;
                    else
                    {
                        // 안에 들어가 버렸으면 가장 가까운 면으로 나온다.
                        float left = point.x - block.Min.x, right = block.Max.x - point.x, down = point.y - block.Min.y, up = block.Max.y - point.y;
                        float least = Mathf.Min(Mathf.Min(left, right), Mathf.Min(down, up));
                        if (least == left) point.x = block.Min.x - radius;
                        else if (least == right) point.x = block.Max.x + radius;
                        else if (least == down) point.y = block.Min.y - radius;
                        else point.y = block.Max.y + radius;
                    }
                }
                if (!touched) break;
            }
            return new Vector2(Mathf.Clamp(point.x, radius, Size.x - radius), Mathf.Clamp(point.y, radius, Size.y - radius));
        }

        private static Vector2 Nearest(Block block, Vector2 point) => new(Mathf.Clamp(point.x, block.Min.x, block.Max.x), Mathf.Clamp(point.y, block.Min.y, block.Max.y));

        /// <summary>두 점 사이를 가리는 것이 없는지. 침대처럼 낮은 가구는 넘어다 보인다.</summary>
        public bool CanSee(Vector2 a, Vector2 b) => IsClear(a, b, 0f, true);

        /// <summary>몸이 지나갈 만큼 곧게 뚫려 있는지</summary>
        public bool CanWalk(Vector2 a, Vector2 b) => IsClear(a, b, WalkerRadius - 0.02f, false);

        private bool IsClear(Vector2 a, Vector2 b, float margin, bool tallOnly)
        {
            Vector2 way = b - a;
            foreach (Block block in blocks)
            {
                if (tallOnly && !block.IsTall) continue;
                float enter = 0f, exit = 1f;
                if (Slab(a.x, way.x, block.Min.x - margin, block.Max.x + margin, ref enter, ref exit) && Slab(a.y, way.y, block.Min.y - margin, block.Max.y + margin, ref enter, ref exit)) return false;
            }
            return true;
        }

        private static bool Slab(float start, float way, float min, float max, ref float enter, ref float exit)
        {
            if (Mathf.Abs(way) < 0.00001f) return start > min && start < max;
            float a = (min - start) / way, b = (max - start) / way;
            enter = Mathf.Max(enter, Mathf.Min(a, b));
            exit = Mathf.Min(exit, Mathf.Max(a, b));
            return enter < exit;
        }

        // ---------- 길 찾기 ----------

        private Vector2 CenterOf(int node) => new((node % width + 0.5f) * Step, (node / width + 0.5f) * Step);

        private int NodeAt(Vector2 point)
        {
            int cx = Mathf.Clamp((int)(point.x / Step), 0, width - 1), cy = Mathf.Clamp((int)(point.y / Step), 0, height - 1), best = -1;
            float least = float.MaxValue;
            for (int reach = 0; reach <= 5 && best < 0; reach++)
                for (int y = Mathf.Max(0, cy - reach); y <= Mathf.Min(height - 1, cy + reach); y++)
                    for (int x = Mathf.Max(0, cx - reach); x <= Mathf.Min(width - 1, cx + reach); x++)
                    {
                        int node = y * width + x;
                        float distance = (CenterOf(node) - point).sqrMagnitude;
                        if (!walkable[node] || distance >= least) continue;
                        least = distance;
                        best = node;
                    }
            return best;
        }

        /// <summary>goal까지 꺾이는 점들을 path에 담고 거리를 돌려준다. 갈 수 없으면 -1이다.</summary>
        public float FindPath(Vector2 start, Vector2 goal, List<Vector2> path)
        {
            path.Clear();
            int first = NodeAt(start), last = NodeAt(goal);
            if (first < 0 || last < 0) return -1f;

            search++;
            heap.Clear();
            Vector2 end = CenterOf(last);
            Visit(first, -1, 0f, end);
            while (heap.Count > 0)
            {
                int node = Pop();
                if (stamp[node] < 0) continue;
                if (node == last) break;
                stamp[node] = -search;
                int x = node % width, y = node / width;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= width || ny >= height || !walkable[ny * width + nx]) continue;
                        // 모서리를 뚫고 대각선으로 지나가지 않는다.
                        if (dx != 0 && dy != 0 && (!walkable[y * width + nx] || !walkable[ny * width + x])) continue;
                        Visit(ny * width + nx, node, cost[node] + (dx != 0 && dy != 0 ? 1.4142f : 1f) * Step, end);
                    }
            }
            if (Mathf.Abs(stamp[last]) != search) return -1f;

            raw.Clear();
            for (int node = last; node >= 0; node = from[node]) raw.Add(CenterOf(node));
            raw.Reverse();
            raw[0] = start;
            // 곧게 갈 수 있는 곳까지는 건너뛴다.
            int at = 0;
            while (at < raw.Count - 1)
            {
                int next = at + 1;
                while (next + 1 < raw.Count && CanWalk(raw[at], raw[next + 1])) next++;
                path.Add(raw[next]);
                at = next;
            }
            return cost[last];
        }

        private void Visit(int node, int parent, float spent, Vector2 goal)
        {
            if (stamp[node] == -search || (stamp[node] == search && cost[node] <= spent)) return;
            stamp[node] = search;
            cost[node] = spent;
            from[node] = parent;
            heap.Add((spent + Vector2.Distance(CenterOf(node), goal), node));
            for (int i = heap.Count - 1; i > 0;)
            {
                int up = (i - 1) / 2;
                if (heap[up].key <= heap[i].key) break;
                (heap[up], heap[i]) = (heap[i], heap[up]);
                i = up;
            }
        }

        private int Pop()
        {
            int top = heap[0].node, last = heap.Count - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);
            for (int i = 0; ;)
            {
                int child = i * 2 + 1;
                if (child >= heap.Count) break;
                if (child + 1 < heap.Count && heap[child + 1].key < heap[child].key) child++;
                if (heap[i].key <= heap[child].key) break;
                (heap[i], heap[child]) = (heap[child], heap[i]);
                i = child;
            }
            return top;
        }
    }
}
