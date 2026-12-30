using System;
using System.IO;
using System.Linq;
using HaemulBibim.HealthWalk;
using HorseRace;
using HorseRace.Racing.CoreSystem;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HaemulBibim.OfficeEscape.EditorTools
{
    /// <summary>OfficeEscape.unity에 진행, 화면 표시, 인트로, 결과 자리를 얹는다. OfficeEscapeBuilder.BuildScene이 부른다.</summary>
    public static class OfficeEscapeScreenBuilder
    {
        private const string Base = "Assets/_Base/OfficeEscape/", Race = "Assets/_Base/HorseRace/", Walk = "Assets/_Base/HealthWalk/", Arm = "Assets/_Base/ArmWrestle/", Colors = "Assets/_Base/ColorMemory/";
        private static readonly Color Ink = new(0.13f, 0.12f, 0.2f), Yellow = new(1f, 0.82f, 0.2f);
        private static readonly Vector2 Middle = new(0.5f, 0.5f), Top = new(0.5f, 1f), Left = new(0f, 0.5f);

        internal static TMP_FontAsset Font => AssetDatabase.FindAssets("Recipekorea t:TMP_FontAsset", new[] { Race + "Fonts" }).Select(id => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(id))).First();
        internal static Material OutlinedText => AssetDatabase.LoadAssetAtPath<Material>(Walk + "UI/Text_Outline.mat");
        internal static Sprite Icon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Base}UI/{name}.png");

        internal static void ImportIcons()
        {
            AssetDatabase.Refresh();
            foreach (string file in Directory.GetFiles(Base + "UI", "*.png"))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
        }

        internal static void Build(Camera camera, OfficePatrolMap map, BossPatrol boss, OfficePlayer player)
        {
            var game = new GameObject("Game", typeof(OfficeEscapeGame)).GetComponent<OfficeEscapeGame>();
            Transform root = game.transform;
            // 부장님 자리에서 가장 먼 앞줄에 나란히 선다.
            Transform[] starts = new[] { -0.75f, 0.75f, -2.25f, 2.25f }.Select((x, i) => Spot("Start_" + (i + 1), root, map.nodes[map.NearestNode(new Vector3(x, 0f, 4.5f))].position, Vector3.back)).ToArray();
            Transform door = Spot("Door", root, new Vector3(-8.25f, 0f, -5f), Vector3.back);
            // 시작한 앞줄에 나란히 선다. 가운데가 1등이고, 화면 왼쪽이 +X다.
            Transform[] podium = new[] { new Vector3(0f, 0f, 4.75f), new Vector3(1.6f, 0f, 4.45f), new Vector3(-1.75f, 0f, 4.45f), new Vector3(3.05f, 0f, 4.45f) }.Select((at, i) => Spot("Podium_" + (i + 1), root, at, Vector3.forward)).ToArray();
            Transform scold = Spot("ScoldSpot", root, new Vector3(-0.85f, 0f, 4.5f), Vector3.right);
            var viewAt = new Vector3(0f, 3f, 11.6f);
            Transform result = Spot("ResultView", root, viewAt, new Vector3(0f, 1.05f, 4.4f) - viewAt);

            AudioSource effects = Source(root, "Effects", 1f), music = Source(root, "Music", 0.4f);
            // 인트로 소리는 채널로 방송된다. 듣는 쪽이 씬에 있어야 들린다.
            var introSound = new GameObject("IntroSound", typeof(AudioSource), typeof(HorseRace.Racing.CoreSystem.SoundManager));
            introSound.transform.SetParent(root, false);
            Set(introSound.GetComponent<HorseRace.Racing.CoreSystem.SoundManager>(), ("_soundChannel", AssetDatabase.LoadAssetAtPath<Object>(Race + "Data/SoundEventChannel.asset")));
            music.loop = true;
            AudioClip victory = AssetDatabase.FindAssets("GANGNAM t:AudioClip", new[] { Race + "Audio" }).Select(id => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(id))).First();
            Set(game, ("view", camera), ("map", map), ("boss", boss), ("playerPrefab", player), ("starts", starts), ("door", door), ("podium", podium), ("scoldSpot", scold), ("resultView", result),
                ("confetti", Confetti(root)), ("intro", BuildIntro(map.transform.InverseTransformPoint(boss.transform.position))), ("hud", BuildHud()), ("effects", effects), ("music", music),
                ("goSound", Clip(Colors + "Audio/Go.wav")), ("pressSound", Clip(Arm + "Audio/Open.wav")), ("gaugeSound", Clip(Arm + "Audio/Good.wav")), ("alertSound", Clip(Walk + "Audio/Warn.wav")),
                ("caughtSound", Clip(Walk + "Audio/Scream.wav")), ("slamSound", Clip(Walk + "Audio/Tackle.wav")), ("leaveSound", Clip("Assets/_Base/SchoolDance/Audio/Pop.wav")), ("tickSound", Clip(Colors + "Audio/Tick.wav")),
                ("cheerSound", Clip(Race + "Audio/Children yay.ogg")), ("workMusic", Clip(Walk + "Audio/Chase.wav")), ("victoryMusic", victory));
        }

        private static OfficeEscapeHud BuildHud()
        {
            Transform root = Canvas("Hud", 10);
            Image vignette = Picture("Danger", root, WalkIcon("Vignette"), Middle, Vector2.zero, Vector2.zero, new Color(1f, 0.12f, 0.08f, 0.55f));
            Stretch(vignette.rectTransform);

            RectTransform board = Rect("Board", root, Top, Vector2.zero, Vector2.zero);
            var hud = root.gameObject.AddComponent<OfficeEscapeHud>();
            var serialized = new SerializedObject(hud);
            SerializedProperty cards = serialized.FindProperty("cards");
            cards.arraySize = 4;
            for (int i = 0; i < 4; i++) BuildCard(board, cards.GetArrayElementAtIndex(i), i);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            RectTransform clock = Rect("Clock", root, new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(760f, 34f));
            Image back = Pill("Back", clock, Middle, Vector2.zero, new Vector2(760f, 34f), Ink);
            Image track = Pill("Track", back.transform, Middle, Vector2.zero, new Vector2(748f, 22f), new Color(0.3f, 0.28f, 0.42f));
            track.gameObject.AddComponent<Mask>();
            Image fill = Picture("Fill", track.transform, null, Middle, Vector2.zero, Vector2.zero, Color.white);
            Stretch(fill.rectTransform);
            TextMeshProUGUI seconds = Text("Seconds", clock, Middle, new Vector2(-440f, 6f), new Vector2(200f, 110f), 76f);

            Image retry = Picture("Retry", root, WalkIcon("KeySpace"), new Vector2(0.5f, 0f), new Vector2(0f, 90f), Vector2.one * 210f, Color.white);
            Picture("Icon", retry.transform, WalkIcon("Again"), Middle, Vector2.zero, Vector2.one * 60f, Color.white);
            Image flash = Picture("Flash", root, null, Middle, Vector2.zero, Vector2.zero, new Color(1f, 0.98f, 0.92f));
            Stretch(flash.rectTransform);
            Set(hud, ("board", Group(board)), ("clock", Group(clock)), ("flash", Group(flash)), ("danger", Group(vignette)), ("clockFill", fill.rectTransform), ("clockImage", fill), ("seconds", seconds), ("retry", retry.gameObject));
            return hud;
        }

        private static void BuildCard(Transform board, SerializedProperty card, int index)
        {
            RectTransform root = Rect("Card_" + (index + 1), board, Middle, new Vector2(0f, -66f), new Vector2(390f, 92f));
            Image frame = Pill("Frame", root, Middle, Vector2.zero, new Vector2(402f, 104f), Yellow);
            Pill("Back", root, Middle, Vector2.zero, new Vector2(390f, 92f), Ink);
            Image face = Picture("Face", root, AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"), Left, new Vector2(48f, 0f), Vector2.one * 66f, Color.white);
            Image left = Picture("Left", root, Icon("Left"), Left, new Vector2(48f, 0f), Vector2.one * 84f, Color.white);
            Image down = Picture("Down", root, Icon("Down"), Left, new Vector2(48f, 0f), Vector2.one * 80f, Color.white);
            TextMeshProUGUI name = Text("Name", root, Left, new Vector2(230f, 20f), new Vector2(280f, 44f), 32f);
            name.alignment = TextAlignmentOptions.Left;
            name.overflowMode = TextOverflowModes.Ellipsis;
            Image[] cells = Enumerable.Range(0, OfficeEscapeMatch.GaugeSize).Select(i => Pill("Cell_" + (i + 1), root, Left, new Vector2(116f + i * 56f, -20f), new Vector2(50f, 26f), Color.white)).ToArray();

            void Put(string field, Object value) => card.FindPropertyRelative(field).objectReferenceValue = value;
            Put("root", root);
            Put("face", face);
            Put("name", name);
            Put("frame", frame.gameObject);
            Put("left", left.gameObject);
            Put("down", down.gameObject);
            SerializedProperty list = card.FindPropertyRelative("cells");
            list.arraySize = cells.Length;
            for (int i = 0; i < cells.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = cells[i];
        }

        private static HorseRaceIntro BuildIntro(Vector3 boss)
        {
            Transform canvas = Canvas("Intro", 20);
            RectTransform tiles = Rect("Tiles", canvas, Middle, Vector2.zero, Vector2.zero);
            Stretch(tiles);
            TextMeshProUGUI text = Text("Title", canvas, Middle, new Vector2(0f, 60f), new Vector2(1800f, 300f), 200f);
            text.text = "칼퇴근 대작전!";
            text.color = Yellow;
            var intro = canvas.gameObject.AddComponent<HorseRaceIntro>();
            Object Sound(string name) => AssetDatabase.LoadAssetAtPath<Object>($"{Race}Data/{name}.asset");
            Set(intro, ("tileRoot", tiles), ("title", text.rectTransform), ("titleGroup", Group(text)), ("soundChannel", AssetDatabase.LoadAssetAtPath<Object>(Race + "Data/SoundEventChannel.asset")),
                ("hitSound", Sound("Intro_Hit")), ("riseSound", Sound("Intro_Rise")), ("titleSound", Sound("Intro_Title")));
            var serialized = new SerializedObject(intro);
            serialized.FindProperty("returnPosition").vector3Value = new Vector3(7f, 5f, 8f);
            serialized.FindProperty("returnLookAt").vector3Value = new Vector3(0f, 0f, 0f);
            SerializedProperty shots = serialized.FindProperty("shots");
            shots.arraySize = 0;
            // 시계, 버튼, 부장님 얼굴 순으로 보여 준다.
            Shot(shots, "시계", new Vector3(1.2f, 1.7f, -2.6f), new Vector3(-0.8f, 2.15f, -5.2f), new Vector3(-0.35f, 0f, -0.3f), 6f, 34f, new RectInt(0, 0, 8, 9));
            Shot(shots, "버튼", new Vector3(-1.5f, 1.25f, -0.6f), new Vector3(-1.88f, 0.62f, -1.89f), new Vector3(-0.3f, 0f, -0.15f), -8f, 34f, new RectInt(8, 0, 8, 9));
            Shot(shots, "부장님", boss + new Vector3(0.55f, 0.5f, 1.75f), boss + new Vector3(0f, 0.55f, 0f), new Vector3(-0.25f, 0f, -0.45f), 7f, 40f, new RectInt(0, 3, 16, 3), new RectInt(0, 1, 16, 7));
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return intro;
        }

        private static void Shot(SerializedProperty shots, string name, Vector3 position, Vector3 lookAt, Vector3 drift, float roll, float fov, params RectInt[] windows)
        {
            SerializedProperty shot = shots.GetArrayElementAtIndex(shots.arraySize++);
            shot.FindPropertyRelative("name").stringValue = name;
            shot.FindPropertyRelative("fromFirstSeat").boolValue = false;
            shot.FindPropertyRelative("position").vector3Value = position;
            shot.FindPropertyRelative("lookAt").vector3Value = lookAt;
            shot.FindPropertyRelative("drift").vector3Value = drift;
            shot.FindPropertyRelative("roll").floatValue = roll;
            shot.FindPropertyRelative("fieldOfView").floatValue = fov;
            shot.FindPropertyRelative("duration").floatValue = 0.75f;
            SerializedProperty list = shot.FindPropertyRelative("windows");
            list.arraySize = windows.Length;
            for (int i = 0; i < windows.Length; i++) list.GetArrayElementAtIndex(i).rectIntValue = windows[i];
        }

        private static ParticleSystem Confetti(Transform parent)
        {
            var system = new GameObject("Confetti", typeof(ParticleSystem)).GetComponent<ParticleSystem>();
            system.transform.SetParent(parent, false);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = main.loop = false;
            main.duration = 6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.gravityModifier = 0.5f;
            var gradient = new Gradient { mode = GradientMode.Fixed };
            Color[] colors = { new(0.95f, 0.25f, 0.3f), Yellow, new(0.3f, 0.8f, 0.45f), new(0.3f, 0.6f, 1f), new(0.75f, 0.45f, 1f), Color.white };
            gradient.SetKeys(colors.Select((color, i) => new GradientColorKey(color, (i + 1) / 6f)).ToArray(), new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(gradient) { mode = ParticleSystemGradientMode.RandomColor };
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 110), new ParticleSystem.Burst(0.5f, 40, 40, 9, 0.6f) });
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 34f;
            shape.radius = 0.4f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            system.GetComponent<ParticleSystemRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Arm + "Models/Sparks.mat");
            return system;
        }

        // ---------- 보드 ----------

        /// <summary>열려 있는 보드 씬에 BoardOfficeEscape를 더하고 빌드 목록에 씬을 넣는다. 씬은 저장하지 않는다.</summary>
        public static BoardOfficeEscape ConnectBoard()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Play 중에는 연결할 수 없습니다.");
            var race = Object.FindAnyObjectByType<BoardHorseRace>(FindObjectsInactive.Include);
            if (race == null) throw new InvalidOperationException("Test_BoardMap을 연 뒤에 실행합니다.");
            if (Object.FindAnyObjectByType<BoardOfficeEscape>(FindObjectsInactive.Include) != null) throw new InvalidOperationException("이미 연결되어 있습니다.");

            var bridge = new GameObject("BoardOfficeEscape", typeof(Unity.Netcode.NetworkObject), typeof(BoardOfficeEscape));
            SceneManager.MoveGameObjectToScene(bridge, race.gameObject.scene);
            var cover = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Walk + "HealthWalkEntry.prefab"), bridge.transform);
            cover.name = "Cover";
            var source = new SerializedObject(race);
            SerializedProperty paused = source.FindProperty("pausedOnBoard");
            Set(bridge.GetComponent<BoardOfficeEscape>(), ("board", source.FindProperty("board").objectReferenceValue), ("panel", cover.GetComponent<HealthWalkEntryPanel>()),
                ("pausedOnBoard", Enumerable.Range(0, paused.arraySize).Select(i => paused.GetArrayElementAtIndex(i).objectReferenceValue).ToArray()));
            EditorSceneManager.MarkSceneDirty(bridge.scene);

            string path = Base + "OfficeEscape.unity";
            if (EditorBuildSettings.scenes.All(scene => scene.path != path))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(path, true)).ToArray();
            return bridge.GetComponent<BoardOfficeEscape>();
        }

        // ---------- 부품 ----------

        private static Sprite WalkIcon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Walk}UI/{name}.png");
        private static AudioClip Clip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);

        private static Transform Spot(string name, Transform parent, Vector3 position, Vector3 forward)
        {
            var spot = new GameObject(name).transform;
            spot.SetParent(parent, false);
            spot.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
            return spot;
        }

        private static AudioSource Source(Transform parent, string name, float volume)
        {
            var source = new GameObject(name, typeof(AudioSource)).GetComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            return source;
        }

        private static Transform Canvas(string name, int order)
        {
            var canvas = new GameObject(name, typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas.transform;
        }

        private static CanvasGroup Group(Component target)
        {
            var group = target.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            return group;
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

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Image Picture(string name, Transform parent, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var image = Rect(name, parent, anchor, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Image Pill(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            Image image = Picture(name, parent, WalkIcon("Bar"), anchor, position, size, color);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 6f;
            return image;
        }

        private static TextMeshProUGUI Text(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 box, float size)
        {
            var label = Rect(name, parent, anchor, position, box).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = Font;
            label.fontSharedMaterial = OutlinedText;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private static void Set(Component target, params (string name, object value)[] fields)
        {
            var serialized = new SerializedObject(target);
            foreach ((string name, object value) in fields)
            {
                SerializedProperty property = serialized.FindProperty(name) ?? throw new ArgumentException($"{target.GetType().Name}.{name}");
                if (value is Array list)
                {
                    property.arraySize = list.Length;
                    for (int i = 0; i < list.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = (Object)list.GetValue(i);
                }
                else
                {
                    var asset = value as Object;
                    if (!asset) throw new ArgumentException($"{target.GetType().Name}.{name}이 비었습니다.");
                    property.objectReferenceValue = asset;
                }
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
