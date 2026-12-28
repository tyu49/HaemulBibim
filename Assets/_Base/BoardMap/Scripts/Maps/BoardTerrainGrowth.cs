using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 완전히 평평한 섬에서 산이 솟고 호수가 패이는 연출. 컷신 동안만 지형 메시의 복사본을 움직이고,
    /// 끝나면 원래 메시로 돌려놓는다. 지형 모델은 Read/Write가 켜져 있어야 한다.
    /// </summary>
    public sealed class BoardTerrainGrowth
    {
        private sealed class Water
        {
            public Transform transform;
            public Vector3 home;
            public float depth, start;
        }

        // 섬의 크기와 땅 높이. Source~의 맵 생성기와 같은 값이다.
        private const float HalfWidth = 78f, HalfLength = 48f, Shore = 0.4f, Ground = 2.6f;
        private const float GrowShare = 0.45f;

        private readonly MeshFilter filter;
        private readonly Mesh original, mesh;
        private readonly Vector3[] full, current;
        private readonly Vector2[] fullUv, uv;
        private readonly float[] flat, delay;
        private readonly int[] submesh, shownSubmesh;
        private readonly bool[] painted;
        private readonly List<int>[] triangles;
        private readonly List<Water> waters = new List<Water>();
        private readonly List<Vector3> peaks = new List<Vector3>();

        /// <summary>크게 솟는 산의 위치. 먼지를 뿜을 때 쓴다.</summary>
        public IReadOnlyList<Vector3> Peaks => peaks;

        public BoardTerrainGrowth(BoardEraMap map)
        {
            foreach (Transform item in map.Group("Terrain"))
                if (item.name.StartsWith("Terrain")) filter = item.GetComponentInChildren<MeshFilter>(true);

            original = filter.sharedMesh;
            Vector3[] sourceVertices = original.vertices;
            Vector2[] sourceUv = original.uv;

            // 삼각형마다 꼭짓점을 따로 두어야 각진 음영이 유지되고 색도 한 면씩 바꿀 수 있다.
            var corners = new List<int>();
            var owners = new List<int>();
            for (int s = 0; s < original.subMeshCount; s++)
            {
                int[] indices = original.GetTriangles(s);
                corners.AddRange(indices);
                for (int i = 0; i < indices.Length; i += 3) owners.Add(s);
            }

            int count = corners.Count;
            full = new Vector3[count];
            current = new Vector3[count];
            fullUv = new Vector2[count];
            uv = new Vector2[count];
            flat = new float[count];
            delay = new float[count];
            submesh = owners.ToArray();
            shownSubmesh = new int[submesh.Length];
            painted = new bool[submesh.Length];
            for (int i = 0; i < count; i++)
            {
                Vector3 point = full[i] = sourceVertices[corners[i]];
                fullUv[i] = sourceUv[corners[i]];
                float edge = 1f - EdgeOf(point);
                flat[i] = Mathf.Lerp(Shore, Ground, Mathf.SmoothStep(0f, 1f, edge / 0.06f));
                delay[i] = Mathf.Clamp01(Mathf.PerlinNoise(point.x * 0.045f + 7.3f, point.z * 0.045f + 3.1f) * 1.3f - 0.15f) * (1f - GrowShare);
                if (point.y - flat[i] > 5f && i % 97 == 0) peaks.Add(point);
            }

            PickPlainColors(out int[] plainSubmesh, out Vector2[] plainUv);
            for (int t = 0; t < submesh.Length; t++)
            {
                int choice = plainUv.Length > 1 && t % 4 == 0 ? 1 : 0;
                shownSubmesh[t] = plainSubmesh[choice];
                for (int c = 0; c < 3; c++) uv[t * 3 + c] = plainUv[choice];
            }

            mesh = new Mesh { name = original.name + "_Growing", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.MarkDynamic();
            triangles = new List<int>[original.subMeshCount];
            for (int s = 0; s < triangles.Length; s++) triangles[s] = new List<int>();

            foreach (Transform item in map.Group("Water"))
            {
                bool lake = item.name.Contains("Lake");
                Renderer surface = item.GetComponentInChildren<Renderer>(true);
                waters.Add(new Water { transform = item, home = item.localPosition, depth = lake ? 1.7f : surface.bounds.size.y + 2f, start = lake ? 0.4f : 0.72f });
            }

            SetProgress(0f);
            mesh.bounds = original.bounds;
            filter.sharedMesh = mesh;
        }

        /// <summary>0이면 평지, 1이면 완성된 지형.</summary>
        public void SetProgress(float progress)
        {
            for (int i = 0; i < full.Length; i++)
            {
                float k = Mathf.Clamp01((progress - delay[i]) / GrowShare);
                float height = full[i].y - flat[i];

                // 산은 쑥 솟았다가 살짝 내려앉고, 호수는 출렁임 없이 패인다.
                float grown = height > 0f ? EaseOutBack(k, 1.7f) : Mathf.SmoothStep(0f, 1f, k);
                current[i] = new Vector3(full[i].x, flat[i] + height * grown, full[i].z);
            }

            bool recolored = mesh.vertexCount == 0;
            for (int t = 0; t < submesh.Length; t++)
            {
                if (painted[t] || progress < delay[t * 3] + GrowShare * 0.15f) continue;

                painted[t] = recolored = true;
                shownSubmesh[t] = submesh[t];
                for (int c = 0; c < 3; c++) uv[t * 3 + c] = fullUv[t * 3 + c];
            }

            mesh.SetVertices(current);
            if (recolored)
            {
                mesh.SetUVs(0, uv);
                foreach (List<int> list in triangles) list.Clear();
                for (int t = 0; t < submesh.Length; t++)
                    for (int c = 0; c < 3; c++) triangles[shownSubmesh[t]].Add(t * 3 + c);
                mesh.subMeshCount = triangles.Length;
                for (int s = 0; s < triangles.Length; s++) mesh.SetTriangles(triangles[s], s, false);
            }

            mesh.RecalculateNormals();

            foreach (Water water in waters)
            {
                float k = Mathf.Clamp01((progress - water.start) / (1f - water.start));
                water.transform.gameObject.SetActive(k > 0f);
                water.transform.localPosition = water.home + Vector3.down * (water.depth * (1f - Mathf.SmoothStep(0f, 1f, k)));
            }
        }

        public void Finish()
        {
            filter.sharedMesh = original;
            foreach (Water water in waters)
            {
                water.transform.localPosition = water.home;
                water.transform.gameObject.SetActive(true);
            }

            Object.Destroy(mesh);
        }

        private static float EdgeOf(Vector3 point) =>
            Mathf.Sqrt(point.x * point.x / (HalfWidth * HalfWidth) + point.z * point.z / (HalfLength * HalfLength));

        /// <summary>평지에서 가장 많이 쓰인 색 두 가지를 찾는다. 빈 섬은 이 색으로만 칠한다.</summary>
        private void PickPlainColors(out int[] submeshes, out Vector2[] colors)
        {
            var counts = new Dictionary<(int, int, int), int>();
            var samples = new Dictionary<(int, int, int), int>();
            for (int t = 0; t < submesh.Length; t++)
            {
                Vector3 point = full[t * 3];
                if (Mathf.Abs(point.y - Ground) > 0.5f || EdgeOf(point) > 0.95f) continue;

                Vector2 color = fullUv[t * 3];
                var key = (submesh[t], Mathf.RoundToInt(color.x * 100f), Mathf.RoundToInt(color.y * 100f));
                counts.TryGetValue(key, out int seen);
                counts[key] = seen + 1;
                samples[key] = t;
            }

            var keys = new List<(int, int, int)>(counts.Keys);
            keys.Sort((a, b) => counts[b].CompareTo(counts[a]));
            int size = Mathf.Min(2, keys.Count);
            submeshes = new int[size];
            colors = new Vector2[size];
            for (int i = 0; i < size; i++)
            {
                submeshes[i] = keys[i].Item1;
                colors[i] = fullUv[samples[keys[i]] * 3];
            }
        }

        private static float EaseOutBack(float t, float overshoot)
        {
            t -= 1f;
            return 1f + (overshoot + 1f) * t * t * t + overshoot * t * t;
        }
    }
}
