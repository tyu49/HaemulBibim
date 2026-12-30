using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace HaemulBibim.BoarRace.EditorTools
{
    // 사막의 땅과 길, 길가의 풍경
    public static partial class BoarRaceBuilder
    {
        private const string LandAsset = Base + "Land/Boar_Land.asset";
        private const float Bottom = -16f, CanyonFrom = 385f, CanyonTo = 600f;

        // 길에서 옆으로 떨어진 거리. 길 가까이는 촘촘하고 멀수록 성기다.
        private static readonly float[] Sides = { 0f, 2.2f, 4.4f, 6.6f, 8f, 9.6f, 11.5f, 14f, 17.5f, 22f, 28f, 36f, 46f, 58f, 70f, 80f, 88f, 94f };
        private static float[] rows, columns;
        private static float[,] heights;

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
            System.IO.Directory.CreateDirectory(Base + "Land");
            AssetDatabase.CreateAsset(new Mesh { name = "Boar_Land" }, LandAsset);
            Transform land = Child(world, "Land");
            BuildGround(land);
            BuildEdges(land);

            // 멀리 깔린 낮은 사막. 골짜기 바닥보다 아래에 둔다.
            var far = new MeshBuilder();
            const float Reach = 1500f;
            Vector3 middle = BoarTrack.At(BoarCourse.Length * 0.5f).position;
            middle.y = Bottom;
            far.Quad(middle + new Vector3(-Reach, 0f, -Reach), middle + new Vector3(-Reach, 0f, Reach), middle + new Vector3(Reach, 0f, Reach), middle + new Vector3(Reach, 0f, -Reach), Swatch("sand4"));
            far.Save("Far", land, false);
            AssetDatabase.SaveAssets();
        }

        private static float Smooth(float from, float to, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));
        private static float Noise(float s, float side, float scale, float shift) => Mathf.PerlinNoise(s * scale + 200f + shift, side * scale + 300f - shift) - 0.5f;

        /// <summary>협곡 구간이면 1, 밖이면 0</summary>
        private static float Canyon(float s) => Smooth(CanyonFrom, CanyonFrom + 24f, s) * Smooth(CanyonTo, CanyonTo - 24f, s);

        private static bool InGap(float s, float margin = 0f) => BoarCourse.Leaps.Any(leap => s > leap - margin && s < leap + BoarCourse.LeapLength + margin);

        private static float GroundHeight(float s, float side)
        {
            float away = Mathf.Abs(side), height = BoarTrack.Height(s) - 0.02f;
            float ends = Mathf.Max(Smooth(-52f, -76f, s), Smooth(BoarTrack.To - 22f, BoarTrack.To - 4f, s));

            // 모래 언덕
            float dune = Smooth(7.5f, 26f, away);
            height += dune * (Noise(s, side, 0.028f, 7f) * 9f + 2.2f) + Smooth(7f, 12f, away) * Noise(s, side, 0.17f, 3f) * 1.1f;
            // 협곡의 벽은 계단처럼 두 번 솟는다.
            float canyon = Canyon(s), ragged = Noise(s, Mathf.Sign(side) * 40f, 0.09f, 11f) * 3.4f;
            height += canyon * (Smooth(9.4f, 12.6f, away + ragged * 0.35f) * 8.5f + Smooth(17f, 21f, away + ragged) * 9f + Smooth(34f, 43f, away + ragged * 2f) * 7f);
            // 바깥쪽 산등성이가 땅의 끝을 가린다.
            height += Smooth(56f, 82f, away) * (7f + Noise(s, side, 0.035f, 21f) * 9f) * (1f - canyon * 0.6f);
            height += ends * (5f + Noise(s, side, 0.05f, 31f) * 6f) * Smooth(0f, 1f, ends);
            if (away > 90f || s < BoarTrack.From + 1f || s > BoarTrack.To - 1f) height = Bottom - 1f;

            // 뛰어넘는 골짜기
            foreach (float leap in BoarCourse.Leaps)
            {
                float edge = 1.4f + Smooth(8f, 24f, away) * 5f * (Noise(0f, side, 0.11f, leap) + 0.35f);
                float depth = Mathf.Min(Smooth(leap + 0.4f - (edge - 1.4f), leap + 1.8f, s), Smooth(leap + BoarCourse.LeapLength - 0.4f + (edge - 1.4f), leap + BoarCourse.LeapLength - 1.8f, s));
                height = Mathf.Lerp(height, Bottom + 2.4f + Noise(s, side, 0.12f, 5f) * 3f, depth);
            }
            return height;
        }

        private static float GroundAt(float s, float side)
        {
            int i = Mathf.Clamp(Array.FindLastIndex(rows, row => row <= s), 0, rows.Length - 2), j = Mathf.Clamp(Array.FindLastIndex(columns, column => column <= side), 0, columns.Length - 2);
            float u = Mathf.InverseLerp(rows[i], rows[i + 1], s), v = Mathf.InverseLerp(columns[j], columns[j + 1], side);
            return Mathf.Lerp(Mathf.Lerp(heights[i, j], heights[i + 1, j], u), Mathf.Lerp(heights[i, j + 1], heights[i + 1, j + 1], u), v);
        }

        private static void BuildGround(Transform parent)
        {
            var steps = new SortedSet<float>();
            for (float s = BoarTrack.From; s <= BoarTrack.To; s += 3.5f)
                if (!BoarCourse.Leaps.Any(leap => Mathf.Abs(s - leap) < 2.6f || Mathf.Abs(s - leap - BoarCourse.LeapLength) < 2.6f)) steps.Add(s);
            foreach (float leap in BoarCourse.Leaps)
                foreach (float at in new[] { 0f, 0.4f, 1.1f, 1.8f }) { steps.Add(leap + at); steps.Add(leap + BoarCourse.LeapLength - at); }
            steps.Add(BoarTrack.To);
            rows = steps.ToArray();
            columns = Sides.Skip(1).Select(side => -side).Reverse().Concat(Sides).ToArray();
            heights = new float[rows.Length, columns.Length];
            for (int i = 0; i < rows.Length; i++)
                for (int j = 0; j < columns.Length; j++) heights[i, j] = GroundHeight(rows[i], columns[j]);

            var random = new Random(8);
            const int Chunk = 26;
            for (int start = 0; start < rows.Length - 1; start += Chunk)
            {
                var builder = new MeshBuilder();
                for (int i = start; i < Mathf.Min(rows.Length - 1, start + Chunk); i++)
                    for (int j = 0; j < columns.Length - 1; j++)
                    {
                        Vector3 At(int a, int b)
                        {
                            Vector3 point = BoarTrack.At(rows[a], columns[b]).position;
                            point.y = heights[a, b];
                            return point;
                        }
                        Vector3 p = At(i, j), q = At(i + 1, j), r = At(i + 1, j + 1), t = At(i, j + 1);
                        float s = (rows[i] + rows[i + 1]) * 0.5f, side = (columns[j] + columns[j + 1]) * 0.5f;
                        if ((i + j) % 2 == 0)
                        {
                            Face(builder, random, p, q, r, s, side);
                            Face(builder, random, p, r, t, s, side);
                        }
                        else
                        {
                            Face(builder, random, p, q, t, s, side);
                            Face(builder, random, q, r, t, s, side);
                        }
                    }
                builder.Save($"Ground_{start / Chunk:00}", parent, true);
            }
        }

        private static readonly string[] Strata = { "rock5", "rock2", "rock", "rock3", "rock2", "rock", "rock4", "rock3", "rock2", "rock6", "rock", "rock3" };

        private static void Face(MeshBuilder builder, Random random, Vector3 a, Vector3 b, Vector3 c, float s, float side)
        {
            Vector3 middle = (a + b + c) / 3f;
            float up = Vector3.Cross(b - a, c - a).normalized.y;
            string color;
            if (up < 0.74f)
            {
                // 가파른 면은 높이에 따라 지층의 색이 바뀐다.
                int layer = Mathf.FloorToInt((middle.y + 17f + Mathf.Sin(s * 0.05f) * 0.8f) / 1.9f);
                color = Strata[(layer % Strata.Length + Strata.Length) % Strata.Length];
            }
            else if (middle.y < Bottom + 6f) color = Pick(random, "rock5", "rock2");
            else if (Mathf.Abs(side) < 6.6f) color = Mathf.Abs(Mathf.Abs(side) - 3.3f) < 1.2f ? Pick(random, "path2", "path2", "path") : Pick(random, "path", "path", "path3");
            else if (Canyon(s) > 0.5f) color = Mathf.Abs(side) < 11f ? Pick(random, "sand4", "path2") : Pick(random, "rock4", "rock6", "sand4");
            else color = up < 0.93f ? Pick(random, "sand2", "sand4") : Pick(random, "sand", "sand", "sand3", "sand2");
            builder.Triangle(a, b, c, Swatch(color));
        }

        // 길 양옆의 말뚝과 밧줄. 골짜기에서는 끊긴다.
        private static void BuildEdges(Transform parent)
        {
            Mesh post = AssetDatabase.LoadAssetAtPath<Mesh>(Base + "Props/Post.fbx");
            Matrix4x4 postTurn = AssetDatabase.LoadAssetAtPath<GameObject>(Base + "Props/Post.fbx").transform.localToWorldMatrix;
            const float Step = 5f, Part = 120f;
            for (float start = -20f; start < BoarCourse.Length + 60f; start += Part)
            {
                var builder = new MeshBuilder();
                for (float s = start; s < start + Part - 0.01f; s += Step)
                    foreach (int side in new[] { -1, 1 })
                    {
                        if (InGap(s, 0.8f)) continue;
                        float x = side * (BoarCourse.HalfWidth + 0.75f);
                        Pose a = BoarTrack.At(s, x), b = BoarTrack.At(s + Step, x);
                        builder.Add(post, Matrix4x4.TRS(a.position - Vector3.up * 0.1f, a.rotation * Quaternion.Euler(0f, s * 31f, side * 5f), Vector3.one * 1.15f) * postTurn);
                        if (InGap(s + Step, 0.8f)) continue;
                        Vector3 sag = BoarTrack.At(s + Step * 0.5f, x, 0.55f).position;
                        Rope(builder, a.position + Vector3.up * 0.84f, sag);
                        Rope(builder, sag, b.position + Vector3.up * 0.84f);
                    }
                builder.Save($"Edge_{Mathf.RoundToInt((start + 20f) / Part):00}", parent, true);
            }
        }

        private static void Rope(MeshBuilder builder, Vector3 a, Vector3 b)
        {
            Vector2 uv = Swatch("canvas2");
            Vector3 side = Vector3.Cross(Vector3.up, b - a).normalized * 0.04f, up = Vector3.up * 0.04f;
            builder.Quad(a - side, b - side, b + up, a + up, uv);
            builder.Quad(a + up, b + up, b + side, a + side, uv);
            builder.Quad(a + side, b + side, b - up, a - up, uv);
            builder.Quad(a - up, b - up, b - side, a - side, uv);
        }

        // ---------- 풍경 ----------
        private static void BuildScenery(Transform world)
        {
            Transform scenery = Child(world, "Scenery");
            var random = new Random(77);
            float Next(float a, float b) => a + (b - a) * (float)random.NextDouble();
            Transform On(string model, float s, float side, float yaw, float scale, float sink = 0.05f)
            {
                Pose place = BoarTrack.At(s, side);
                Vector3 position = place.position;
                position.y = GroundAt(s, side) - sink;
                Transform item = Prop(model, scenery, position, place.rotation.eulerAngles.y + yaw);
                item.localScale = Vector3.one * scale;
                return item;
            }

            On("Gate_Start", 3.6f, 0f, 180f, 1f);
            On("Gate_Finish", BoarCourse.Length, 0f, 180f, 1f);
            foreach (float s in new[] { 190f, 492f, 770f }) On("Arch", s, 0f, 180f, 1f, 0.6f);
            foreach (int side in new[] { -1, 1 })
            {
                for (float s = -14f; s < 40f; s += 9f) On("Flag", s, side * 8.4f, 90f, 1f);
                for (float s = BoarCourse.Length - 45f; s < BoarCourse.Length + 45f; s += 9f) On("Flag", s, side * 8.4f, 90f, 1f);
                foreach (float leap in BoarCourse.Leaps)
                {
                    On("Flag", leap - 3f, side * 7.9f, 90f, 1.35f);
                    On("Flag", leap + BoarCourse.LeapLength + 3f, side * 7.9f, 90f, 1.35f);
                }
            }

            var placed = new List<(Vector2 at, float radius)>();
            for (float s = -48f; s < BoarTrack.To - 26f; s += 2.1f)
                for (int n = 0; n < 4; n++)
                {
                    float side = (random.Next(2) * 2 - 1) * (n < 2 ? Next(8.6f, 20f) : Next(18f, 66f)), yaw = Next(0f, 360f), roll = Next(0f, 1f);
                    (string model, float radius, float scale) = roll switch
                    {
                        < 0.30f => ("Scrub", 0.4f, Next(1f, 2f)),
                        < 0.44f => ("Cactus_A", 0.9f, Next(1.1f, 2.3f)),
                        < 0.54f => ("Cactus_B", 0.8f, Next(1f, 1.9f)),
                        < 0.74f => ("Rock_A", 1.1f, Next(0.7f, 2.4f)),
                        < 0.90f => ("Rock_B", 1f, Next(0.7f, 2.6f)),
                        < 0.96f => ("DeadTree", 0.9f, Next(1f, 1.6f)),
                        _ => ("Skull", 1f, Next(0.9f, 1.4f))
                    };
                    if (InGap(s, 5f + radius * scale) || Canyon(s) > 0.05f && Mathf.Abs(side) < 23f && radius * scale > 1f) continue;
                    if (Mathf.Abs(side) - radius * scale < BoarCourse.HalfWidth + 1.2f) continue;
                    float reach = radius * scale * 0.7f;
                    float[] around = { GroundAt(s - reach, side), GroundAt(s + reach, side), GroundAt(s, side - reach), GroundAt(s, side + reach) };
                    if (around.Max() - around.Min() > 0.9f + reach * 0.4f) continue;
                    Vector3 point = BoarTrack.At(s, side).position;
                    var flat = new Vector2(point.x, point.z);
                    if (placed.Any(other => (other.at - flat).sqrMagnitude < (other.radius + radius * scale) * (other.radius + radius * scale))) continue;
                    placed.Add((flat, radius * scale));
                    On(model, s, side, yaw, scale, GroundAt(s, side) - around.Min() + 0.06f);
                }

            // 멀리 솟은 바위산. 안개에 잠겨 겹겹이 보인다.
            for (int i = 0; i < 64; i++)
            {
                float s = Next(-240f, BoarCourse.Length + 420f), side = (i % 2 * 2 - 1) * Next(118f, 340f);
                Vector3 position = BoarTrack.At(Mathf.Clamp(s, 0f, BoarCourse.Length), 0f).position;
                position += Quaternion.Euler(0f, -8f, 0f) * new Vector3(side, 0f, s - Mathf.Clamp(s, 0f, BoarCourse.Length));
                // 굽은 길 쪽으로 들어온 것은 바깥으로 뺀다.
                float near = Enumerable.Range(0, 60).Min(k => (Flat(BoarTrack.At(-60f + k * 18f).position) - Flat(position)).magnitude);
                if (near < 122f) continue;
                position.y = Bottom - 1f;
                string model = i % 7 == 3 ? "Spire" : "Mesa_" + "ABC"[random.Next(3)];
                Transform mesa = Prop(model, scenery, position, Next(0f, 360f));
                float scale = Next(2.6f, 4.8f) * (model == "Spire" ? 1.5f : 1f);
                mesa.localScale = new Vector3(scale, scale * Next(0.85f, 1.25f), scale);
            }
            // 결승선 너머 정면의 큰 산
            Vector3 beyond = BoarTrack.At(BoarTrack.To - 1f).position + BoarTrack.At(BoarTrack.To - 1f).rotation * new Vector3(0f, 0f, 150f);
            beyond.y = Bottom - 1f;
            foreach ((float x, string model, float scale) in new[] { (-95f, "Mesa_A", 5.5f), (60f, "Mesa_C", 5f), (0f, "Spire", 6f) })
                Prop(model, scenery, beyond + BoarTrack.At(BoarTrack.To - 1f).rotation * new Vector3(x, 0f, Mathf.Abs(x) * 0.3f), x).localScale = Vector3.one * scale;
            // 골짜기 바닥의 뾰족한 바위
            foreach (float leap in BoarCourse.Leaps)
                for (int i = 0; i < 16; i++)
                {
                    float s = leap + Next(7f, BoarCourse.LeapLength - 7f), side = Next(-34f, 34f);
                    On("Rock_B", s, side, Next(0f, 360f), Next(1.6f, 3.6f), 0.4f);
                }

            for (int i = 0; i < 24; i++)
            {
                float angle = i * Mathf.PI * 2f / 24f + Next(-0.1f, 0.1f), radius = Next(480f, 760f);
                Vector3 middle = BoarTrack.At(BoarCourse.Length * 0.5f).position;
                Transform cloud = Prop("Cloud", world, new Vector3(middle.x + Mathf.Sin(angle) * radius, Next(110f, 210f), middle.z + Mathf.Cos(angle) * radius), Next(0f, 360f));
                cloud.localScale = new Vector3(1.6f, 0.8f, 1f) * Next(9f, 17f);
                foreach (Renderer renderer in cloud.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (Renderer renderer in scenery.GetComponentsInChildren<Renderer>()) GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.BatchingStatic);
        }

        private static Vector2 Flat(Vector3 point) => new(point.x, point.z);
    }
}
