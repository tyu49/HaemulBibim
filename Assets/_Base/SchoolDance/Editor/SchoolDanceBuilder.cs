using System.Collections.Generic;
using System.IO;
using System.Linq;
using HaemulBibim.Board;
using HorseRace;
using HorseRace.Racing.CoreSystem;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HaemulBibim.SchoolDance.EditorTools
{
    /// <summary>
    /// Source~에서 내보낸 모델과 소리로 SchoolDance.unity를 통째로 만든다.
    /// 다시 만들면 손으로 고친 내용이 사라지므로 메뉴에 두지 않았다.
    /// </summary>
    public static class SchoolDanceBuilder
    {
        private const string Base = "Assets/_Base/SchoolDance/";
        private const string ScenePath = Base + "SchoolDance.unity";
        private const string Avatar = "Assets/_Base/BoardPlayer/BoardPlayer.prefab";
        private const string AvatarController = "Assets/_Base/BoardPlayer/BoardPlayer.controller";
        private const string SurfaceSource = "Assets/_Member/Latte_Lover/BoardIsland/BoardTownKit/BoardTown_Surface.mat";
        private const string Race = "Assets/_Base/HorseRace/";
        private const float TeacherScale = 1.25f;
        private static readonly Color Ink = new(0.13f, 0.12f, 0.2f);

        private static TMP_FontAsset font;

        public static void ImportAssets()
        {
            CheckNotPlaying();
            Texture(Base + "Teacher/Teacher_Palette.png");
            Texture(Base + "Classroom/Classroom_Palette.png");
            Material skin = Lit("Teacher/Teacher_Palette");
            Material room = Lit("Classroom/Classroom_Palette");
            Material glow = LoadOrCreate(Base + "Classroom/Classroom_Glow.mat", () => new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            glow.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Base + "Classroom/Classroom_Palette.png"));

            foreach (string name in new[] { "Room", "Outside", "Ceiling", "Desk", "Desk_Empty", "Chair" })
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath($"{Base}Classroom/{name}.fbx");
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = importer.importCameras = importer.importLights = false;
                Remap(importer, "Classroom_Palette", room);
                Remap(importer, "Classroom_Glow", glow);
                importer.SaveAndReimport();
            }

            string model = Base + "Teacher/Teacher.fbx";
            var teacher = (ModelImporter)AssetImporter.GetAtPath(model);
            teacher.animationType = ModelImporterAnimationType.Generic;
            teacher.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            teacher.importAnimation = true;
            teacher.animationCompression = ModelImporterAnimationCompression.Off;
            Remap(teacher, "Teacher_Palette", skin);
            ModelImporterClipAnimation[] clips = teacher.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = clip.takeName.Substring(clip.takeName.LastIndexOf('|') + 1);
                clip.loopTime = clip.name is "TeacherWrite" or "TeacherWatch";
            }
            teacher.clipAnimations = clips;
            teacher.SaveAndReimport();

            AnimationClip[] all = AssetDatabase.LoadAllAssetsAtPath(model).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToArray();
            string path = Base + "Teacher/Teacher.controller";
            AssetDatabase.DeleteAsset(path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            foreach (string name in new[] { "TeacherWrite", "TeacherHalt", "TeacherWatch", "TeacherDraw", "TeacherFire", "TeacherBlow" })
                controller.layers[0].stateMachine.AddState(name).motion = all.First(c => c.name == name);

            // 플레이어는 원래 컨트롤러를 그대로 쓰고 쓰러지는 동작만 총에 맞는 동작으로 바꾼다.
            string overridePath = Base + "Teacher/SchoolPlayer.overrideController";
            AnimatorOverrideController player = LoadOrCreate(overridePath, () => new AnimatorOverrideController());
            player.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AvatarController);
            player["Collapse"] = all.First(c => c.name == "PlayerShot");
            EditorUtility.SetDirty(player);
            Vignette();
            Icons();
            AssetDatabase.SaveAssets();
        }

        public static void BuildScene()
        {
            CheckNotPlaying();
            Scene previous = SceneManager.GetActiveScene();
            if (previous.path == ScenePath) throw new System.InvalidOperationException("다른 씬을 연 뒤에 실행합니다.");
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

        private static void LoadFont() =>
            font = AssetDatabase.FindAssets("Recipekorea t:TMP_FontAsset", new[] { Race + "Fonts" }).Select(id => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(id))).First();

        private static void Build()
        {
            Transform room = new GameObject("Classroom").transform;
            Place("Room", room, Vector3.zero);
            Place("Outside", room, Vector3.zero).GetComponentInChildren<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Place("Ceiling", room, Vector3.zero);
            foreach (float x in new[] { -4.1f, 4.1f })
                foreach (float z in new[] { 0.5f, -1.5f, -3.5f }) Place("Desk_Empty", room, new Vector3(x, 0f, z));
            TextMeshPro motto = WorldText("Motto", room, new Vector3(0f, 2.66f, 4.08f), new Vector2(1.5f, 0.4f), "급훈: 몰래라도 춤추지 말자", 1.15f, Ink);
            motto.fontStyle = FontStyles.Bold;
            TextMeshPro writing = WorldText("Writing", room, new Vector3(0f, 1.60f, 4.095f), new Vector2(4.4f, 1.1f), string.Empty, 2.7f, new Color(0.96f, 0.97f, 0.92f));
            writing.alignment = TextAlignmentOptions.TopLeft;
            writing.textWrappingMode = TextWrappingModes.NoWrap;
            writing.lineSpacing = -8f;

            SchoolDanceTeacher teacher = BuildTeacher(writing);
            Transform seatRoot = new GameObject("Seats").transform;
            var seats = Enumerable.Range(0, 4).Select(i => BuildSeat(seatRoot, i)).ToArray();

            var camera = new GameObject("Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            camera.transform.position = new Vector3(0f, 2.75f, -4.5f);
            camera.transform.LookAt(new Vector3(0f, 1.08f, 2.2f));
            camera.fieldOfView = 40f;
            camera.nearClipPlane = 0.05f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.66f, 0.87f, 0.96f);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            Sun("Sun", new Vector3(0.8f, -0.62f, -0.12f), new Color(1f, 0.86f, 0.62f), 2.1f, LightShadows.Soft);
            Sun("Fill", new Vector3(-0.25f, -0.7f, 0.65f), new Color(0.86f, 0.92f, 1f), 0.75f, LightShadows.None);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.78f, 0.75f, 0.78f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            var volume = new GameObject("Volume", typeof(Volume)).GetComponent<Volume>();
            volume.sharedProfile = Profile();

            Transform audio = new GameObject("Audio").transform;
            AudioSource music = Source(audio, "Music", "Dance", 0.42f), chalk = Source(audio, "Chalk", "Chalk", 0.35f), effects = Source(audio, "Effects", null, 1f);
            chalk.playOnAwake = true;
            var channel = AssetDatabase.LoadAssetAtPath<Object>(Race + "Data/SoundEventChannel.asset");
            var introSound = new GameObject("IntroSound", typeof(AudioSource), typeof(SoundManager));
            introSound.transform.SetParent(audio, false);
            Set(introSound.GetComponent<SoundManager>(), ("_soundChannel", channel));

            Transform canvas = Canvas("SchoolDanceCanvas", 10);
            SchoolDanceHud hud = BuildHud(canvas);
            HorseRaceIntro intro = BuildIntro(channel);

            var game = new GameObject("SchoolDanceGame", typeof(SchoolDanceGame)).GetComponent<SchoolDanceGame>();
            AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Base}Audio/{name}.wav");
            Set(game, ("view", camera), ("teacher", teacher), ("intro", intro), ("hud", hud), ("music", music), ("chalkLoop", chalk), ("effects", effects),
                ("haltSound", Clip("Halt")), ("turnSound", Clip("Turn")), ("cockSound", Clip("Cock")), ("gunSound", Clip("Gunshot")), ("inflateSound", Clip("Inflate")), ("popSound", Clip("Pop")),
                ("bannerSound", AssetDatabase.LoadAssetAtPath<AudioClip>(Race + "Audio/Intro_Title.wav")), ("resultSound", AssetDatabase.LoadAssetAtPath<AudioClip>(Race + "Audio/Children yay.ogg")),
                ("seats", seats), ("dances", new[] { "VictoryRide", "TakeTheL", "SixSeven", "Breakdance", "Twerk", "BadChallenge", "HipThrust", "Headspin", "Dolphin", "KungFuCat", "PlankGroove" }));
        }

        private static SchoolDanceTeacher BuildTeacher(TextMeshPro writing)
        {
            var teacher = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Base + "Teacher/Teacher.fbx"));
            teacher.name = "Teacher";
            teacher.transform.position = new Vector3(0f, 0.175f, 3.60f);
            teacher.transform.localScale = Vector3.one * TeacherScale;
            Animator animator = teacher.GetComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Base + "Teacher/Teacher.controller");
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (SkinnedMeshRenderer skin in teacher.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.updateWhenOffscreen = true;

            var fire = new GameObject("Muzzle");
            Light flash = PointLight("MuzzleLight", fire.transform, Vector3.zero, 6f, 14f, new Color(1f, 0.78f, 0.35f));
            ParticleSystem smoke = Particles("MuzzleSmoke", fire.transform, new Vector2(0.35f, 0.9f), new Vector2(0.4f, 2.6f), new Vector2(0.06f, 0.2f), -0.08f, 14f, 60);
            ParticleSystem.MainModule main = smoke.main;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.7f), new Color(0.8f, 0.8f, 0.82f));
            var tracer = new GameObject("Tracer", typeof(LineRenderer)).GetComponent<LineRenderer>();
            tracer.transform.SetParent(fire.transform, false);
            tracer.positionCount = 2;
            tracer.startWidth = 0.02f;
            tracer.endWidth = 0.05f;
            tracer.shadowCastingMode = ShadowCastingMode.Off;
            Material line = LoadOrCreate(Base + "Teacher/Tracer.mat", () => new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            line.SetColor("_BaseColor", new Color(3f, 2.4f, 1.2f));
            tracer.sharedMaterial = line;

            var script = teacher.AddComponent<SchoolDanceTeacher>();
            Transform[] parts = teacher.GetComponentsInChildren<Transform>();
            Set(script, ("revolver", parts.First(t => t.name == "Revolver").GetComponent<Renderer>()), ("chalk", parts.First(t => t.name == "Chalk").GetComponent<Renderer>()),
                ("hand", parts.First(t => t.name == "Hand.R")), ("muzzleLight", flash), ("muzzleSmoke", smoke), ("tracer", tracer), ("writing", writing),
                ("pages", new[]
                {
                    "1교시: 바른 자세\n수업 중에 춤추지 말 것.\n선생님은 다 알고 있다.",
                    "2교시: 확률과 통계\n춤추다 걸릴 확률 = 100%\n살아남을 확률 = 0%",
                    "3교시: 물리\n총알의 속력 > 춤의 속력\n따라서 피할 수 없다.",
                    "4교시: 국어\n다음을 소리 내어 읽자.\n저는 춤추지 않았습니다."
                }));
            return script;
        }

        private static SchoolDanceSeat BuildSeat(Transform parent, int index)
        {
            Transform seat = Child(parent, "Seat_" + (index + 1));
            seat.localPosition = new Vector3((index - 1.5f) * 1.5f, 0f, 0f);
            Place("Desk", seat, new Vector3(0f, 0f, 0.62f));
            Place("Chair", seat, new Vector3(0f, 0f, -0.08f));
            var avatar = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Avatar), seat);
            avatar.transform.localPosition = new Vector3(0f, 0.355f, 0f);      // 의자 위
            Animator animator = avatar.GetComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Base + "Teacher/SchoolPlayer.overrideController");
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            TextMeshPro label = WorldText("Name", seat, new Vector3(0f, 1.42f, 0f), new Vector2(2.4f, 0.5f), "이름", 1.9f, Color.white);
            label.fontSharedMaterial = OutlinedText();
            label.alignment = TextAlignmentOptions.Bottom;
            Transform top = Child(seat, "DeskTop");
            top.localPosition = new Vector3(0f, 0.583f, 0.62f);
            Light disco = PointLight("DiscoLight", seat, new Vector3(0f, 1.7f, -0.35f), 1.7f, 3.2f, Color.white);
            ParticleSystem splash = Particles("Splash", seat, new Vector2(0.8f, 1.7f), new Vector2(2f, 6.5f), new Vector2(0.03f, 0.13f), 1.5f, 75f, 320);
            splash.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystem.CollisionModule collision = splash.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.Planes;
            Transform floor = Child(seat, "Floor");
            collision.AddPlane(floor);
            collision.dampen = 0.6f;
            collision.bounce = 0.25f;
            collision.radiusScale = 0.5f;

            var script = seat.gameObject.AddComponent<SchoolDanceSeat>();
            Set(script, ("avatar", avatar.GetComponent<BoardPlayerMotion>()), ("nameLabel", label), ("discoLight", disco), ("splash", splash), ("deskTop", top));
            return script;
        }

        // ---------- 보드 연결 ----------
        /// <summary>경마장의 입장 팝업을 본떠 학교 것을 만들고, 열려 있는 보드 씬에 BoardSchoolDance를 더한다. 씬은 저장하지 않는다.</summary>
        public static void ConnectBoard()
        {
            CheckNotPlaying();
            var race = Object.FindAnyObjectByType<BoardHorseRace>(FindObjectsInactive.Include);
            if (race == null) throw new System.InvalidOperationException("Test_BoardMap을 연 뒤에 실행합니다.");
            if (Object.FindAnyObjectByType<BoardSchoolDance>(FindObjectsInactive.Include) != null) throw new System.InvalidOperationException("이미 연결되어 있습니다.");

            string path = Base + "SchoolDanceEntry.prefab";
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(path))
            {
                Texture2D art = AssetDatabase.LoadAssetAtPath<Texture2D>(Base + "Classroom/Entry.png");
                AssetDatabase.CopyAsset(Race + "Prefabs/HorseRaceEntry.prefab", path);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                var old = new SerializedObject(root.GetComponent<HorseRaceEntryPanel>());
                var panel = root.AddComponent<SchoolDanceEntryPanel>();
                Set(panel, new[] { "dim", "card", "cardTimer", "enterButton", "passButton", "waiting", "waitingLabel", "cover" }.Select(name => (name, (object)old.FindProperty(name).objectReferenceValue)).ToArray());
                Object.DestroyImmediate(root.GetComponent<HorseRaceEntryPanel>());
                Transform paper = root.transform.Find("Popup/Card/Paper");
                paper.Find("Art").GetComponent<RawImage>().texture = art;
                paper.Find("Question").GetComponent<TextMeshProUGUI>().text = "학교에 들어갈까요?";
                paper.Find("Stakes").GetComponent<TextMeshProUGUI>().text = "모두 함께 선생님 몰래 춤추기!";
                root.name = "SchoolDanceEntry";
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }

            var bridge = new GameObject("BoardSchoolDance", typeof(Unity.Netcode.NetworkObject), typeof(BoardSchoolDance));
            SceneManager.MoveGameObjectToScene(bridge, race.gameObject.scene);
            var entry = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), bridge.transform);
            var source = new SerializedObject(race);
            SerializedProperty paused = source.FindProperty("pausedOnBoard");
            Set(bridge.GetComponent<BoardSchoolDance>(), ("board", source.FindProperty("board").objectReferenceValue), ("status", source.FindProperty("status").objectReferenceValue), ("panel", entry.GetComponent<SchoolDanceEntryPanel>()),
                ("pausedOnBoard", Enumerable.Range(0, paused.arraySize).Select(i => paused.GetArrayElementAtIndex(i).objectReferenceValue).ToArray()));
            EditorSceneManager.MarkSceneDirty(bridge.scene);

            if (EditorBuildSettings.scenes.All(scene => scene.path != ScenePath))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(ScenePath, true)).ToArray();
        }

        // ---------- 화면 ----------
        private static SchoolDanceHud BuildHud(Transform canvas)
        {
            Image danger = Panel("Danger", canvas, new Color(0.95f, 0.05f, 0.08f, 0.55f), Vector2.zero, Vector2.one);
            danger.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Base + "Classroom/Vignette.png");
            CanvasGroup dangerGroup = danger.gameObject.AddComponent<CanvasGroup>();
            Image top = Panel("LetterboxTop", canvas, Color.black, new Vector2(0f, 0.88f), Vector2.one), bottom = Panel("LetterboxBottom", canvas, Color.black, Vector2.zero, new Vector2(1f, 0.12f));
            top.rectTransform.pivot = new Vector2(0.5f, 1f);
            bottom.rectTransform.pivot = new Vector2(0.5f, 0f);
            foreach (Image bar in new[] { top, bottom }) bar.rectTransform.offsetMin = bar.rectTransform.offsetMax = Vector2.zero;

            RectTransform gauge = Rect("Gauge", canvas, new Vector2(0.5f, 0f), new Vector2(0f, 118f), new Vector2(860f, 64f));
            CanvasGroup gaugeGroup = gauge.gameObject.AddComponent<CanvasGroup>();
            RectTransform frame = Rect("Frame", gauge, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 64f));
            Rounded(frame, Ink);
            RectTransform track = Rect("Track", frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(844f, 48f));
            Rounded(track, new Color(0.32f, 0.31f, 0.42f));
            RectTransform fill = Rect("Fill", track, Vector2.zero, Vector2.zero, Vector2.zero);
            fill.anchorMax = new Vector2(0.6f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            Image fillImage = Rounded(fill, Color.green);
            Image gaugeIcon = Picture("Icon", frame, new Vector2(0f, 0.5f), new Vector2(6f, 4f), 104f, IconSprite("Note"), Color.white);
            GameObject[] hints = BuildHints(canvas);

            RectTransform clock = Rect("Clock", canvas, Vector2.one, new Vector2(-120f, -84f), new Vector2(150f, 104f));
            Rounded(clock, Ink);
            CanvasGroup clockGroup = clock.gameObject.AddComponent<CanvasGroup>();
            TextMeshProUGUI clockLabel = Text("Label", clock, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 100f), "30", 76f, Color.white);

            RectTransform banner = Rect("Banner", canvas, new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), new Vector2(1800f, 260f));
            CanvasGroup bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            TextMeshProUGUI title = Text("Title", banner, new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(1800f, 170f), string.Empty, 130f, new Color(1f, 0.86f, 0.25f));
            TextMeshProUGUI detail = Text("Detail", banner, new Vector2(0.5f, 0.5f), new Vector2(0f, -80f), new Vector2(1800f, 60f), string.Empty, 42f, Color.white);
            Image flash = Panel("Flash", canvas, new Color(1f, 0.97f, 0.85f), Vector2.zero, Vector2.one);
            CanvasGroup flashGroup = flash.gameObject.AddComponent<CanvasGroup>();

            var hud = canvas.gameObject.AddComponent<SchoolDanceHud>();
            Set(hud, ("gauge", gaugeGroup), ("gaugeFrame", frame), ("gaugeFill", fill), ("gaugeFillImage", fillImage), ("gaugeIcon", gaugeIcon), ("noteIcon", IconSprite("Note")), ("bombIcon", IconSprite("Bomb")), ("hints", hints), ("clock", clockGroup), ("clockLabel", clockLabel),
                ("banner", banner), ("bannerGroup", bannerGroup), ("bannerTitle", title), ("bannerDetail", detail), ("danger", dangerGroup), ("flash", flashGroup), ("letterbox", new[] { top.rectTransform, bottom.rectTransform }));
            var serialized = new SerializedObject(hud);
            serialized.FindProperty("gaugeColor").gradientValue = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(0.93f, 0.22f, 0.2f), 0.12f), new GradientColorKey(new Color(1f, 0.76f, 0.2f), 0.45f), new GradientColorKey(new Color(0.32f, 0.83f, 0.4f), 0.8f) },
                alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
            };
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return hud;
        }

        // ---------- 아이콘 ----------
        // 흰 그림에 남색 테두리. 거리 함수로 그려서 크기를 바꿔도 깨끗하다. 좌표는 세로 -1~1.
        public static void Icons()
        {
            Icon("Note", 1f, p => Min(Circle(p, -0.38f, -0.48f, 0.25f), Circle(p, 0.42f, -0.34f, 0.25f), Line(p, -0.2f, -0.48f, -0.2f, 0.5f, 0.07f), Line(p, 0.6f, -0.34f, 0.6f, 0.64f, 0.07f), Line(p, -0.2f, 0.46f, 0.6f, 0.6f, 0.13f)));
            Icon("Bomb", 1f, p => 0.86f * BombShape((p + new Vector2(0.02f, 0.06f)) / 0.86f));
            static float BombShape(Vector2 p) => Min(Circle(p, -0.12f, -0.2f, 0.52f), Line(p, 0.2f, 0.2f, 0.32f, 0.35f, 0.16f), Line(p, 0.32f, 0.35f, 0.5f, 0.56f, 0.05f),
                Line(p, 0.62f, 0.68f, 0.8f, 0.8f, 0.05f), Line(p, 0.44f, 0.72f, 0.4f, 0.84f, 0.05f), Line(p, 0.7f, 0.46f, 0.84f, 0.42f, 0.05f));
            Icon("SpaceKey", 2f, p => Mathf.Max(Box(p, 0f, 0f, 1.7f, 0.66f, 0.25f), -Min(Line(p, -0.8f, 0.1f, -0.8f, -0.25f, 0.09f), Line(p, -0.8f, -0.25f, 0.8f, -0.25f, 0.09f), Line(p, 0.8f, -0.25f, 0.8f, 0.1f, 0.09f))));
            Icon("Down", 1f, p => Min(Line(p, 0f, 0.6f, 0f, -0.5f, 0.13f), Line(p, -0.42f, -0.12f, 0f, -0.55f, 0.13f), Line(p, 0.42f, -0.12f, 0f, -0.55f, 0.13f)));
            Icon("Sunglasses", 2f, p => Min(Mathf.Max(Box(p, -0.72f, -0.1f, 0.55f, 0.42f, 0.22f), -Line(p, -0.95f, -0.2f, -0.7f, 0.1f, 0.05f)), Mathf.Max(Box(p, 0.72f, -0.1f, 0.55f, 0.42f, 0.22f), -Line(p, 0.49f, -0.2f, 0.74f, 0.1f, 0.05f)), Line(p, -1.5f, 0.24f, 1.5f, 0.24f, 0.09f)));
            Icon("Retry", 1f, p =>
            {
                float ring = Mathf.Max(Mathf.Abs(p.magnitude - 0.55f) - 0.12f, Mathf.Min(p.x, p.y));
                return Min(ring, Line(p, 0.3f, 0.55f, 0.04f, 0.8f, 0.09f), Line(p, 0.3f, 0.55f, 0.04f, 0.3f, 0.09f));
            });
        }

        private static Sprite IconSprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Base}Icons/{name}.png");

        private static float Min(params float[] values) => Mathf.Min(values);
        private static float Circle(Vector2 p, float x, float y, float radius) => (p - new Vector2(x, y)).magnitude - radius;

        private static float Line(Vector2 p, float x0, float y0, float x1, float y1, float radius)
        {
            Vector2 a = new(x0, y0), b = new Vector2(x1, y1) - a;
            return (p - a - b * Mathf.Clamp01(Vector2.Dot(p - a, b) / b.sqrMagnitude)).magnitude - radius;
        }

        private static float Box(Vector2 p, float x, float y, float halfWidth, float halfHeight, float corner)
        {
            var q = new Vector2(Mathf.Abs(p.x - x) - halfWidth + corner, Mathf.Abs(p.y - y) - halfHeight + corner);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - corner;
        }

        private static void Icon(string name, float aspect, System.Func<Vector2, float> distance)
        {
            const int Height = 128;
            const float Outline = 0.13f, Pixel = 2f / Height;
            int width = Mathf.RoundToInt(Height * aspect);
            var texture = new Texture2D(width, Height, TextureFormat.RGBA32, false);
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < width; x++)
                {
                    float d = distance(new Vector2((x + 0.5f - width / 2f) * Pixel, (y + 0.5f - Height / 2f) * Pixel));
                    Color color = Color.Lerp(Ink, Color.white, Mathf.Clamp01(0.5f - d / Pixel));
                    color.a = Mathf.Clamp01(0.5f - (d - Outline) / Pixel);
                    texture.SetPixel(x, y, color);
                }
            Directory.CreateDirectory(Base + "Icons");
            string path = $"{Base}Icons/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private static Image Picture(string name, Transform parent, Vector2 anchor, Vector2 position, float height, Sprite sprite, Color color)
        {
            RectTransform rect = Rect(name, parent, anchor, position, new Vector2(height * sprite.rect.width / sprite.rect.height, height));
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // 조작 안내: 누르기 = 춤, 선생님(선글라스)이 보면 = 떼기 / 구경 = 눈 / 다시 하기
        private static GameObject[] BuildHints(Transform canvas)
        {
            var center = new Vector2(0.5f, 0.5f);
            var yellow = new Color(1f, 0.86f, 0.25f);
            RectTransform Group(string name) => Rect(name, canvas, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(700f, 64f));

            RectTransform play = Group("HintPlay");
            Picture("Key", play, center, new Vector2(-250f, 0f), 58f, IconSprite("SpaceKey"), yellow);
            Picture("Press", play, center, new Vector2(-166f, 0f), 50f, IconSprite("Down"), yellow);
            Picture("Note", play, center, new Vector2(-104f, 0f), 58f, IconSprite("Note"), yellow);
            Picture("Teacher", play, center, new Vector2(80f, 0f), 58f, IconSprite("Sunglasses"), Color.white);
            Picture("Key", play, center, new Vector2(204f, 0f), 58f, IconSprite("SpaceKey"), new Color(0.72f, 0.72f, 0.8f));
            Picture("Release", play, center, new Vector2(288f, 0f), 50f, IconSprite("Down"), Color.white).transform.localRotation = Quaternion.Euler(0f, 0f, 180f);

            RectTransform watch = Group("HintWatch");
            Picture("Eye", watch, center, Vector2.zero, 58f, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Base/PlayerCorner/Art/FreeCamEye.png"), Color.white);

            RectTransform retry = Group("HintRetry");
            Picture("Key", retry, center, new Vector2(-42f, 0f), 58f, IconSprite("SpaceKey"), yellow);
            Picture("Retry", retry, center, new Vector2(54f, 0f), 58f, IconSprite("Retry"), Color.white);
            return new[] { play.gameObject, watch.gameObject, retry.gameObject };
        }

        private static HorseRaceIntro BuildIntro(Object channel)
        {
            Transform canvas = Canvas("Intro", 20);
            RectTransform tiles = Rect("Tiles", canvas, Vector2.zero, Vector2.zero, Vector2.zero);
            tiles.anchorMax = Vector2.one;
            tiles.offsetMin = tiles.offsetMax = Vector2.zero;
            RectTransform title = Rect("Title", canvas, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1800f, 300f));
            CanvasGroup group = title.gameObject.AddComponent<CanvasGroup>();
            Text("Text", title, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1800f, 300f), "몰래 춤을 춰라!", 200f, new Color(1f, 0.86f, 0.25f)).transform.localRotation = Quaternion.Euler(0f, 0f, 4f);

            var intro = canvas.gameObject.AddComponent<HorseRaceIntro>();
            Set(intro, ("tileRoot", tiles), ("title", title), ("titleGroup", group), ("soundChannel", channel), ("hitSound", AssetDatabase.LoadAssetAtPath<Object>(Race + "Data/Intro_Hit.asset")),
                ("riseSound", AssetDatabase.LoadAssetAtPath<Object>(Race + "Data/Intro_Rise.asset")), ("titleSound", AssetDatabase.LoadAssetAtPath<Object>(Race + "Data/Intro_Title.asset")));
            var serialized = new SerializedObject(intro);
            serialized.FindProperty("returnPosition").vector3Value = new Vector3(3.4f, 2.7f, -1.2f);
            serialized.FindProperty("returnLookAt").vector3Value = new Vector3(0f, 1f, 2.4f);
            SerializedProperty shots = serialized.FindProperty("shots");
            Shot(shots, "분필", false, new Vector3(-0.35f, 1.85f, 2.9f), new Vector3(-1.35f, 1.45f, 4f), new Vector3(0.2f, 0f, 0.1f), 0f, 36f, 0.85f, new RectInt(0, 6, 16, 2), new RectInt(0, 3, 16, 2), new RectInt(0, 0, 16, 2));
            Shot(shots, "학생", true, new Vector3(-1.5f, 1.05f, -1.5f), new Vector3(0.5f, 0.85f, 0.1f), new Vector3(0.5f, 0f, 0f), 0f, 44f, 0.75f, new RectInt(1, 0, 3, 9), new RectInt(6, 0, 4, 9), new RectInt(12, 0, 3, 9));
            Shot(shots, "선글라스", false, new Vector3(0.75f, 1.30f, 3.75f), new Vector3(-1.2f, 1.30f, 3.72f), new Vector3(-0.3f, 0f, 0f), 0f, 24f, 0.75f, new RectInt(0, 3, 16, 3));
            Shot(shots, "급훈", false, new Vector3(1.5f, 1.0f, 1.4f), new Vector3(0f, 2.55f, 4.1f), new Vector3(-0.4f, 0.1f, 0f), -8f, 40f, 0.65f, new RectInt(0, 4, 9, 5), new RectInt(8, 0, 8, 5));
            Shot(shots, "위", false, new Vector3(0f, 3.0f, -1.6f), new Vector3(0f, 0f, 0.9f), new Vector3(0f, -0.2f, 0.4f), 14f, 74f, 0.5f, new RectInt(1, 5, 6, 4), new RectInt(9, 0, 6, 4));
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return intro;
        }

        private static void Shot(SerializedProperty shots, string name, bool fromSeat, Vector3 position, Vector3 lookAt, Vector3 drift, float roll, float fov, float duration, params RectInt[] windows)
        {
            shots.arraySize++;
            SerializedProperty shot = shots.GetArrayElementAtIndex(shots.arraySize - 1);
            shot.FindPropertyRelative("name").stringValue = name;
            shot.FindPropertyRelative("fromFirstSeat").boolValue = fromSeat;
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

        // ---------- 부품 ----------
        private static GameObject Place(string model, Transform parent, Vector3 position)
        {
            var item = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Base}Classroom/{model}.fbx"), parent);
            item.transform.localPosition = position;
            return item;
        }

        private static Light PointLight(string name, Transform parent, Vector3 position, float range, float intensity, Color color)
        {
            var light = new GameObject(name, typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = color;
            light.shadows = LightShadows.None;
            light.enabled = false;
            return light;
        }

        private static void Sun(string name, Vector3 direction, Color color, float intensity, LightShadows shadows)
        {
            var light = new GameObject(name, typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.LookRotation(direction);
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows;
        }

        private static ParticleSystem Particles(string name, Transform parent, Vector2 life, Vector2 speed, Vector2 size, float gravity, float angle, int max)
        {
            var system = new GameObject(name, typeof(ParticleSystem)).GetComponent<ParticleSystem>();
            system.transform.SetParent(parent, false);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.gravityModifier = gravity;
            main.maxParticles = max;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = 0.06f;
            ParticleSystem.SizeOverLifetimeModule over = system.sizeOverLifetime;
            over.enabled = true;
            over.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 0.85f), new Keyframe(1f, 0f)));
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            renderer.sharedMaterial = LoadOrCreate(Base + "Teacher/Splash.mat", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Simple Lit")));
            return system;
        }

        private static AudioSource Source(Transform parent, string name, string clip, float volume)
        {
            var source = new GameObject(name, typeof(AudioSource)).GetComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            source.loop = clip != null;
            if (clip != null) source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Base}Audio/{clip}.wav");
            return source;
        }

        private static TextMeshPro WorldText(string name, Transform parent, Vector3 position, Vector2 size, string text, float fontSize, Color color)
        {
            var label = new GameObject(name, typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            label.transform.SetParent(parent, false);
            label.transform.localPosition = position;
            label.rectTransform.sizeDelta = size;
            label.font = font;
            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            return label;
        }

        private static Material OutlinedText() => LoadOrCreate(Base + "Classroom/Text_Outline.mat", () =>
        {
            var material = new Material(font.material);
            material.EnableKeyword("OUTLINE_ON");
            material.SetColor(ShaderUtilities.ID_OutlineColor, Ink);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.28f);
            material.SetFloat(ShaderUtilities.ID_FaceDilate, 0.2f);
            return material;
        });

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

        private static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Rounded(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 0.4f;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Image Panel(string name, Transform parent, Color color, Vector2 min, Vector2 max)
        {
            RectTransform rect = Rect(name, parent, min, Vector2.zero, Vector2.zero);
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI Text(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, string text, float fontSize, Color color)
        {
            RectTransform rect = Rect(name, parent, anchor, position, size);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSharedMaterial = OutlinedText();
            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private static VolumeProfile Profile()
        {
            string path = Base + "Classroom/SchoolDance_Profile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 1.05f;
            bloom.intensity.value = 0.35f;
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.value = TonemappingMode.Neutral;
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.value = 10f;
            color.contrast.value = 8f;
            foreach (VolumeComponent component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static void Vignette()
        {
            string path = Base + "Classroom/Vignette.png";
            if (File.Exists(path)) return;
            const int Size = 256;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f) / Size * 2f - Vector2.one;
                    float edge = Mathf.Pow(Mathf.Pow(Mathf.Abs(p.x), 4f) + Mathf.Pow(Mathf.Abs(p.y), 4f), 0.25f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1.05f, edge))));
                }
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        private static void CheckNotPlaying()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Play 중에는 만들 수 없습니다.");
        }

        private static void Set(Component target, params (string name, object value)[] fields)
        {
            var serialized = new SerializedObject(target);
            foreach ((string name, object value) in fields)
            {
                SerializedProperty property = serialized.FindProperty(name) ?? throw new System.ArgumentException($"{target.GetType().Name}.{name}");
                if (value is System.Array list)
                {
                    property.arraySize = list.Length;
                    for (int i = 0; i < list.Length; i++)
                    {
                        if (list.GetValue(i) is string text) property.GetArrayElementAtIndex(i).stringValue = text;
                        else property.GetArrayElementAtIndex(i).objectReferenceValue = (Object)list.GetValue(i);
                    }
                }
                else property.objectReferenceValue = (Object)value ?? throw new System.ArgumentException($"{target.GetType().Name}.{name}이 비었습니다.");
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static void Remap(ModelImporter importer, string name, Material material) =>
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);

        private static void Texture(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        // 보드 건물과 같은 재질 설정에 색표만 바꿔 끼운다.
        private static Material Lit(string name)
        {
            Material material = LoadOrCreate(Base + name + ".mat", () => new Material(AssetDatabase.LoadAssetAtPath<Material>(SurfaceSource)));
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Base + name + ".png"));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static T LoadOrCreate<T>(string path, System.Func<T> create) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            asset = create();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
