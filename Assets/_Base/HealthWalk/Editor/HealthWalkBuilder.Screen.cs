using System;
using System.IO;
using System.Linq;
using HaemulBibim.Board;
using HorseRace;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HaemulBibim.HealthWalk.EditorTools
{
    // 화면 그림과 HUD, 보드 연결
    public static partial class HealthWalkBuilder
    {
        // ---------- 아이콘 ----------
        // 거리 함수로 그려 가장자리가 매끄럽다. 좌표는 -1~1이고 값이 음수면 안쪽이다.

        private const int IconSize = 256;

        public static void DrawIcons()
        {
            CheckNotPlaying();
            Directory.CreateDirectory(Base + "UI");
            Color yellow = new(1f, 0.82f, 0.2f), red = new(0.95f, 0.26f, 0.22f), white = Color.white;
            Draw("Arrow", p => (Union(Box(p - new Vector2(-0.32f, 0f), new Vector2(0.38f, 0.2f)), Triangle(p, new Vector2(0.82f, 0f), new Vector2(0.02f, 0.62f), new Vector2(0.02f, -0.62f))) - 0.05f, yellow));
            Draw("Key", p => (Box(p, new Vector2(0.66f, 0.66f)) - 0.16f, new Color(0.97f, 0.97f, 1f)));
            Draw("KeyArrow", p => (Union(Box(p - new Vector2(-0.2f, 0f), new Vector2(0.22f, 0.1f)), Triangle(p, new Vector2(0.46f, 0f), new Vector2(0f, 0.36f), new Vector2(0f, -0.36f))) - 0.03f, Ink), false);
            Draw("KeySpace", p => (Box(p, new Vector2(0.88f, 0.26f)) - 0.08f, new Color(0.97f, 0.97f, 1f)));
            Draw("Again", p =>
            {
                float ring = Mathf.Abs(p.magnitude - 0.5f) - 0.12f;
                float angle = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
                if (angle is > 20f and < 75f) ring = 0.2f;
                return (Union(ring, Triangle(p, new Vector2(0.82f, 0.12f), new Vector2(0.18f, 0.16f), new Vector2(0.52f, 0.6f))), Ink);
            }, false);
            Draw("Warning", p =>
            {
                float shape = Triangle(p + new Vector2(0f, 0.1f), new Vector2(0f, 0.82f), new Vector2(-0.8f, -0.55f), new Vector2(0.8f, -0.55f)) - 0.08f;
                float mark = Union(Box(p - new Vector2(0f, 0.1f), new Vector2(0.07f, 0.24f)) - 0.03f, (p - new Vector2(0f, -0.4f)).magnitude - 0.11f);
                return (shape, mark < 0f ? white : red);
            });
            Draw("Medal", p =>
            {
                float star = p.magnitude - 0.78f - 0.055f * Mathf.Cos(Mathf.Atan2(p.y, p.x) * 14f);
                return (star, p.magnitude < 0.6f ? new Color(0.86f, 0.86f, 0.86f) : white);
            });
            Draw("Runner", p => (p.magnitude - 0.72f, white));
            Draw("Bar", p => (Box(p, new Vector2(0.5f, 0.5f)) - 0.4f, white), false, new Vector4(110, 110, 110, 110));
            Vignette();
            Face("HordeFace", School + "Teacher/Teacher.fbx", new Vector3(0f, 1.12f, 0f), 0.92f, 180f);
            Face("TowerIcon", Base + "Props/Tower.fbx", new Vector3(0f, 19.5f, 0f), 43f, 200f);
            Face("GateIcon", Base + "Props/Entrance.fbx", new Vector3(0f, 3.3f, 0f), 10.5f, 180f);
            EntryArt();
            AssetDatabase.SaveAssets();
        }

        private static float Union(float a, float b) => Mathf.Min(a, b);

        private static float Box(Vector2 p, Vector2 half)
        {
            var d = new Vector2(Mathf.Abs(p.x) - half.x, Mathf.Abs(p.y) - half.y);
            return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
        }

        private static float Triangle(Vector2 p, params Vector2[] points)
        {
            float distance = float.MaxValue;
            bool positive = true, negative = true;
            for (int i = 0; i < 3; i++)
            {
                Vector2 a = points[i], edge = points[(i + 1) % 3] - a, to = p - a;
                distance = Mathf.Min(distance, (to - edge * Mathf.Clamp01(Vector2.Dot(to, edge) / edge.sqrMagnitude)).magnitude);
                float cross = edge.x * to.y - edge.y * to.x;
                positive &= cross >= 0f;
                negative &= cross <= 0f;
            }
            return positive || negative ? -distance : distance;
        }

        private static void Draw(string name, Func<Vector2, (float distance, Color color)> shape, bool outlined = true, Vector4 border = default)
        {
            const float Outline = 0.11f, Soft = 1.5f / IconSize * 2f;
            var texture = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            for (int y = 0; y < IconSize; y++)
                for (int x = 0; x < IconSize; x++)
                {
                    (float distance, Color color) = shape(new Vector2((x + 0.5f) / IconSize * 2f - 1f, (y + 0.5f) / IconSize * 2f - 1f));
                    float inside = Mathf.InverseLerp(Soft, -Soft, distance);
                    Color pixel = outlined ? Color.Lerp(Ink, color, inside) : color;
                    pixel.a = outlined ? Mathf.InverseLerp(Outline + Soft, Outline - Soft, distance) : inside;
                    texture.SetPixel(x, y, pixel);
                }
            SaveSprite(name, texture, border);
        }

        private static void SaveSprite(string name, Texture2D texture, Vector4 border = default)
        {
            string path = $"{Base}UI/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = IconSize;
            importer.spriteBorder = border;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        private static void Vignette()
        {
            var texture = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            for (int y = 0; y < IconSize; y++)
                for (int x = 0; x < IconSize; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f) / IconSize * 2f - Vector2.one;
                    float edge = Mathf.Pow(Mathf.Pow(Mathf.Abs(p.x), 4f) + Mathf.Pow(Mathf.Abs(p.y), 4f), 0.25f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1.05f, edge))));
                }
            SaveSprite("Vignette", texture);
        }

        /// <summary>모델을 투명한 배경으로 찍고 어두운 테두리를 둘러 아이콘으로 만든다.</summary>
        private static void Face(string name, string model, Vector3 center, float size, float yaw)
        {
            var stage = new GameObject("IconStage");
            stage.transform.position = new Vector3(0f, -500f, 0f);
            var item = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(model), stage.transform);
            item.transform.localPosition = Vector3.zero;
            foreach (Renderer part in item.GetComponentsInChildren<Renderer>())
                if (part.name is "Revolver" or "Chalk") part.enabled = false;
            Texture2D shot = Shoot(stage.transform, center, size, yaw, 0f, IconSize, IconSize, Color.clear);
            Object.DestroyImmediate(stage);

            Color[] source = shot.GetPixels(), result = new Color[source.Length];
            const int Reach = 9;
            for (int y = 0; y < IconSize; y++)
                for (int x = 0; x < IconSize; x++)
                {
                    float near = 0f;
                    for (int dy = -Reach; dy <= Reach; dy += 3)
                        for (int dx = -Reach; dx <= Reach; dx += 3)
                        {
                            int px = x + dx, py = y + dy;
                            if (dx * dx + dy * dy <= Reach * Reach && px >= 0 && py >= 0 && px < IconSize && py < IconSize) near = Mathf.Max(near, source[py * IconSize + px].a);
                        }
                    Color own = source[y * IconSize + x];
                    Color mixed = Color.Lerp(Ink, own, own.a);
                    mixed.a = Mathf.Max(near, own.a);
                    result[y * IconSize + x] = mixed;
                }
            shot.SetPixels(result);
            SaveSprite(name, shot);
        }

        private static Texture2D Shoot(Transform stage, Vector3 center, float size, float yaw, float pitch, int width, int height, Color background)
        {
            var camera = new GameObject("IconCamera", typeof(Camera)).GetComponent<Camera>();
            Quaternion turn = Quaternion.Euler(pitch, yaw, 0f);
            camera.transform.SetPositionAndRotation(stage.position + center - turn * Vector3.forward * 60f, turn);
            camera.orthographic = true;
            camera.orthographicSize = size * 0.5f;
            camera.farClipPlane = 200f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;
            Light light = Sun("IconLight", new Vector3(35f, yaw - 30f, 0f), Color.white, 1.6f, LightShadows.None);
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            RenderTexture.active = null;
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(light.gameObject);
            Object.DestroyImmediate(target);
            return texture;
        }

        /// <summary>보드의 입장 팝업에 넣을 그림: 전망대로 달리는 선생님들</summary>
        private static void EntryArt()
        {
            var stage = new GameObject("IconStage");
            stage.transform.position = new Vector3(0f, -500f, 0f);
            void Put(string path, Vector3 position, float yaw, float scale, string clip = null, float at = 0f)
            {
                var item = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), Child(stage.transform, "Item"));
                item.transform.localPosition = Vector3.zero;
                item.transform.parent.localPosition = position;
                item.transform.parent.localRotation = Quaternion.Euler(0f, yaw, 0f);
                item.transform.parent.localScale = Vector3.one * scale;
                foreach (Renderer part in item.GetComponentsInChildren<Renderer>())
                    if (part.name is "Revolver" or "Chalk") part.enabled = false;
                if (clip == null) return;
                AnimationClip motion = AssetDatabase.LoadAllAssetsAtPath(Base + "Moves/HealthWalk_Moves.fbx").OfType<AnimationClip>().First(c => c.name == clip);
                motion.SampleAnimation(item, motion.length * at);
            }
            string teacher = School + "Teacher/Teacher.fbx";
            Put(teacher, new Vector3(-1.5f, 0f, 1.2f), 180f, 1.25f, "RunNaruto", 0.2f);
            Put(teacher, new Vector3(1.55f, 0f, 1.4f), 180f, 1.25f, "RunMarathon", 0.1f);
            Put(teacher, new Vector3(0.3f, 0f, 3.2f), 180f, 2.1f, "RunTitan", 0.45f);
            Put(teacher, new Vector3(0.95f, 0f, -0.3f), 175f, 1.35f, "CrawlFast", 0.3f);
            Put(teacher, new Vector3(-2.7f, 0f, 2.2f), 180f, 1.25f, "RunHealth", 0.3f);
            Put(Avatar, new Vector3(-0.55f, 0f, -1.7f), 178f, 1.3f, "PlayerPanic", 0.2f);
            SaveSprite("Entry", Shoot(stage.transform, new Vector3(-0.3f, 1.05f, 0f), 3.3f, 0f, 9f, 512, 288, new Color(0.55f, 0.83f, 0.97f)));
            Object.DestroyImmediate(stage);
        }

        private static Sprite Icon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Base}UI/{name}.png");

        // ---------- HUD ----------

        private static HealthWalkHud BuildHud(RenderTexture glass)
        {
            var canvas = new GameObject("HealthWalkCanvas", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            Transform root = canvas.transform;

            Image danger = Picture("Danger", root, Icon("Vignette"), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(danger.rectTransform, Vector2.zero, Vector2.one);
            danger.color = new Color(0.95f, 0.05f, 0.08f, 0.6f);
            CanvasGroup dangerGroup = danger.gameObject.AddComponent<CanvasGroup>();
            RectTransform top = Box("LetterboxTop", root, Color.black, new Vector2(0f, 0.88f), Vector2.one), bottom = Box("LetterboxBottom", root, Color.black, Vector2.zero, new Vector2(1f, 0.12f));
            top.pivot = new Vector2(0.5f, 1f);
            bottom.pivot = new Vector2(0.5f, 0f);
            foreach (RectTransform bar in new[] { top, bottom }) bar.offsetMin = bar.offsetMax = Vector2.zero;

            RectTransform run = Rect("Run", root, Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(run, Vector2.zero, Vector2.one);
            CanvasGroup runGroup = run.gameObject.AddComponent<CanvasGroup>();

            // 백미러
            Image frame = Picture("Mirror", run, Icon("Bar"), new Vector2(0.5f, 1f), new Vector2(0f, -132f), new Vector2(700f, 232f), Ink);
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 5f;
            var mask = Picture("Glass", frame.transform, Icon("Bar"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 212f));
            mask.type = Image.Type.Sliced;
            mask.pixelsPerUnitMultiplier = 6f;
            mask.gameObject.AddComponent<Mask>();
            var reflection = Rect("Reflection", mask.transform, Vector2.zero, Vector2.zero, Vector2.zero).gameObject.AddComponent<RawImage>();
            Stretch(reflection.rectTransform, Vector2.zero, Vector2.one);
            reflection.texture = glass;
            // 거울이라 좌우를 뒤집는다. 왼쪽에서 오는 것은 왼쪽에 보인다.
            reflection.uvRect = new Rect(1f, 0f, -1f, 1f);
            reflection.raycastTarget = false;

            // 코스: 입구에서 전망대까지
            Image track = Picture("Course", run, Icon("Bar"), new Vector2(0.5f, 0f), new Vector2(0f, 62f), new Vector2(1240f, 22f), new Color(0.13f, 0.12f, 0.2f, 0.85f));
            track.type = Image.Type.Sliced;
            track.pixelsPerUnitMultiplier = 10f;
            RectTransform line = Rect("Line", track.transform, Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(line, Vector2.zero, Vector2.one);
            line.offsetMin = new Vector2(20f, 0f);
            line.offsetMax = new Vector2(-20f, 0f);
            Picture("Gate", track.transform, Icon("GateIcon"), new Vector2(0f, 0.5f), new Vector2(-46f, 12f), new Vector2(82f, 82f));
            Picture("Tower", track.transform, Icon("TowerIcon"), new Vector2(1f, 0.5f), new Vector2(40f, 34f), new Vector2(128f, 128f));
            Image runner = Picture("Runner", line, Icon("Runner"), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(48f, 48f));
            runner.gameObject.SetActive(false);
            Image face = Picture("Horde", line, Icon("HordeFace"), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(74f, 74f));

            // 얼굴의 앞쪽 끝이 무리의 맨 앞이다.
            face.rectTransform.pivot = new Vector2(0.92f, 0.5f);

            // 달려드는 줄 경고
            CanvasGroup[] warnings = Enumerable.Range(0, 3).Select(i =>
            {
                Image warning = Picture("Warning_" + (i + 1), run, Icon("Warning"), new Vector2(0.5f, 0f), new Vector2((i - 1) * 330f, 215f), new Vector2(150f, 150f));
                return warning.gameObject.AddComponent<CanvasGroup>();
            }).ToArray();

            RectTransform arrowRoot = Rect("Arrow", run, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(230f, 230f));
            CanvasGroup arrowGroup = arrowRoot.gameObject.AddComponent<CanvasGroup>();
            Image arrow = Picture("Icon", arrowRoot, Icon("Arrow"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(230f, 230f));

            // 방향키
            RectTransform keys = Rect("Keys", run, new Vector2(1f, 0f), new Vector2(-210f, 230f), new Vector2(300f, 200f));
            CanvasGroup keysGroup = keys.gameObject.AddComponent<CanvasGroup>();
            foreach ((float x, float y, float turn) in new[] { (-98f, -49f, 180f), (0f, -49f, 270f), (98f, -49f, 0f), (0f, 49f, 90f) })
            {
                Image key = Picture("Key", keys, Icon("Key"), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(104f, 104f));
                Picture("Arrow", key.transform, Icon("KeyArrow"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f)).rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn);
            }

            RectTransform title = Rect("Title", root, new Vector2(0.5f, 0.5f), new Vector2(0f, 130f), new Vector2(1800f, 300f));
            CanvasGroup titleGroup = title.gameObject.AddComponent<CanvasGroup>();
            var text = title.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSharedMaterial = OutlinedText();
            text.text = "건강걷기";
            text.fontSize = 190f;
            text.color = new Color(1f, 0.86f, 0.25f);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            title.localRotation = Quaternion.Euler(0f, 0f, 4f);

            // 다시 하기 (혼자 할 때만)
            Image again = Picture("Again", root, Icon("KeySpace"), new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(210f, 210f));
            CanvasGroup againGroup = again.gameObject.AddComponent<CanvasGroup>();
            Picture("Icon", again.transform, Icon("Again"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f));

            CanvasGroup flash = Box("Flash", root, new Color(1f, 0.98f, 0.92f), Vector2.zero, Vector2.one).gameObject.AddComponent<CanvasGroup>();

            var hud = canvas.gameObject.AddComponent<HealthWalkHud>();
            Set(hud, ("run", runGroup), ("course", line), ("hordeMark", face.rectTransform), ("runnerMark", runner), ("arrow", arrow.rectTransform), ("arrowGroup", arrowGroup), ("warnings", warnings), ("keys", keysGroup), ("danger", dangerGroup), ("flash", flash),
                ("title", title), ("titleGroup", titleGroup), ("again", againGroup), ("letterbox", new[] { top, bottom }));
            return hud;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static RectTransform Box(string name, Transform parent, Color color, Vector2 min, Vector2 max)
        {
            RectTransform rect = Rect(name, parent, min, Vector2.zero, Vector2.zero);
            Stretch(rect, min, max);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static Image Picture(string name, Transform parent, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size, Color? color = null)
        {
            var image = Rect(name, parent, anchor, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color ?? Color.white;
            image.raycastTarget = false;
            return image;
        }

        // ---------- 보드 연결 ----------

        /// <summary>경마장의 입장 팝업을 본떠 건강걷기 것을 만든다.</summary>
        public static void BuildEntry()
        {
            CheckNotPlaying();
            LoadShared();
            string path = Base + "HealthWalkEntry.prefab";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CopyAsset(Race + "Prefabs/HorseRaceEntry.prefab", path);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            var old = new SerializedObject(root.GetComponent<HorseRaceEntryPanel>());
            var panel = root.AddComponent<HealthWalkEntryPanel>();
            Set(panel, new[] { "dim", "card", "cardTimer", "enterButton", "passButton", "waiting", "waitingLabel", "cover" }.Select(name => (name, (object)old.FindProperty(name).objectReferenceValue)).ToArray());
            Object.DestroyImmediate(root.GetComponent<HorseRaceEntryPanel>());
            Transform paper = root.transform.Find("Popup/Card/Paper");
            paper.Find("Art").GetComponent<RawImage>().texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Base + "UI/Entry.png");
            paper.Find("Question").GetComponent<TextMeshProUGUI>().text = "건강걷기";
            paper.Find("Stakes").gameObject.SetActive(false);
            root.name = "HealthWalkEntry";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        /// <summary>열려 있는 보드 씬에 BoardHealthWalk를 더한다. 씬은 저장하지 않는다.</summary>
        public static void ConnectBoard()
        {
            CheckNotPlaying();
            var race = Object.FindAnyObjectByType<BoardHorseRace>(FindObjectsInactive.Include);
            if (race == null) throw new InvalidOperationException("Test_BoardMap을 연 뒤에 실행합니다.");
            if (Object.FindAnyObjectByType<BoardHealthWalk>(FindObjectsInactive.Include) != null) throw new InvalidOperationException("이미 연결되어 있습니다.");

            var bridge = new GameObject("BoardHealthWalk", typeof(Unity.Netcode.NetworkObject), typeof(BoardHealthWalk));
            SceneManager.MoveGameObjectToScene(bridge, race.gameObject.scene);
            var entry = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Base + "HealthWalkEntry.prefab"), bridge.transform);
            var source = new SerializedObject(race);
            SerializedProperty paused = source.FindProperty("pausedOnBoard");
            Set(bridge.GetComponent<BoardHealthWalk>(), ("board", source.FindProperty("board").objectReferenceValue), ("status", source.FindProperty("status").objectReferenceValue), ("panel", entry.GetComponent<HealthWalkEntryPanel>()),
                ("pausedOnBoard", Enumerable.Range(0, paused.arraySize).Select(i => paused.GetArrayElementAtIndex(i).objectReferenceValue).ToArray()));
            EditorSceneManager.MarkSceneDirty(bridge.scene);

            if (EditorBuildSettings.scenes.All(scene => scene.path != ScenePath))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(ScenePath, true)).ToArray();
        }
    }
}
