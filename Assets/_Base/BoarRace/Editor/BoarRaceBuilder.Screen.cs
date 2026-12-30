using System;
using System.IO;
using System.Linq;
using HaemulBibim.Board;
using HaemulBibim.HealthWalk;
using HorseRace;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HaemulBibim.BoarRace.EditorTools
{
    // 화면 그림과 HUD, 보드 연결
    public static partial class BoarRaceBuilder
    {
        // ---------- 아이콘 ----------
        // 거리 함수로 그려 가장자리가 매끄럽다. 좌표는 -1~1이고 값이 음수면 안쪽이다.

        private const int IconSize = 256;

        public static void DrawIcons()
        {
            CheckNotPlaying();
            Directory.CreateDirectory(Base + "UI");
            // 손잡이에서 S자로 휘어져 나온 채찍
            Vector2[] lash = Enumerable.Range(0, 40).Select(i =>
            {
                float t = i / 39f, r = 1f - t;
                return r * r * r * new Vector2(-0.3f, -0.3f) + 3f * r * r * t * new Vector2(-0.2f, 1.25f) + 3f * r * t * t * new Vector2(0.45f, -1.25f) + t * t * t * new Vector2(0.72f, 0.72f);
            }).ToArray();
            Draw("Whip", p =>
            {
                float handle = Line(p, new Vector2(-0.66f, -0.72f), new Vector2(-0.32f, -0.32f)) - 0.12f, cord = float.MaxValue;
                for (int i = 0; i + 1 < lash.Length; i++) cord = Mathf.Min(cord, Line(p, lash[i], lash[i + 1]) - Mathf.Lerp(0.085f, 0.04f, i / 39f));
                return (Union(handle, cord), handle < cord ? new Color(0.93f, 0.33f, 0.24f) : new Color(1f, 0.84f, 0.5f));
            });
            Draw("Aim", p =>
            {
                float ring = Mathf.Abs(p.magnitude - 0.62f) - 0.07f, ticks = float.MaxValue;
                for (int i = 0; i < 4; i++)
                {
                    float angle = i * Mathf.PI / 2f;
                    var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    ticks = Mathf.Min(ticks, Line(p, way * 0.46f, way * 0.82f) - 0.07f);
                }
                return (Union(ring, ticks), new Color(1f, 0.3f, 0.2f));
            });
            Draw("Flag", p =>
            {
                float pole = Box(p - new Vector2(-0.55f, 0f), new Vector2(0.05f, 0.78f)), cloth = Box(p - new Vector2(0.12f, 0.32f), new Vector2(0.58f, 0.42f));
                bool dark = (Mathf.FloorToInt((p.x + 0.46f) / 0.29f) + Mathf.FloorToInt((p.y + 0.1f) / 0.28f)) % 2 == 0;
                return (Union(pole, cloth), cloth < pole && dark ? Ink : Color.white);
            });
            BoarFace();
            AssetDatabase.SaveAssets();
        }

        private static float Line(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 way = b - a;
            return (p - a - way * Mathf.Clamp01(Vector2.Dot(p - a, way) / way.sqrMagnitude)).magnitude;
        }

        private static float Union(float a, float b) => Mathf.Min(a, b);

        private static float Box(Vector2 p, Vector2 half)
        {
            var d = new Vector2(Mathf.Abs(p.x) - half.x, Mathf.Abs(p.y) - half.y);
            return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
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
            ImportSprite(path, border);
        }

        private static void ImportSprite(string path, Vector4 border = default)
        {
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = IconSize;
            importer.spriteBorder = border;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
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

        // 머리 모델은 목이 원점이라 정면에서 찍는다.
        private static void BoarFace() => Face("BoarFace", Base + "Props/Boar_Head.fbx", new Vector3(0f, 0.02f, 0f), 1.12f, 180f);

        private static Sprite Icon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Base}UI/{name}.png");
        private static Sprite WalkIcon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Walk}UI/{name}.png");

        // ---------- HUD ----------

        private static BoarRaceHud BuildHud()
        {
            var canvas = new GameObject("BoarRaceCanvas", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            Transform root = canvas.transform;
            var middle = new Vector2(0.5f, 0.5f);

            Image hurt = Picture("Hurt", root, WalkIcon("Vignette"), middle, Vector2.zero, Vector2.zero, new Color(0.95f, 0.08f, 0.05f, 0.75f));
            Stretch(hurt.rectTransform, Vector2.zero, Vector2.one);
            RectTransform top = Box("LetterboxTop", root, Color.black, new Vector2(0f, 0.88f), Vector2.one), bottom = Box("LetterboxBottom", root, Color.black, Vector2.zero, new Vector2(1f, 0.12f));
            top.pivot = new Vector2(0.5f, 1f);
            bottom.pivot = new Vector2(0.5f, 0f);
            foreach (RectTransform bar in new[] { top, bottom }) bar.offsetMin = bar.offsetMax = Vector2.zero;

            RectTransform run = Rect("Run", root, Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(run, Vector2.zero, Vector2.one);

            // 코스: 위쪽에 얇게. 가운데 눈높이의 길을 가리지 않는다.
            Image track = Picture("Course", run, WalkIcon("Bar"), new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(1100f, 22f), new Color(Ink.r, Ink.g, Ink.b, 0.85f));
            track.type = Image.Type.Sliced;
            track.pixelsPerUnitMultiplier = 10f;
            RectTransform line = Rect("Line", track.transform, Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(line, Vector2.zero, Vector2.one);
            line.offsetMin = new Vector2(20f, 0f);
            line.offsetMax = new Vector2(-20f, 0f);
            foreach (float leap in BoarCourse.Leaps)
            {
                RectTransform gap = Rect("Leap", line, middle, Vector2.zero, new Vector2(0f, 22f));
                gap.anchorMin = new Vector2(leap / BoarCourse.Length, 0.5f);
                gap.anchorMax = new Vector2((leap + BoarCourse.LeapLength) / BoarCourse.Length, 0.5f);
                gap.gameObject.AddComponent<Image>().color = new Color(1f, 0.55f, 0.25f);
            }
            Picture("Goal", track.transform, Icon("Flag"), new Vector2(1f, 0.5f), new Vector2(40f, 18f), new Vector2(92f, 92f));
            Image runner = Picture("Runner", line, WalkIcon("Runner"), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(52f, 52f));
            runner.gameObject.SetActive(false);

            TextMeshProUGUI rank = Label("Rank", run, new Vector2(0f, 0f), new Vector2(170f, 150f), 250f);
            rank.rectTransform.sizeDelta = new Vector2(300f, 300f);

            // 채찍: 다 차면 휘두를 수 있다.
            RectTransform whip = Rect("Whip", run, new Vector2(1f, 0f), new Vector2(-150f, 145f), new Vector2(190f, 190f));
            Picture("Back", whip, WalkIcon("Runner"), middle, Vector2.zero, new Vector2(230f, 230f), new Color(0.42f, 0.34f, 0.36f));
            Image fill = Picture("Fill", whip, WalkIcon("Runner"), middle, Vector2.zero, new Vector2(230f, 230f), new Color(1f, 0.62f, 0.2f));
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            Image icon = Picture("Icon", whip, Icon("Whip"), middle, Vector2.zero, new Vector2(142f, 142f));

            // 처음에만 뜨는 키: 방향과 채찍
            RectTransform keys = Rect("Keys", run, new Vector2(0.5f, 0f), new Vector2(0f, 175f), new Vector2(700f, 130f));
            foreach ((float x, float turn) in new[] { (-250f, 180f), (-140f, 0f) })
            {
                Image key = Picture("Key", keys, WalkIcon("Key"), middle, new Vector2(x, 0f), new Vector2(112f, 112f));
                Picture("Arrow", key.transform, WalkIcon("KeyArrow"), middle, Vector2.zero, new Vector2(100f, 100f)).rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn);
            }
            Image space = Picture("Space", keys, WalkIcon("KeySpace"), middle, new Vector2(110f, 0f), new Vector2(230f, 230f));
            Picture("Mark", space.transform, WalkIcon("KeySpaceMark"), middle, Vector2.zero, new Vector2(150f, 150f));
            Picture("Whip", keys, Icon("Whip"), middle, new Vector2(290f, 4f), new Vector2(118f, 118f));

            TextMeshProUGUI count = Label("Count", root, middle, new Vector2(0f, 110f), 420f);
            count.color = new Color(1f, 0.83f, 0.25f);
            TextMeshProUGUI title = Label("Title", root, middle, new Vector2(0f, 130f), 190f);
            title.text = "멧돼지 라이딩";
            title.color = new Color(1f, 0.76f, 0.24f);
            title.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 4f);

            // 다시 하기 (혼자 할 때만)
            Image again = Picture("Again", root, WalkIcon("KeySpace"), new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(210f, 210f));
            Picture("Icon", again.transform, WalkIcon("Again"), middle, Vector2.zero, new Vector2(60f, 60f));
            RectTransform flash = Box("Flash", root, new Color(1f, 0.96f, 0.86f), Vector2.zero, Vector2.one);

            CanvasGroup Group(Component item) => item.gameObject.AddComponent<CanvasGroup>();
            var hud = canvas.gameObject.AddComponent<BoarRaceHud>();
            Set(hud, ("run", Group(run)), ("course", line), ("runnerMark", runner), ("rank", rank), ("whipFill", fill), ("whipIcon", icon.rectTransform), ("count", count), ("keys", Group(keys)), ("hurt", Group(hurt)), ("flash", Group(flash)),
                ("title", title.rectTransform), ("titleGroup", Group(title)), ("again", Group(again)), ("letterbox", new[] { top, bottom }));
            SetColors(hud, "rankColors", RankColors);
            return hud;
        }

        private static TextMeshProUGUI Label(string name, Transform parent, Vector2 anchor, Vector2 position, float size)
        {
            var label = Rect(name, parent, anchor, position, new Vector2(1800f, size * 1.4f)).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSharedMaterial = OutlinedText();
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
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

        /// <summary>열려 있는 보드 씬에 BoardBoarRace를 더한다. 씬은 저장하지 않는다. 룰렛에는 MiniGameRouletteBuilder가 넣는다.</summary>
        public static BoardBoarRace ConnectBoard()
        {
            CheckNotPlaying();
            var race = Object.FindAnyObjectByType<BoardHorseRace>(FindObjectsInactive.Include);
            if (race == null) throw new InvalidOperationException("Test_BoardMap을 연 뒤에 실행합니다.");
            if (Object.FindAnyObjectByType<BoardBoarRace>(FindObjectsInactive.Include) != null) throw new InvalidOperationException("이미 연결되어 있습니다.");

            var bridge = new GameObject("BoardBoarRace", typeof(Unity.Netcode.NetworkObject), typeof(BoardBoarRace));
            SceneManager.MoveGameObjectToScene(bridge, race.gameObject.scene);
            // 드나들 때 화면을 가리는 데만 쓴다.
            var entry = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Walk + "HealthWalkEntry.prefab"), bridge.transform);
            var source = new SerializedObject(race);
            SerializedProperty paused = source.FindProperty("pausedOnBoard");
            Set(bridge.GetComponent<BoardBoarRace>(), ("board", source.FindProperty("board").objectReferenceValue), ("panel", entry.GetComponent<HealthWalkEntryPanel>()),
                ("pausedOnBoard", Enumerable.Range(0, paused.arraySize).Select(i => paused.GetArrayElementAtIndex(i).objectReferenceValue).ToArray()));

            // 라운드 룰렛의 후보와, 이번 판에 처음 나올 때 뜨는 안내에도 넣는다. 둘의 이름이 같아야 안내가 뜬다.
            const string title = "멧돼지 라이딩";
            ImportSprite(Base + "UI/Roulette.png");
            var picture = AssetDatabase.LoadAssetAtPath<Sprite>(Base + "UI/Roulette.png");
            var roulette = new SerializedObject(Object.FindAnyObjectByType<BoardMiniGames>(FindObjectsInactive.Include));
            SerializedProperty row = AddRow(roulette.FindProperty("games"));
            row.FindPropertyRelative("name").stringValue = title;
            row.FindPropertyRelative("picture").objectReferenceValue = picture;
            row.FindPropertyRelative("game").objectReferenceValue = bridge.GetComponent<BoardBoarRace>();
            roulette.ApplyModifiedPropertiesWithoutUndo();

            var tutorial = new SerializedObject(AssetDatabase.LoadMainAssetAtPath("Assets/_Base/Tutorial/Resources/TutorialAssets.asset"));
            SerializedProperty guide = AddRow(tutorial.FindProperty("guides"));
            guide.FindPropertyRelative("key").stringValue = guide.FindPropertyRelative("title").stringValue = title;
            guide.FindPropertyRelative("line").stringValue = "멧돼지를 몰아 제일 먼저 결승선을 넘게!\n채찍은 상대를 때리고, 야생 멧돼지에겐 올라탄다네.";
            guide.FindPropertyRelative("picture").objectReferenceValue = picture;
            SerializedProperty keys = guide.FindPropertyRelative("controls");
            keys.arraySize = 2;
            foreach ((int i, string key, string action) in new[] { (0, "← →", "피하기"), (1, "Space", "채찍") })
            {
                keys.GetArrayElementAtIndex(i).FindPropertyRelative("key").stringValue = key;
                keys.GetArrayElementAtIndex(i).FindPropertyRelative("action").stringValue = action;
            }
            tutorial.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(bridge.scene);

            if (EditorBuildSettings.scenes.All(scene => scene.path != ScenePath))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(ScenePath, true)).ToArray();
            return bridge.GetComponent<BoardBoarRace>();
        }

        private static SerializedProperty AddRow(SerializedProperty list)
        {
            list.arraySize++;
            return list.GetArrayElementAtIndex(list.arraySize - 1);
        }
    }
}
