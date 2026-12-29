using System;
using System.IO;
using System.Linq;
using HaemulBibim.Board;
using HaemulBibim.HealthWalk;
using HorseRace;
using HorseRace.Racing.CoreSystem;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HaemulBibim.ArmWrestle.EditorTools
{
    /// <summary>
    /// Source~에서 내보낸 모델과 소리로 ArmWrestle.unity를 통째로 만든다.
    /// 다시 만들면 손으로 고친 내용이 사라지므로 메뉴에 두지 않았다.
    /// </summary>
    public static class ArmWrestleBuilder
    {
        private const string Base = "Assets/_Base/ArmWrestle/";
        public const string ScenePath = Base + "ArmWrestle.unity";
        private const string Race = "Assets/_Base/HorseRace/", Walk = "Assets/_Base/HealthWalk/", Stage = "Assets/_Base/ColorMemory/Models/";
        private const string Avatar = "Assets/_Base/BoardPlayer/BoardPlayer.prefab";
        private const string SurfaceSource = "Assets/_Member/Latte_Lover/BoardIsland/BoardTownKit/BoardTown_Surface.mat";
        // 탁자를 비스듬히 돌려 팔이 넘어가는 방향이 화면의 좌우로 보이게 한다.
        private const float DuelYaw = 32f;
        private static readonly Color Ink = new(0.13f, 0.12f, 0.2f), Yellow = new(1f, 0.82f, 0.2f);
        private static readonly Vector2 Middle = new(0.5f, 0.5f);

        private static TMP_FontAsset font;

        public static void ImportAssets()
        {
            CheckNotPlaying();
            var texture = (TextureImporter)AssetImporter.GetAtPath(Base + "Models/Ring_Palette.png");
            texture.mipmapEnabled = false;
            texture.filterMode = FilterMode.Point;
            texture.textureCompression = TextureImporterCompression.Uncompressed;
            texture.SaveAndReimport();
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(Base + "Models/Ring_Palette.png");
            Material surface = Mat("Ring_Palette", () => new Material(AssetDatabase.LoadAssetAtPath<Material>(SurfaceSource)));
            surface.SetTexture("_BaseMap", map);
            Material glow = Mat("Ring_Glow", () => new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            glow.SetTexture("_BaseMap", map);
            glow.SetColor("_BaseColor", new Color(1.7f, 1.7f, 1.7f));
            Mat("Sparks", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
            foreach (string path in Directory.GetFiles(Base + "Models", "*.fbx"))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = importer.importCameras = importer.importLights = false;
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Ring_Palette"), surface);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Ring_Glow"), glow);
                importer.SaveAndReimport();
            }
            DrawIcons();
            AssetDatabase.SaveAssets();
        }

        /// <summary>열려 있는 씬은 그대로 두고 뒤에서 만들어 저장한다.</summary>
        public static void BuildScene()
        {
            CheckNotPlaying();
            Scene previous = SceneManager.GetActiveScene();
            if (previous.path == ScenePath) throw new InvalidOperationException("다른 씬을 연 뒤에 실행합니다.");
            LoadFont();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                Build();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void Build()
        {
            Transform arena = new GameObject("Arena").transform;
            Prop(Base + "Models/Ring.fbx", arena, Vector3.zero);
            Prop(Base + "Models/Stand.fbx", arena, new Vector3(0f, 0.06f, 3.5f));
            // 색깔 맞추기 무대의 관객석과 커튼을 줄여서 쓴다.
            Transform hall = new GameObject("Hall").transform;
            hall.SetParent(arena, false);
            hall.localPosition = new Vector3(0f, -0.77f, 0f);
            hall.localScale = Vector3.one * 0.42f;
            foreach (string model in new[] { "Floor", "Curtain", "Crowd_L", "Crowd_R" }) Prop($"{Stage}{model}.fbx", hall, Vector3.zero);
            for (int i = 1; i <= 2; i++) Prop($"{Stage}Arch_{i}.fbx", hall, new Vector3(0f, 0.4f, 12f + i * 2.2f));
            Prop(Stage + "Truss.fbx", hall, new Vector3(0f, 9.6f, 5f));

            Transform duel = new GameObject("Duel").transform;
            duel.rotation = Quaternion.Euler(0f, DuelYaw, 0f);
            Prop(Base + "Models/Table.fbx", duel, Vector3.zero);
            Transform top = Point("TableTop", duel, new Vector3(0f, 0.5f, 0f));
            Transform stand = new GameObject("Spectators").transform;
            stand.position = new Vector3(0f, 0.065f, 3.4f);
            ArmWrestler[] seats =
            {
                Seat("Fighter_Left", duel, new Vector3(-0.47f, 0f, 0f), 90f), Seat("Fighter_Right", duel, new Vector3(0.47f, 0f, 0f), -90f),
                Seat("Spectator_1", stand, new Vector3(-0.8f, 0f, 0f), 180f), Seat("Spectator_2", stand, new Vector3(0.8f, 0f, 0f), 180f)
            };
            Transform crown = Prop(Base + "Models/Crown.fbx", arena, Vector3.zero);
            Transform winner = Point("WinnerSpot", arena, new Vector3(-0.62f, 0f, -1.15f)), loser = Point("LoserSpot", arena, new Vector3(0.62f, 0f, -1.15f));

            var camera = new GameObject("Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            camera.transform.position = new Vector3(0f, 1.42f, -2.4f);
            camera.transform.LookAt(new Vector3(0f, 0.68f, 0f));
            camera.fieldOfView = 40f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 80f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.03f, 0.12f);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            new GameObject("Volume", typeof(Volume)).GetComponent<Volume>().sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Stage + "ColorMemory_Profile.asset");
            BuildLights();

            Transform audio = new GameObject("Audio").transform;
            AudioSource music = Source(audio, "Music", Clip("Fight"), 0.4f), crowd = Source(audio, "Crowd", Clip("Crowd"), 0.28f), effects = Source(audio, "Effects", null, 1f);
            var channel = AssetDatabase.LoadAssetAtPath<Object>(Race + "Data/SoundEventChannel.asset");
            var introSound = new GameObject("IntroSound", typeof(AudioSource), typeof(SoundManager));
            introSound.transform.SetParent(audio, false);
            Set(introSound.GetComponent<SoundManager>(), ("_soundChannel", channel));

            ArmWrestleHud hud = BuildHud();
            ArmWrestleEmotePanel emotes = BuildEmotes();
            HorseRaceIntro intro = BuildIntro(channel);
            var game = new GameObject("ArmWrestleGame", typeof(ArmWrestleGame)).GetComponent<ArmWrestleGame>();
            AudioClip victory = AssetDatabase.FindAssets("GANGNAM t:AudioClip", new[] { Race + "Audio" }).Select(id => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(id))).First();
            Set(game, ("view", camera), ("seats", seats), ("table", top), ("sparks", Sparks()), ("crown", crown), ("winnerSpot", winner), ("loserSpot", loser),
                ("intro", intro), ("hud", hud), ("emotes", emotes), ("music", music), ("crowd", crowd), ("effects", effects),
                ("pushSound", Clip("Push")), ("openSound", Clip("Open")), ("weakSound", Clip("Weak")), ("goodSound", Clip("Good")), ("perfectSound", Clip("Perfect")), ("slamSound", Clip("Slam")),
                ("countSound", Clip("Count")), ("goSound", Clip("Bell")), ("cheerSound", AssetDatabase.LoadAssetAtPath<AudioClip>(Race + "Audio/Children yay.ogg")), ("victoryMusic", victory));
        }

        private static ArmWrestler Seat(string name, Transform parent, Vector3 position, float yaw)
        {
            Transform seat = Point(name, parent, position);
            seat.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var avatar = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Avatar), seat);
            avatar.GetComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (SkinnedMeshRenderer skin in avatar.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.updateWhenOffscreen = true;
            var label = new GameObject("Name", typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            label.transform.SetParent(seat, false);
            label.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            label.rectTransform.sizeDelta = new Vector2(2f, 0.3f);
            label.font = font;
            label.fontSharedMaterial = OutlinedText();
            label.fontSize = 1.1f;
            label.alignment = TextAlignmentOptions.Center;
            label.text = "이름";
            var script = seat.gameObject.AddComponent<ArmWrestler>();
            Set(script, ("avatar", avatar.GetComponent<BoardPlayerMotion>()), ("nameLabel", label));
            return script;
        }

        private static void BuildLights()
        {
            Transform root = new GameObject("Lights").transform;
            Light key = Lamp(root, "Key", LightType.Directional, new Color(1f, 0.94f, 0.86f), 0.85f);
            key.transform.rotation = Quaternion.Euler(50f, 28f, 0f);
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.65f;
            RenderSettings.sun = key;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.42f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.40f, 0.32f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.2f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.12f, 0.05f, 0.24f);
            RenderSettings.fogStartDistance = 8f;
            RenderSettings.fogEndDistance = 26f;
            foreach ((string name, Vector3 from, Vector3 aim, Color color, float power) in new[]
            {
                ("Spot_Table", new Vector3(0f, 4f, -0.6f), new Vector3(0f, 0.5f, 0f), new Color(1f, 0.93f, 0.8f), 9f),
                ("Rim_Red", new Vector3(-3f, 2.6f, 2f), new Vector3(0f, 0.6f, 0f), new Color(1f, 0.3f, 0.25f), 16f),
                ("Rim_Blue", new Vector3(3f, 2.6f, 2f), new Vector3(0f, 0.6f, 0f), new Color(0.25f, 0.5f, 1f), 16f),
                ("Spot_Stand", new Vector3(0f, 4.2f, 1.2f), new Vector3(0f, 0.9f, 3.4f), new Color(1f, 0.93f, 0.85f), 14f)
            })
            {
                Light spot = Lamp(root, name, LightType.Spot, color, power);
                spot.transform.SetPositionAndRotation(from, Quaternion.LookRotation(aim - from));
                spot.range = 9f;
                spot.spotAngle = 58f;
                spot.innerSpotAngle = 30f;
            }
        }

        private static ParticleSystem Sparks()
        {
            var system = new GameObject("Sparks", typeof(ParticleSystem)).GetComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.05f);
            main.gravityModifier = 0.8f;
            main.maxParticles = 300;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.04f;
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Base + "Models/Sparks.mat");
            return system;
        }

        // ---------- 화면 ----------

        private static ArmWrestleHud BuildHud()
        {
            Transform root = Canvas("ArmWrestleCanvas", 10);
            Image danger = Picture("Danger", root, WalkIcon("Vignette"), Middle, Vector2.zero, Vector2.zero, new Color(0.95f, 0.05f, 0.08f, 0.6f));
            Stretch(danger.rectTransform);

            RectTransform top = Rect("Top", root, new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(1100f, 120f));
            Image bar = Pill("Bar", top, Vector2.zero, new Vector2(900f, 58f), Ink);
            Image track = Pill("Right", bar.transform, Vector2.zero, new Vector2(884f, 42f), Color.blue);
            track.gameObject.AddComponent<Mask>();
            Image fill = Rect("Left", track.transform, Vector2.zero, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(fill.rectTransform);
            fill.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            fill.raycastTarget = false;
            RectTransform ends = Rect("Ends", bar.transform, Middle, Vector2.zero, new Vector2(884f, 42f));
            Image marker = Picture("Marker", ends, Icon("Fist"), Middle, Vector2.zero, Vector2.one * 96f);
            TextMeshProUGUI leftName = Text("LeftName", top, new Vector2(-250f, -58f), 34f), rightName = Text("RightName", top, new Vector2(250f, -58f), 34f);
            Image[] Wins(float side) => Enumerable.Range(0, ArmWrestleMatch.WinsNeeded).Select(i => Picture("Win_" + (i + 1), top, WalkIcon("Runner"), Middle, new Vector2(side * (560f - i * 62f + 62f), 0f), Vector2.one * 62f)).ToArray();
            Image[] leftWins = Wins(-1f), rightWins = Wins(1f);

            // 아치형 타이밍 게이지. 원의 중심이 이 오브젝트의 위치다.
            RectTransform arc = Rect("Arc", root, new Vector2(0.5f, 0f), new Vector2(0f, 60f), Vector2.zero);
            Band("Outline", arc, -2.2f, 102.2f, 188f, 272f, Ink);
            Band("Weak", arc, 0f, 100f, 198f, 262f, new Color(0.91f, 0.27f, 0.24f));
            Band("Good", arc, ArmTiming.GoodFrom, ArmTiming.GoodTo, 198f, 262f, new Color(1f, 0.76f, 0.2f));
            Band("Perfect", arc, ArmTiming.PerfectFrom, ArmTiming.PerfectTo, 198f, 262f, new Color(0.3f, 0.9f, 0.42f));
            RectTransform needle = Rect("Needle", arc, Middle, Vector2.zero, Vector2.zero);
            Picture("Shape", needle, Icon("Needle"), Middle, new Vector2(0f, 214f), new Vector2(120f, 120f));
            Picture("RightClick", arc, Icon("MouseRight"), Middle, new Vector2(0f, 74f), Vector2.one * 128f);

            // 조작 안내: 좌클릭 연타 / Shift를 누른 채 우클릭
            RectTransform controls = Rect("Controls", root, Vector2.zero, new Vector2(250f, 110f), new Vector2(400f, 140f));
            Image click = Picture("LeftClick", controls, Icon("MouseLeft"), Middle, new Vector2(-150f, 0f), Vector2.one * 118f);
            Picture("Shift", controls, Icon("Shift"), Middle, new Vector2(20f, 0f), Vector2.one * 112f);
            Picture("RightClick", controls, Icon("MouseRight"), Middle, new Vector2(130f, 0f), Vector2.one * 118f);

            TextMeshProUGUI number = Text("Number", root, new Vector2(0f, 270f), 190f);
            number.color = Yellow;
            Image retry = Picture("Retry", root, WalkIcon("KeySpace"), new Vector2(0.5f, 0f), new Vector2(0f, 90f), Vector2.one * 210f);
            Picture("Icon", retry.transform, WalkIcon("Again"), Middle, Vector2.zero, Vector2.one * 60f);
            Image flash = Picture("Flash", root, null, Middle, Vector2.zero, Vector2.zero, new Color(1f, 0.98f, 0.92f));
            Stretch(flash.rectTransform);

            var hud = root.gameObject.AddComponent<ArmWrestleHud>();
            Set(hud, ("top", Group(top)), ("bar", bar.rectTransform), ("leftFill", fill.rectTransform), ("leftImage", fill), ("rightImage", track), ("marker", marker.rectTransform), ("leftName", leftName), ("rightName", rightName),
                ("leftWins", leftWins), ("rightWins", rightWins), ("arc", Group(arc)), ("needle", needle), ("controls", Group(controls)), ("clickIcon", click.rectTransform), ("retry", retry.gameObject),
                ("number", number), ("danger", Group(danger)), ("flash", Group(flash)));
            return hud;
        }

        private static ArmWrestleEmotePanel BuildEmotes()
        {
            Transform root = Canvas("EmoteCanvas", 15);
            root.gameObject.AddComponent<GraphicRaycaster>();
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Image panel = Pill("Panel", root, new Vector2(-280f, 0f), new Vector2(520f, 860f), new Color(Ink.r, Ink.g, Ink.b, 0.92f));
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            RectTransform grid = Rect("Grid", panel.transform, Middle, Vector2.zero, Vector2.zero);
            Stretch(grid);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.padding = new RectOffset(25, 25, 25, 25);
            layout.spacing = Vector2.one * 14f;
            layout.cellSize = Vector2.one * 147f;
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 3;
            EmoteChoice Choice(string name, Sprite icon)
            {
                Image back = Pill(name, grid, Vector2.zero, Vector2.one * 147f, new Color(0.96f, 0.93f, 0.87f));
                back.raycastTarget = true;
                Image picture = Picture("Icon", back.transform, icon, Middle, Vector2.zero, Vector2.one * 130f);
                picture.preserveAspect = true;
                var choice = back.gameObject.AddComponent<EmoteChoice>();
                choice.button = back.gameObject.AddComponent<Button>();
                choice.icon = picture;
                return choice;
            }
            EmoteChoice template = Choice("Template", null), stop = Choice("Stop", Icon("Stop"));
            template.gameObject.SetActive(false);
            var script = root.gameObject.AddComponent<ArmWrestleEmotePanel>();
            Set(script, ("catalog", AssetDatabase.LoadAssetAtPath<EmoteCatalog>("Assets/_Base/Emote/EmoteCatalog.asset")), ("panel", panel.rectTransform), ("template", template), ("stopChoice", stop));
            return script;
        }

        private static HorseRaceIntro BuildIntro(Object channel)
        {
            Transform canvas = Canvas("Intro", 20);
            RectTransform tiles = Rect("Tiles", canvas, Middle, Vector2.zero, Vector2.zero);
            Stretch(tiles);
            TextMeshProUGUI text = Text("Title", canvas, new Vector2(0f, 60f), 230f);
            text.text = "팔씨름!";
            text.color = Yellow;
            var intro = canvas.gameObject.AddComponent<HorseRaceIntro>();
            Set(intro, ("tileRoot", tiles), ("title", text.rectTransform), ("titleGroup", Group(text)), ("soundChannel", channel), ("hitSound", AssetDatabase.LoadAssetAtPath<Object>(Race + "Data/Intro_Hit.asset")),
                ("riseSound", AssetDatabase.LoadAssetAtPath<Object>(Race + "Data/Intro_Rise.asset")), ("titleSound", AssetDatabase.LoadAssetAtPath<Object>(Race + "Data/Intro_Title.asset")));
            var serialized = new SerializedObject(intro);
            serialized.FindProperty("returnPosition").vector3Value = new Vector3(2.1f, 2.4f, -2.2f);
            serialized.FindProperty("returnLookAt").vector3Value = new Vector3(0f, 0.6f, 0f);
            SerializedProperty shots = serialized.FindProperty("shots");
            // 관람석 기준은 원점(ArmWrestleGame), 첫 자리 기준은 왼쪽 선수다.
            Shot(shots, "왼쪽 선수", new Vector3(0.75f, 0.8f, -0.75f), new Vector3(-0.3f, 0.86f, 0.2f), new Vector3(-0.12f, 0f, 0f), -5f, 34f, 0.8f, new RectInt(0, 0, 7, 9));
            Shot(shots, "오른쪽 선수", new Vector3(-0.95f, 0.8f, -0.75f), new Vector3(0.3f, 0.86f, -0.2f), new Vector3(0.12f, 0f, 0f), 5f, 34f, 0.8f, new RectInt(9, 0, 7, 9));
            Shot(shots, "맞잡은 손", new Vector3(0.1f, 0.78f, -0.95f), new Vector3(0f, 0.64f, 0f), new Vector3(0f, 0f, 0.2f), 0f, 26f, 0.8f, new RectInt(0, 3, 16, 3), new RectInt(0, 1, 16, 7));
            Shot(shots, "링", new Vector3(-3.4f, 2.4f, -3.6f), new Vector3(0f, 0.4f, 0.8f), new Vector3(0.5f, 0f, 0f), 7f, 52f, 0.7f, new RectInt(0, 5, 9, 4), new RectInt(7, 0, 9, 5));
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return intro;
        }

        private static void Shot(SerializedProperty shots, string name, Vector3 position, Vector3 lookAt, Vector3 drift, float roll, float fov, float duration, params RectInt[] windows)
        {
            shots.arraySize++;
            SerializedProperty shot = shots.GetArrayElementAtIndex(shots.arraySize - 1);
            shot.FindPropertyRelative("name").stringValue = name;
            shot.FindPropertyRelative("fromFirstSeat").boolValue = false;
            shot.FindPropertyRelative("position").vector3Value = position;
            shot.FindPropertyRelative("lookAt").vector3Value = lookAt;
            shot.FindPropertyRelative("drift").vector3Value = drift;
            shot.FindPropertyRelative("roll").floatValue = roll;
            shot.FindPropertyRelative("fieldOfView").floatValue = fov;
            shot.FindPropertyRelative("duration").floatValue = duration;
            SerializedProperty list = shot.FindPropertyRelative("windows");
            list.arraySize = windows.Length;
            for (int i = 0; i < windows.Length; i++) list.GetArrayElementAtIndex(i).rectIntValue = windows[i];
        }

        // ---------- 아이콘 ----------
        // 거리 함수로 그려 가장자리가 매끄럽다. 좌표는 -1~1이고 값이 음수면 안쪽이다.

        private static void DrawIcons()
        {
            Directory.CreateDirectory(Base + "UI");
            Color paper = new(0.97f, 0.97f, 1f), skin = new(1f, 0.87f, 0.68f);
            (float, Color) Mouse(Vector2 p, int side)
            {
                float body = Box(p, new Vector2(0.12f, 0.34f)) - 0.42f;
                bool line = p.y > 0.12f && Mathf.Abs(p.x) < 0.045f || Mathf.Abs(p.y - 0.12f) < 0.045f;
                return (body, line ? Ink : p.y > 0.12f && p.x * side > 0f ? Yellow : paper);
            }
            Draw("MouseLeft", p => Mouse(p, -1));
            Draw("MouseRight", p => Mouse(p, 1));
            Draw("Shift", p =>
            {
                float arrow = Mathf.Min(Triangle(p, new Vector2(0f, 0.52f), new Vector2(-0.46f, 0.02f), new Vector2(0.46f, 0.02f)), Box(p - new Vector2(0f, -0.2f), new Vector2(0.17f, 0.24f)));
                return (Box(p, new Vector2(0.62f, 0.62f)) - 0.18f, arrow < -0.075f ? paper : arrow < 0.02f ? Ink : paper);
            });
            Draw("Needle", p => (Triangle(p, new Vector2(0f, -0.72f), new Vector2(-0.3f, 0.55f), new Vector2(0.3f, 0.55f)) - 0.06f, Color.white));
            Draw("Fist", p =>
            {
                float palm = Box(p - new Vector2(0f, -0.12f), new Vector2(0.34f, 0.3f)) - 0.22f, shape = palm;
                bool gap = false;
                for (int i = 0; i < 4; i++) shape = Mathf.Min(shape, (p - new Vector2(-0.42f + i * 0.28f, 0.34f)).magnitude - 0.19f);
                for (int i = 0; i < 3; i++) gap |= Mathf.Abs(p.x - (-0.28f + i * 0.28f)) < 0.032f && p.y > 0.06f;
                float thumb = Box(p - new Vector2(-0.08f, -0.14f), new Vector2(0.3f, 0.02f)) - 0.12f;
                return (shape, Mathf.Abs(thumb) < 0.03f || gap && thumb > 0f ? Ink : skin);
            });
            Draw("Stop", p => (Box(p, Vector2.one * 0.4f) - 0.1f, new Color(0.93f, 0.33f, 0.3f)));
        }

        private static float Box(Vector2 p, Vector2 half)
        {
            var d = new Vector2(Mathf.Abs(p.x) - half.x, Mathf.Abs(p.y) - half.y);
            return Vector2.Max(d, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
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

        private static void Draw(string name, Func<Vector2, (float distance, Color color)> shape)
        {
            const int Size = 256;
            const float Outline = 0.1f, Soft = 3f / Size;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    (float distance, Color color) = shape(new Vector2((x + 0.5f) / Size * 2f - 1f, (y + 0.5f) / Size * 2f - 1f));
                    Color pixel = Color.Lerp(Ink, color, Mathf.InverseLerp(Soft, -Soft, distance));
                    pixel.a = Mathf.InverseLerp(Outline + Soft, Outline - Soft, distance);
                    texture.SetPixel(x, y, pixel);
                }
            SaveSprite(name, texture);
        }

        private static void SaveSprite(string name, Texture2D texture)
        {
            string path = $"{Base}UI/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        // ---------- 보드 연결 ----------

        /// <summary>건강걷기의 입장 팝업을 본떠 팔씨름 것을 만든다. 그림은 미리 UI/Entry.png에 저장해 둔다.</summary>
        public static void BuildEntry()
        {
            CheckNotPlaying();
            string path = Base + "ArmWrestleEntry.prefab";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CopyAsset(Walk + "HealthWalkEntry.prefab", path);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            var panel = new SerializedObject(root.GetComponent<HealthWalkEntryPanel>());
            panel.FindProperty("waitingPrompt").stringValue = "팔씨름?";
            panel.ApplyModifiedPropertiesWithoutUndo();
            Transform paper = root.transform.Find("Popup/Card/Paper");
            paper.Find("Art").GetComponent<RawImage>().texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Base + "UI/Entry.png");
            paper.Find("Question").GetComponent<TextMeshProUGUI>().text = "팔씨름";
            root.name = "ArmWrestleEntry";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        /// <summary>열려 있는 보드 씬에 BoardArmWrestle을 더한다. 씬은 저장하지 않는다.</summary>
        public static void ConnectBoard()
        {
            CheckNotPlaying();
            var race = Object.FindAnyObjectByType<BoardHorseRace>(FindObjectsInactive.Include);
            if (race == null) throw new InvalidOperationException("Test_BoardMap을 연 뒤에 실행합니다.");
            if (Object.FindAnyObjectByType<BoardArmWrestle>(FindObjectsInactive.Include) != null) throw new InvalidOperationException("이미 연결되어 있습니다.");

            var bridge = new GameObject("BoardArmWrestle", typeof(Unity.Netcode.NetworkObject), typeof(BoardArmWrestle));
            SceneManager.MoveGameObjectToScene(bridge, race.gameObject.scene);
            var entry = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Base + "ArmWrestleEntry.prefab"), bridge.transform);
            var source = new SerializedObject(race);
            SerializedProperty paused = source.FindProperty("pausedOnBoard");
            Set(bridge.GetComponent<BoardArmWrestle>(), ("board", source.FindProperty("board").objectReferenceValue), ("status", source.FindProperty("status").objectReferenceValue), ("panel", entry.GetComponent<HealthWalkEntryPanel>()),
                ("pausedOnBoard", Enumerable.Range(0, paused.arraySize).Select(i => paused.GetArrayElementAtIndex(i).objectReferenceValue).ToArray()));
            EditorSceneManager.MarkSceneDirty(bridge.scene);

            if (EditorBuildSettings.scenes.All(scene => scene.path != ScenePath))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(ScenePath, true)).ToArray();
        }

        // ---------- 부품 ----------

        private static void LoadFont() =>
            font = AssetDatabase.FindAssets("Recipekorea t:TMP_FontAsset", new[] { Race + "Fonts" }).Select(id => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(id))).First();

        private static Material OutlinedText() => AssetDatabase.LoadAssetAtPath<Material>(Walk + "UI/Text_Outline.mat");
        private static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Base}Audio/{name}.wav");
        private static Sprite Icon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Base}UI/{name}.png");
        private static Sprite WalkIcon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Walk}UI/{name}.png");

        // 가져온 모델은 회전값을 갖고 있어 빈 부모로 감싼다.
        private static Transform Prop(string path, Transform parent, Vector3 position)
        {
            Transform root = Point(Path.GetFileNameWithoutExtension(path), parent, position);
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), root);
            return root;
        }

        private static Transform Point(string name, Transform parent, Vector3 position)
        {
            Transform point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.localPosition = position;
            return point;
        }

        private static Light Lamp(Transform parent, string name, LightType type, Color color, float intensity)
        {
            var light = new GameObject(name, typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(parent, false);
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            return light;
        }

        private static AudioSource Source(Transform parent, string name, AudioClip clip, float volume)
        {
            var source = new GameObject(name, typeof(AudioSource)).GetComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            source.clip = clip;
            source.loop = clip != null;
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

        private static Image Picture(string name, Transform parent, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size, Color? color = null)
        {
            var image = Rect(name, parent, anchor, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color ?? Color.white;
            image.raycastTarget = false;
            return image;
        }

        private static Image Pill(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            Image image = Picture(name, parent, WalkIcon("Bar"), Middle, position, size, color);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 6f;
            return image;
        }

        private static void Band(string name, Transform parent, float from, float to, float inner, float outer, Color color)
        {
            var band = Rect(name, parent, Middle, Vector2.zero, Vector2.one * 600f).gameObject.AddComponent<ArcBand>();
            band.color = color;
            band.raycastTarget = false;
            var serialized = new SerializedObject(band);
            serialized.FindProperty("from").floatValue = from;
            serialized.FindProperty("to").floatValue = to;
            serialized.FindProperty("inner").floatValue = inner;
            serialized.FindProperty("outer").floatValue = outer;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static TextMeshProUGUI Text(string name, Transform parent, Vector2 position, float size)
        {
            var label = Rect(name, parent, Middle, position, new Vector2(1000f, size * 1.4f)).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSharedMaterial = OutlinedText();
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private static Material Mat(string name, Func<Material> create)
        {
            string path = $"{Base}Models/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) AssetDatabase.CreateAsset(material = create(), path);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void CheckNotPlaying()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Play 중에는 만들 수 없습니다.");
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
