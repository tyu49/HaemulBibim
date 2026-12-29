using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace HaemulBibim.HealthWalk.EditorTools
{
    // 땅, 바다, 길과 길가의 풍경
    public static partial class HealthWalkBuilder
    {
        private const string LandAsset = Base + "Land/Walk_Land.asset";
        private const float Cell = 3f, MinX = -75f, MaxX = 216f, MinZ = -80f, MaxZ = 520f;
        private const float PathStart = -34f, AfterEnd = 30f;

        private static readonly List<(float s, Vector3 point)> PathPoints = new();
        private static float[,] ground;

        private sealed class MeshBuilder
        {
            private readonly List<Vector3> vertices = new(), normals = new();
            private readonly List<Vector2> uvs = new();
            private readonly List<int> triangles = new();

            public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector2 uv)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                foreach (Vector3 point in new[] { a, b, c })
                {
                    triangles.Add(vertices.Count);
                    vertices.Add(point);
                    normals.Add(normal);
                    uvs.Add(uv);
                }
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uv)
            {
                Triangle(a, b, c, uv);
                Triangle(a, c, d, uv);
            }

            public void Add(Mesh mesh, Matrix4x4 place)
            {
                int first = vertices.Count;
                foreach (Vector3 vertex in mesh.vertices) vertices.Add(place.MultiplyPoint3x4(vertex));
                foreach (Vector3 normal in mesh.normals) normals.Add(place.MultiplyVector(normal).normalized);
                uvs.AddRange(mesh.uv);
                foreach (int index in mesh.triangles) triangles.Add(first + index);
            }

            public void Save(string name, Transform parent, bool castsShadow)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                AssetDatabase.AddObjectToAsset(mesh, LandAsset);
                var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                item.transform.SetParent(parent, false);
                item.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = item.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = surface;
                renderer.shadowCastingMode = castsShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
        }

        private static Vector2 Swatch(string color)
        {
            int index = Array.IndexOf(palette, color);
            if (index < 0) throw new ArgumentException(color);
            return new Vector2((index % 8 + 0.5f) / 8f, (index / 8 + 0.5f) / 8f);
        }

        private static string Pick(Random random, params string[] colors) => colors[random.Next(colors.Length)];

        private static void BuildLand(Transform world)
        {
            AssetDatabase.DeleteAsset(LandAsset);
            AssetDatabase.CreateAsset(new Mesh { name = "Walk_Land" }, LandAsset);
            PathPoints.Clear();
            for (float s = PathStart; s <= HealthWalkCourse.Length + AfterEnd; s += 1.5f) PathPoints.Add((s, HealthWalkTrack.At(s).position));

            Transform land = Child(world, "Land");
            BuildGround(land);
            BuildPath(land);

            var sea = new GameObject("Sea", typeof(MeshFilter), typeof(MeshRenderer));
            sea.transform.SetParent(land, false);
            sea.transform.position = new Vector3(0f, 0f, 200f);
            sea.transform.localScale = Vector3.one * 240f;
            sea.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("New-Plane.fbx");
            Material water = LoadOrCreate(Base + "Land/Walk_Sea.mat", () => new Material(AssetDatabase.LoadAssetAtPath<Material>(SeaSource)));
            water.SetColor("_HorizonColor", new Color(0.72f, 0.88f, 0.96f));
            water.SetFloat("_HorizonStart", 90f);
            water.SetFloat("_HorizonEnd", 620f);
            var seaRenderer = sea.GetComponent<MeshRenderer>();
            seaRenderer.sharedMaterial = water;
            seaRenderer.shadowCastingMode = ShadowCastingMode.Off;
            AssetDatabase.SaveAssets();
        }

        private static (float distance, float s, float height) Nearest(float x, float z)
        {
            float best = float.MaxValue, s = 0f, height = 0f;
            foreach ((float at, Vector3 point) in PathPoints)
            {
                float distance = (point.x - x) * (point.x - x) + (point.z - z) * (point.z - z);
                if (distance >= best) continue;
                best = distance;
                s = at;
                height = point.y;
            }
            return (Mathf.Sqrt(best), s, height);
        }

        private static float Shore(float z) => -11f + 3f * Mathf.Sin(z * 0.045f) + 1.6f * Mathf.Sin(z * 0.13f + 1f);

        private static float GroundHeight(float x, float z)
        {
            (float distance, float s, float path) = Nearest(x, z);
            // 전망대 앞마당은 평평하게 둔다.
            float flat = s > HealthWalkCourse.Length ? 13f : 4.6f;
            float away = Mathf.InverseLerp(flat, flat + 16f, distance);
            float noise = Mathf.PerlinNoise(x * 0.045f + 40f, z * 0.045f + 7f) - 0.4f;
            float bumps = Mathf.PerlinNoise(x * 0.16f + 3f, z * 0.16f + 90f) - 0.5f;
            float hilly = Mathf.InverseLerp(130f, 420f, s);
            float height = path - 0.14f + Mathf.SmoothStep(0f, 1f, away) * (noise * Mathf.Lerp(2.5f, 13f, hilly) + bumps * 1.4f);
            // 안쪽으로 멀어지면 산이 된다.
            height += Mathf.Pow(Mathf.Max(0f, distance - 26f), 1.15f) * 0.24f * Mathf.InverseLerp(10f, 60f, x - Shore(z));
            // 바다 쪽은 물에 잠긴다.
            float wet = Mathf.InverseLerp(Shore(z) + 7f, Shore(z) - 7f, x) * Mathf.InverseLerp(3.4f, 8f, distance);
            return Mathf.Lerp(height, -3.2f, Mathf.SmoothStep(0f, 1f, wet));
        }

        private static float GroundAt(float x, float z)
        {
            float u = (x - MinX) / Cell, v = (z - MinZ) / Cell;
            int i = Mathf.Clamp((int)u, 0, ground.GetLength(0) - 2), j = Mathf.Clamp((int)v, 0, ground.GetLength(1) - 2);
            return Mathf.Lerp(Mathf.Lerp(ground[i, j], ground[i + 1, j], u - i), Mathf.Lerp(ground[i, j + 1], ground[i + 1, j + 1], u - i), v - j);
        }

        private static void BuildGround(Transform parent)
        {
            int columns = Mathf.RoundToInt((MaxX - MinX) / Cell), rows = Mathf.RoundToInt((MaxZ - MinZ) / Cell);
            ground = new float[columns + 1, rows + 1];
            for (int i = 0; i <= columns; i++)
                for (int j = 0; j <= rows; j++) ground[i, j] = GroundHeight(MinX + i * Cell, MinZ + j * Cell);

            var random = new Random(8);
            const int Chunk = 34;
            for (int startJ = 0; startJ < rows; startJ += Chunk)
                for (int startI = 0; startI < columns; startI += Chunk)
                {
                    var builder = new MeshBuilder();
                    for (int j = startJ; j < Mathf.Min(rows, startJ + Chunk); j++)
                        for (int i = startI; i < Mathf.Min(columns, startI + Chunk); i++)
                        {
                            Vector3 At(int a, int b) => new(MinX + a * Cell, ground[a, b], MinZ + b * Cell);
                            Vector3 p = At(i, j), q = At(i, j + 1), r = At(i + 1, j + 1), t = At(i + 1, j);
                            if (Mathf.Max(p.y, q.y, r.y, t.y) < -2.9f) continue;
                            if ((i + j) % 2 == 0)
                            {
                                Face(builder, random, p, q, r);
                                Face(builder, random, p, r, t);
                            }
                            else
                            {
                                Face(builder, random, p, q, t);
                                Face(builder, random, q, r, t);
                            }
                        }
                    builder.Save($"Ground_{startI / Chunk}_{startJ / Chunk}", parent, true);
                }
        }

        private static void Face(MeshBuilder builder, Random random, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 middle = (a + b + c) / 3f;
            float up = Vector3.Cross(b - a, c - a).normalized.y;
            string color;
            if (up < 0.72f) color = Pick(random, "rock", "rock2", "rock3");
            else if (middle.y < 1.9f + Mathf.PerlinNoise(middle.x * 0.1f, middle.z * 0.1f) * 0.8f) color = middle.y < 0.25f ? "sand3" : Pick(random, "sand", "sand", "sand2");
            else if (up < 0.86f) color = Pick(random, "grass2", "dirt2", "grass2");
            else color = Pick(random, "grass", "grass", "grass2", "grass3");
            builder.Triangle(a, b, c, Swatch(color));
        }

        // ---------- 길 ----------
        private static void BuildPath(Transform parent)
        {
            var random = new Random(21);
            Mesh post = AssetDatabase.LoadAssetAtPath<Mesh>(Base + "Props/Post.fbx");
            Matrix4x4 postTurn = AssetDatabase.LoadAssetAtPath<GameObject>(Base + "Props/Post.fbx").transform.localToWorldMatrix;
            const float ChunkLength = 48f;
            float last = HealthWalkCourse.Length + 10f;
            for (float start = PathStart; start < last; start += ChunkLength)
            {
                var builder = new MeshBuilder();
                float stop = Mathf.Min(last, start + ChunkLength);
                for (float s = start; s < stop - 0.01f;)
                {
                    float length = s < HealthWalkCourse.TownStart ? 0.5f : 1f;
                    float next = Mathf.Min(stop, s + length);
                    if (s < HealthWalkCourse.TownStart) Slab(builder, s, next - 0.035f, -HealthWalkTrack.HalfWidth - 0.12f + (float)random.NextDouble() * 0.12f, HealthWalkTrack.HalfWidth + (float)random.NextDouble() * 0.12f, 0f, Pick(random, "plank", "plank", "plank2", "plank3"));
                    else if (s < HealthWalkCourse.HillStart)
                        for (int k = 0; k < 5; k++) Slab(builder, s, next - 0.03f, -2.5f + k, -1.53f + k, 0f, Pick(random, "stone", "stone", "stone2", "stone3"));
                    else
                    {
                        Slab(builder, s, next, -2.2f, 2.2f, 0f, Pick(random, "dirt", "dirt", "dirt2"));
                        foreach (int side in new[] { -1, 1 }) Slab(builder, s, next - 0.05f, side * 2.38f - 0.2f, side * 2.38f + 0.2f, 0.07f, Pick(random, "stone2", "rock3", "stone"));
                    }
                    s = next;
                }

                // 양옆의 말뚝과 밧줄
                const float Step = 3f;
                for (float s = start; s < stop - 0.01f; s += Step)
                {
                    if (s > HealthWalkCourse.Length - 1f || s < -25f) continue;
                    foreach (int side in new[] { -1, 1 })
                    {
                        float x = side * 2.85f;
                        Pose a = HealthWalkTrack.At(s, x), b = HealthWalkTrack.At(s + Step, x);
                        builder.Add(post, Matrix4x4.TRS(a.position - Vector3.up * 0.12f, a.rotation, Vector3.one) * postTurn);
                        Pose middle = HealthWalkTrack.At(s + Step * 0.5f, x);
                        Vector3 sag = middle.position + Vector3.up * 0.46f;
                        Rope(builder, a.position + Vector3.up * 0.62f, sag);
                        Rope(builder, sag, b.position + Vector3.up * 0.62f);
                    }
                }
                builder.Save($"Path_{Mathf.RoundToInt((start - PathStart) / ChunkLength):00}", parent, true);
            }
        }

        private static void Slab(MeshBuilder builder, float s0, float s1, float x0, float x1, float up, string color)
        {
            Vector2 uv = Swatch(color);
            Vector3 a = HealthWalkTrack.At(s0, x0, up).position, b = HealthWalkTrack.At(s1, x0, up).position, c = HealthWalkTrack.At(s1, x1, up).position, d = HealthWalkTrack.At(s0, x1, up).position;
            Vector3 down = Vector3.down * 0.3f;
            builder.Quad(a, b, c, d, uv);
            builder.Quad(a + down, b + down, b, a, uv);
            builder.Quad(d, c, c + down, d + down, uv);
            builder.Quad(a, d, d + down, a + down, uv);
        }

        private static void Rope(MeshBuilder builder, Vector3 a, Vector3 b)
        {
            Vector2 uv = Swatch("rope");
            Vector3 side = Vector3.Cross(Vector3.up, b - a).normalized * 0.035f, up = Vector3.up * 0.035f;
            builder.Quad(a - side, b - side, b + up, a + up, uv);
            builder.Quad(a + up, b + up, b + side, a + side, uv);
            builder.Quad(a + side, b + side, b - up, a - up, uv);
            builder.Quad(a - up, b - up, b - side, a - side, uv);
        }

        // ---------- 풍경 ----------
        private static void BuildScenery(Transform world)
        {
            float end = HealthWalkCourse.Length;
            Prop("Goal", world, HealthWalkTrack.At(end).position, HealthWalkTrack.At(end).rotation.eulerAngles.y);
            Prop("Tower", world, HealthWalkTrack.At(end + 19f, 0f, -0.35f).position, HealthWalkTrack.At(end).rotation.eulerAngles.y + 180f);
            foreach (Corner corner in HealthWalkCourse.Corners)
            {
                Pose at = HealthWalkTrack.At(corner.S);
                Vector3 position = at.position + at.rotation * new Vector3(corner.Direction * 0.6f, 0f, HealthWalkCourse.CornerRadius + 3.6f);
                position.y = HealthWalkTrack.Height(corner.S + HealthWalkCourse.ArcLength * 0.5f) - 0.1f;
                Transform sign = Prop("Turn_Sign", world, position, at.rotation.eulerAngles.y);
                sign.localScale = new Vector3(-corner.Direction * 1.25f, 1.25f, 1.25f);
            }

            Transform scenery = Child(world, "Scenery");
            var random = new Random(77);
            var placed = new List<(Vector2 at, float radius)>();
            float Next(float a, float b) => a + (b - a) * (float)random.NextDouble();

            void Try(string model, float s, float side, float radius, float scale, float yaw, bool facesPath = false)
            {
                Pose place = HealthWalkTrack.At(s, side);
                Vector3 position = place.position;
                var flat = new Vector2(position.x, position.z);
                if (Nearest(position.x, position.z).distance < 3.3f + radius) return;
                foreach ((Vector2 at, float other) in placed)
                    if ((at - flat).sqrMagnitude < (radius + other) * (radius + other)) return;
                float low = float.MaxValue, high = float.MinValue;
                for (int i = 0; i < 4; i++)
                {
                    float angle = i * Mathf.PI / 2f;
                    float height = GroundAt(position.x + Mathf.Cos(angle) * radius * 0.8f, position.z + Mathf.Sin(angle) * radius * 0.8f);
                    low = Mathf.Min(low, height);
                    high = Mathf.Max(high, height);
                }
                // 물속이나 비탈에는 놓지 않는다.
                if (low < 0.45f || high - low > 1.2f + radius * 0.35f) return;
                placed.Add((flat, radius));
                position.y = low - (high - low) * 0.1f;
                Transform item = Prop(model, scenery, position, facesPath ? place.rotation.eulerAngles.y + 90f : yaw);
                item.localScale = Vector3.one * scale;
            }

            for (float s = HealthWalkCourse.TownStart + 4f; s < HealthWalkCourse.HillStart; s += 7.5f)
                foreach (int side in new[] { -1, 1 })
                    Try("House_" + "ABC"[random.Next(3)], s + Next(-1f, 1f), side * Next(8.2f, 9.4f), 3.4f, Next(1.05f, 1.35f), 0f, true);
            for (float s = HealthWalkCourse.TownStart; s < HealthWalkCourse.HillStart; s += 11f)
                foreach (int side in new[] { -1, 1 }) Try("Lamp", s, side * 3.75f, 0.35f, 1f, 0f);
            foreach (int side in new[] { -1, 1 })
                for (float s = -26f; s < 34f; s += 7f) Try("Palm", s, side * Next(4.6f, 6f), 0.6f, Next(0.95f, 1.35f), Next(0f, 360f));
            for (float s = -32f; s < end + 24f; s += 1.5f)
                for (int n = 0; n < 4; n++)
                {
                    float side = (random.Next(2) * 2 - 1) * (n == 0 ? Next(4f, 7f) : Next(6f, 34f)), yaw = Next(0f, 360f);
                    double roll = random.NextDouble();
                    if (s < HealthWalkCourse.TownStart)
                    {
                        if (roll < 0.28) Try("Palm", s, side, 0.8f, Next(0.9f, 1.5f), yaw);
                        else if (roll < 0.42) Try("Beach_Block", s, side, 1.1f, 1.15f, yaw);
                        else if (roll < 0.55) Try("Sunbed", s, side, 0.9f, 1.2f, yaw);
                        else if (roll < 0.72) Try("Rock", s, side, 0.9f, Next(0.5f, 1.4f), yaw);
                        else if (roll < 0.86) Try("Bush", s, side, 0.6f, Next(0.8f, 1.3f), yaw);
                        else Try("Beach_Low", s, side, 0.7f, Next(0.9f, 1.3f), yaw);
                    }
                    else if (s < HealthWalkCourse.HillStart)
                    {
                        if (roll < 0.5) Try("Tree", s, side, 1.1f, Next(0.9f, 1.5f), yaw);
                        else if (roll < 0.85) Try("Bush", s, side, 0.6f, Next(0.9f, 1.4f), yaw);
                        else Try("Rock", s, side, 0.9f, Next(0.6f, 1.2f), yaw);
                    }
                    else
                    {
                        if (roll < 0.48) Try("Pine", s, side, 1.1f, Next(1f, 1.9f), yaw);
                        else if (roll < 0.68) Try("Tree", s, side, 1.2f, Next(1f, 1.7f), yaw);
                        else if (roll < 0.84) Try("Rock", s, side, 1f, Next(0.7f, 1.8f), yaw);
                        else Try("Bush", s, side, 0.6f, Next(0.9f, 1.5f), yaw);
                    }
                }
            foreach (Renderer renderer in scenery.GetComponentsInChildren<Renderer>()) GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.BatchingStatic);

            foreach ((float x, float z, float yaw, float scale) in new[] { (-34f, 38f, 30f, 1.6f), (-52f, 110f, 200f, 2f), (-30f, 170f, 75f, 1.4f), (-46f, 250f, 330f, 1.8f), (-70f, 60f, 100f, 2.2f) })
                Prop("Boat", world, new Vector3(x, -0.15f, z), yaw).localScale = Vector3.one * scale;
            for (int i = 0; i < 26; i++)
            {
                float angle = i * Mathf.PI * 2f / 26f + Next(-0.08f, 0.08f), radius = Next(280f, 420f);
                Transform cloud = Prop("Cloud", world, new Vector3(60f + Mathf.Sin(angle) * radius, Next(55f, 120f), 200f + Mathf.Cos(angle) * radius), Next(0f, 360f));
                cloud.localScale = Vector3.one * Next(5f, 10f);
                foreach (Renderer renderer in cloud.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }
    }
}
