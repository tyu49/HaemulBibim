using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HaemulBibim.Board;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HaemulBibim.BoarRace.EditorTools
{
    /// <summary>
    /// Source~에서 내보낸 모델, 동작, 소리와 BoarTrack의 길로 BoarRace.unity를 통째로 만든다.
    /// 다시 만들면 손으로 고친 내용이 사라지므로 메뉴에 두지 않았다.
    /// </summary>
    public static partial class BoarRaceBuilder
    {
        private const string Base = "Assets/_Base/BoarRace/";
        private const string ScenePath = Base + "BoarRace.unity";
        private const string Race = "Assets/_Base/HorseRace/", Walk = "Assets/_Base/HealthWalk/";
        private const string Avatar = "Assets/_Base/BoardPlayer/BoardPlayer.prefab";
        private const string AvatarController = "Assets/_Base/BoardPlayer/BoardPlayer.controller";
        private const string SurfaceSource = "Assets/_Member/Latte_Lover/BoardIsland/BoardTownKit/BoardTown_Surface.mat";
        private const float BoarScale = 0.82f;
        private static readonly string[] Dances = { "VictoryRide", "TakeTheL", "Breakdance", "BadChallenge" };
        private static readonly Color Ink = new(0.16f, 0.09f, 0.08f);
        private static readonly Color Haze = new(0.99f, 0.77f, 0.64f);

        private static TMP_FontAsset font;
        private static Material surface;
        private static string[] palette;

        // ---------- 가져오기 ----------

        public static void ImportAssets()
        {
            CheckNotPlaying();
            var texture = (TextureImporter)AssetImporter.GetAtPath(Base + "Props/Boar_Palette.png");
            texture.mipmapEnabled = false;
            texture.filterMode = FilterMode.Point;
            texture.textureCompression = TextureImporterCompression.Uncompressed;
            texture.SaveAndReimport();
            surface = LoadOrCreate(Base + "Props/Boar_Palette.mat", () => new Material(AssetDatabase.LoadAssetAtPath<Material>(SurfaceSource)));
            surface.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Base + "Props/Boar_Palette.png"));
            surface.enableInstancing = true;
            EditorUtility.SetDirty(surface);

            foreach (string path in Directory.GetFiles(Base + "Props", "*.fbx"))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = importer.importCameras = importer.importLights = false;
                importer.isReadable = Path.GetFileNameWithoutExtension(path) == "Post";
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Boar_Palette"), surface);
                importer.SaveAndReimport();
            }

            string moves = Base + "Moves/BoarRace_Moves.fbx";
            var model = (ModelImporter)AssetImporter.GetAtPath(moves);
            model.animationType = ModelImporterAnimationType.Generic;
            model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            // 뼈대만 든 파일은 맨 위 노드가 접혀 경로가 달라지므로 그대로 둔다.
            model.preserveHierarchy = true;
            model.animationCompression = ModelImporterAnimationCompression.Off;
            ModelImporterClipAnimation[] clips = model.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = clip.takeName.Substring(clip.takeName.LastIndexOf('|') + 1);
                clip.loopTime = clip.name is "RideIdle" or "RideRun" or "RideAir";
            }
            model.clipAnimations = clips;
            model.SaveAndReimport();

            Dictionary<string, Motion> states = AssetDatabase.LoadAllAssetsAtPath(moves).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name, c => (Motion)c);
            var original = AssetDatabase.LoadAssetAtPath<AnimatorController>(AvatarController);
            foreach (ChildAnimatorState state in original.layers[0].stateMachine.states)
                if (Dances.Contains(state.state.name)) states[state.state.name] = state.state.motion;
            string path2 = Base + "Moves/BoarRider.controller";
            AssetDatabase.DeleteAsset(path2);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path2);
            foreach (KeyValuePair<string, Motion> state in states) controller.layers[0].stateMachine.AddState(state.Key).motion = state.Value;

            var music = (AudioImporter)AssetImporter.GetAtPath(Base + "Audio/Ride.wav");
            AudioImporterSampleSettings settings = music.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.CompressedInMemory;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            music.defaultSampleSettings = settings;
            music.SaveAndReimport();
            AssetDatabase.SaveAssets();
        }

        // ---------- 씬 ----------

        public static void BuildScene()
        {
            CheckNotPlaying();
            Scene previous = SceneManager.GetActiveScene();
            if (previous.path == ScenePath) throw new InvalidOperationException("다른 씬을 연 뒤에 실행합니다.");
            LoadShared();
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

        private static void LoadShared()
        {
            font = AssetDatabase.FindAssets("Recipekorea t:TMP_FontAsset", new[] { Race + "Fonts" }).Select(id => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(id))).First();
            surface = AssetDatabase.LoadAssetAtPath<Material>(Base + "Props/Boar_Palette.mat");
            palette = File.ReadAllLines(Base + "Source~/palette.txt");
        }

        private static void Build()
        {
            Transform world = new GameObject("World").transform;
            BuildLand(world);
            BuildScenery(world);

            // 해 질 녘: 앞쪽에 낮게 뜬 해가 긴 그림자를 끌고, 등 뒤의 옅은 빛이 탄 사람을 밝힌다.
            Light sun = Sun("Sun", new Vector3(24f, 206f, 0f), new Color(1f, 0.83f, 0.62f), 2.5f, LightShadows.Soft);
            sun.shadowStrength = 0.78f;
            Sun("Fill", new Vector3(38f, 12f, 0f), new Color(0.84f, 0.84f, 1f), 0.75f, LightShadows.None);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.52f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.48f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.30f, 0.32f);
            Material sky = LoadOrCreate(Base + "Land/Boar_Sky.mat", () => new Material(Shader.Find("HaemulBibim/WalkSky")));
            sky.SetColor("_Top", new Color(0.17f, 0.30f, 0.66f));
            sky.SetColor("_Middle", new Color(0.74f, 0.52f, 0.72f));
            sky.SetColor("_Horizon", Haze);
            sky.SetColor("_SunColor", new Color(1f, 0.93f, 0.68f));
            sky.SetFloat("_SunSize", 0.988f);
            RenderSettings.skybox = sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Haze;
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 520f;
            new GameObject("Volume", typeof(Volume)).GetComponent<Volume>().sharedProfile = Profile();

            var view = new GameObject("Camera", typeof(Camera), typeof(AudioListener), typeof(BoarRaceCamera)) { tag = "MainCamera" }.GetComponent<BoarRaceCamera>();
            Camera camera = view.GetComponent<Camera>();
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 1100f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camera.transform.position = BoarTrack.At(-5.7f, 0f, 3.1f).position;

            Transform audio = new GameObject("Audio").transform;
            AudioSource music = Source(audio, "Music", "Ride", 0.5f), wind = Source(audio, "Wind", "Wind", 0.35f), effects = Source(audio, "Effects", null, 0.9f);

            var props = new GameObject("Props", typeof(BoarProps)).GetComponent<BoarProps>();
            Set(props, ("models", new[] { "Cactus_A", "Cactus_B", "Rock_A", "Rock_B", "Skull", "Wagon", "Weed" }.Select(Wrapped).ToArray()), ("fruit", Wrapped("Fruit")), ("wild", BuildWild(props.transform)));

            var intro = new GameObject("Intro", typeof(BoarRaceIntro)).GetComponent<BoarRaceIntro>();
            Set(intro, ("effects", effects), ("wind", wind), ("snortSound", Clip("Snort")), ("gruntSound", Clip("Grunt")), ("hoofSound", Clip("Hoof_1")), ("whipSound", Clip("Whip")));

            Transform herd = new GameObject("Mounts").transform;
            BoarMount[] mounts = Enumerable.Range(0, 4).Select(i => BuildMount(herd, i, props.transform.GetComponentInChildren<BoarWild>(true))).ToArray();

            ParticleSystem lines = SpeedLines(camera.transform);
            BlowingSand(camera.transform);

            // 결과: 해를 등진 바위 위
            const float ResultS = BoarCourse.Length + 84f;
            var spots = new List<Transform>();
            Transform podium = Child(world, "Podium");
            foreach ((float x, float forward, float height) in new[] { (0f, 0f, 1.5f), (-3.1f, -0.7f, 0.85f), (3.1f, -0.7f, 0.5f), (5.9f, -1.6f, 0.22f) })
            {
                Pose stand = BoarTrack.At(ResultS + forward, x);
                Transform rock = Prop("Pedestal", podium, stand.position + Vector3.down * 0.1f, spots.Count * 40f);
                rock.localScale = new Vector3(1.15f, (height + 0.1f) / 0.98f, 1.15f);
                var spot = Child(podium, "Spot_" + (spots.Count + 1));
                spot.SetPositionAndRotation(stand.position + Vector3.up * height, stand.rotation * Quaternion.Euler(0f, 180f - x * 5f, 0f));
                spots.Add(spot);
            }
            Transform resultView = Child(world, "ResultView");
            resultView.position = BoarTrack.At(ResultS - 10.5f, 0.6f, 2.1f).position;
            resultView.rotation = Quaternion.LookRotation(BoarTrack.At(ResultS, 0.9f, 2.05f).position - resultView.position);

            BoarRaceHud hud = BuildHud();
            var game = new GameObject("BoarRaceGame", typeof(BoarRaceGame)).GetComponent<BoarRaceGame>();
            AudioClip Shared(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>(Race + "Audio/" + file);
            Set(game, ("view", view), ("mounts", mounts), ("props", props), ("intro", intro), ("hud", hud), ("speedLines", lines), ("podium", spots.ToArray()), ("resultView", resultView), ("victoryDances", Dances),
                ("music", music), ("effects", effects), ("wind", wind), ("hoofSounds", new[] { Clip("Hoof_0"), Clip("Hoof_1"), Clip("Hoof_2") }), ("titleSound", Shared("Intro_Title.wav")), ("countSound", Shared("Count.ogg")), ("goSound", Shared("Count_End.ogg")),
                ("whipSound", Clip("Whip")), ("squealSound", Clip("Squeal")), ("gruntSound", Clip("Grunt")), ("crashSound", Clip("Crash")), ("eatSound", Clip("Eat")), ("leapSound", Clip("Leap")), ("landSound", Clip("Land")), ("finishSound", Clip("Finish")),
                ("resultSound", Shared("Children yay.ogg")));
        }

        // ---------- 멧돼지와 탄 사람 ----------

        private sealed class BoarParts
        {
            public Transform Boar, Head, Tail, Blanket, Saddle;
            public Transform[] Legs;
            public Renderer[] Hides;
        }

        private static BoarParts BuildBoar(Transform root, bool saddled)
        {
            Transform boar = Child(root, "Boar");
            boar.localScale = Vector3.one * BoarScale;
            Dictionary<string, Vector3> joints = File.ReadAllLines(Base + "Source~/boar.txt").Select(line => line.Split(' ')).ToDictionary(row => row[0], row => new Vector3(Number(row[1]), Number(row[2]), Number(row[3])));
            Transform Part(string name)
            {
                Transform part = Prop(name, boar, Vector3.zero, 0f);
                part.localPosition = joints[name];
                return part;
            }
            // 몸이 출렁여도 발은 땅에 붙어 있도록 피벗을 배 아래에 둔다.
            Part("Boar_Body");
            Transform head = Part("Boar_Head"), tail = Part("Boar_Tail");
            Transform[] legs = new[] { "FL", "FR", "BL", "BR" }.Select(leg => Part("Boar_Leg_" + leg)).ToArray();
            // 안장과 담요는 탄 사람의 것이라 갈아타도 그대로다. 나머지 가죽만 바뀐다.
            Renderer[] hides = boar.GetComponentsInChildren<Renderer>();
            Transform blanket = saddled ? Part("Boar_Blanket") : null, seat = Child(boar, "Seat");
            if (saddled) Part("Boar_Saddle");
            seat.localPosition = joints["Seat"];
            return new BoarParts { Boar = boar, Head = head, Tail = tail, Blanket = blanket, Saddle = seat, Legs = legs, Hides = hides };
        }

        /// <summary>안장이 없는 멧돼지. 실행 중에 필요한 만큼 복사해 쓴다.</summary>
        private static BoarWild BuildWild(Transform parent)
        {
            Transform root = Child(parent, "WildBoar");
            BoarParts parts = BuildBoar(root, false);
            foreach (Renderer part in parts.Hides) part.sharedMaterial = WildHide();
            Transform sign = Child(root, "Sign"), aim = Child(root, "Aim");
            aim.localPosition = new Vector3(0f, 1f, 0f);
            // 하늘과 바위 어느 쪽에 겹쳐도 보이게 노란 원 위에 얼굴을 얹는다.
            SpriteRenderer disc = Sprite("Disc", sign, WalkIcon("Runner"), 1.15f);
            disc.color = new Color(1f, 0.79f, 0.2f);
            disc.sharedMaterial = Overlay();
            disc.sortingOrder = 4;
            foreach ((Transform holder, string icon, float size) in new[] { (sign, "BoarFace", 0.8f), (aim, "Aim", 1.9f) })
            {
                SpriteRenderer mark = Sprite("Mark", holder, Icon(icon), size);
                mark.sharedMaterial = Overlay();
                mark.sortingOrder = 5;
            }
            var wild = root.gameObject.AddComponent<BoarWild>();
            Set(wild, ("boar", parts.Boar), ("head", parts.Head), ("tail", parts.Tail), ("legs", parts.Legs), ("hides", parts.Hides), ("dust", Dust(root)), ("sign", sign), ("aim", aim));
            root.gameObject.SetActive(false);
            return wild;
        }

        // 모래와 바위 사이에서 눈에 띄도록 은빛 가죽과 붉은 눈으로 칠한 색표
        private static Material WildHide() => LoadOrCreate(Base + "Props/Boar_Wild.mat", () =>
        {
            const string file = Base + "Props/Boar_Wild.png";
            var colors = new Texture2D(2, 2);
            colors.LoadImage(File.ReadAllBytes(Base + "Props/Boar_Palette.png"));
            int cell = colors.width / 8;
            foreach ((string name, string hex) in new[] { ("hide", "#A9B6CC"), ("hide2", "#8793AE"), ("hide3", "#CBD5E4"), ("mane", "#38405C"), ("eye", "#FF4B36") })
            {
                int index = Array.IndexOf(palette, name);
                ColorUtility.TryParseHtmlString(hex, out Color color);
                colors.SetPixels(index % 8 * cell, index / 8 * cell, cell, cell, Enumerable.Repeat(color, cell * cell).ToArray());
            }
            File.WriteAllBytes(file, colors.EncodeToPNG());
            AssetDatabase.ImportAsset(file);
            var texture = (TextureImporter)AssetImporter.GetAtPath(file);
            texture.mipmapEnabled = false;
            texture.filterMode = FilterMode.Point;
            texture.textureCompression = TextureImporterCompression.Uncompressed;
            texture.SaveAndReimport();
            var material = new Material(surface);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(file));
            return material;
        });

        private static ParticleSystem Dust(Transform root)
        {
            ParticleSystem dust = Particles("Dust", root, new Vector2(0.3f, 0.75f), new Vector2(0.6f, 2.8f), new Vector2(0.07f, 0.24f), -0.06f, 45f, 140, new Color(0.93f, 0.76f, 0.58f));
            dust.transform.localPosition = new Vector3(0f, 0.1f, -0.4f);
            dust.transform.localRotation = Quaternion.Euler(-35f, 180f, 0f);
            ParticleSystem.ShapeModule feet = dust.shape;
            feet.radius = 0.3f;
            return dust;
        }

        private static BoarMount BuildMount(Transform parent, int index, BoarWild stray)
        {
            Transform root = Child(parent, "Mount_" + (index + 1));
            BoarParts parts = BuildBoar(root, true);

            var avatar = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Avatar), root);
            Animator animator = avatar.GetComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Base + "Moves/BoarRider.controller");
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Transform hand = avatar.GetComponentsInChildren<Transform>().First(bone => bone.name == "Hand.R");
            Transform whip = Prop("Whip", hand, hand.position, 0f);
            whip.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            Transform tip = Child(whip, "Tip");
            tip.localPosition = new Vector3(0f, 0.3f, 0f);

            var lash = new GameObject("Lash", typeof(LineRenderer), typeof(BoarLash)).GetComponent<BoarLash>();
            lash.transform.SetParent(root, false);
            var line = lash.GetComponent<LineRenderer>();
            line.sharedMaterial = LoadOrCreate(Base + "Props/Boar_Lash.mat", () =>
            {
                // 1보다 밝은 색이라 휘두를 때 빛이 번진다.
                var cord = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                cord.SetColor("_BaseColor", new Color(2f, 2f, 2f));
                return cord;
            });
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 0.5f), new Keyframe(1f, 0.15f));
            line.numCapVertices = line.numCornerVertices = 2;
            Set(lash, ("tip", tip));

            TextMeshPro label = WorldText("Name", root, new Vector3(0f, 2.42f, 0f), 3.6f, Color.white);
            Transform medal = Child(root, "Medal");
            SpriteRenderer face = Sprite("Face", medal, WalkIcon("Medal"), 0.8f);
            TextMeshPro number = WorldText("Number", medal, new Vector3(0f, -0.03f, -0.02f), 5.4f, Color.white);
            Transform aim = Child(root, "Aim");
            aim.localPosition = new Vector3(0f, 1.35f, 0f);
            SpriteRenderer mark = Sprite("Mark", aim, Icon("Aim"), 1.9f);
            mark.sharedMaterial = Overlay();
            mark.sortingOrder = 5;

            ParticleSystem dust = Dust(root);
            ParticleSystem burst = Particles("Burst", root, new Vector2(0.35f, 0.9f), new Vector2(3f, 9f), new Vector2(0.04f, 0.13f), 1.6f, 75f, 180, Color.white);
            burst.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            burst.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystem snort = Particles("Snort", parts.Head, new Vector2(0.3f, 0.65f), new Vector2(1.2f, 3f), new Vector2(0.025f, 0.08f), -0.1f, 24f, 60, new Color(1f, 0.97f, 0.93f));
            snort.transform.localPosition = new Vector3(0f, -0.17f, 0.8f);
            snort.transform.localRotation = Quaternion.Euler(25f, 0f, 0f);
            ParticleSystem boost = Particles("Boost", root, new Vector2(0.25f, 0.6f), new Vector2(1f, 3f), new Vector2(0.05f, 0.17f), -0.3f, 25f, 160, new Color(1f, 0.55f, 0.16f));
            boost.transform.localPosition = new Vector3(0f, 0.35f, -0.8f);
            boost.transform.localRotation = Quaternion.Euler(-15f, 180f, 0f);
            ParticleSystem.MainModule main = boost.main;
            main.duration = BoarRider.BoostTicks * BoarCourse.Step;
            ParticleSystem.EmissionModule emission = boost.emission;
            emission.enabled = true;
            emission.rateOverTime = 75f;

            var mount = root.gameObject.AddComponent<BoarMount>();
            Set(mount, ("boar", parts.Boar), ("head", parts.Head), ("tail", parts.Tail), ("saddle", parts.Saddle), ("legs", parts.Legs), ("hides", parts.Hides), ("wildHide", WildHide()), ("stray", stray), ("blanket", parts.Blanket.GetComponentInChildren<Renderer>()), ("avatar", avatar.GetComponent<BoardPlayerMotion>()), ("lash", lash), ("nameLabel", label),
                ("medal", medal.gameObject), ("medalNumber", number), ("medalFace", face), ("dust", dust), ("burst", burst), ("snort", snort), ("boost", boost), ("aim", aim.gameObject));
            SetColors(mount, "medalColors", RankColors);
            return mount;
        }

        private static readonly Color[] RankColors = { new(1f, 0.79f, 0.2f), new(0.80f, 0.86f, 0.94f), new(0.95f, 0.60f, 0.32f), new(0.60f, 0.60f, 0.72f) };

        private static float Number(string text) => float.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        private static SpriteRenderer Sprite(string name, Transform parent, Sprite sprite, float size)
        {
            var renderer = new GameObject(name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.transform.localScale = Vector3.one * size;
            renderer.sprite = sprite;
            return renderer;
        }

        // 몸에 가려지지 않게 항상 앞에 그린다.
        private static Material Overlay() => LoadOrCreate(Base + "Props/Boar_Aim.mat", () =>
        {
            var material = new Material(Shader.Find("Sprites/Default"));
            material.renderQueue = 3500;
            return material;
        });

        private static ParticleSystem SpeedLines(Transform camera)
        {
            ParticleSystem lines = Particles("SpeedLines", camera, new Vector2(0.22f, 0.4f), Vector2.zero, new Vector2(0.03f, 0.07f), 0f, 0f, 140, new Color(1f, 0.93f, 0.78f));
            lines.transform.localPosition = new Vector3(0f, 0f, 10f);
            lines.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            ParticleSystem.MainModule main = lines.main;
            main.duration = 0.8f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            ParticleSystem.EmissionModule emission = lines.emission;
            emission.enabled = true;
            emission.rateOverTime = 110f;
            ParticleSystem.ShapeModule ring = lines.shape;
            ring.shapeType = ParticleSystemShapeType.Circle;
            ring.radius = 5.2f;
            ring.radiusThickness = 0.35f;
            // 원 모양은 바깥으로 쏘므로 앞에서 뒤로 흐르게 속도를 따로 준다.
            Flow(lines, new Vector3(0f, 0f, 24f), new Vector3(0f, 0f, 36f));
            Stretched(lines, 0.075f);
            return lines;
        }

        private static void BlowingSand(Transform camera)
        {
            ParticleSystem sand = Particles("BlowingSand", camera, new Vector2(0.7f, 1.4f), Vector2.zero, new Vector2(0.015f, 0.05f), 0f, 0f, 220, new Color(1f, 0.86f, 0.62f));
            sand.transform.localPosition = new Vector3(6f, 0f, 14f);
            ParticleSystem.MainModule main = sand.main;
            main.loop = main.playOnAwake = true;
            ParticleSystem.EmissionModule emission = sand.emission;
            emission.enabled = true;
            emission.rateOverTime = 110f;
            ParticleSystem.ShapeModule box = sand.shape;
            box.shapeType = ParticleSystemShapeType.Box;
            box.scale = new Vector3(26f, 9f, 22f);
            Flow(sand, new Vector3(-13f, -0.6f, -2f), new Vector3(-7f, 0.8f, 2f));
            Stretched(sand, 0.05f);
        }

        private static void Flow(ParticleSystem system, Vector3 min, Vector3 max)
        {
            ParticleSystem.VelocityOverLifetimeModule flow = system.velocityOverLifetime;
            flow.enabled = true;
            flow.space = system.main.simulationSpace;
            flow.x = new ParticleSystem.MinMaxCurve(min.x, max.x);
            flow.y = new ParticleSystem.MinMaxCurve(min.y, max.y);
            flow.z = new ParticleSystem.MinMaxCurve(min.z, max.z);
        }

        private static void Stretched(ParticleSystem system, float velocityScale)
        {
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = velocityScale;
            renderer.lengthScale = 1f;
            renderer.sharedMaterial = LoadOrCreate(Base + "Props/Boar_Streak.mat", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void SetColors(Component target, string name, Color[] colors)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(name);
            property.arraySize = colors.Length;
            for (int i = 0; i < colors.Length; i++) property.GetArrayElementAtIndex(i).colorValue = colors[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // 가져온 모델은 회전값을 갖고 있어 빈 부모로 감싼 프리팹을 쓴다.
        private static GameObject Wrapped(string model)
        {
            Transform root = Prop(model, null, Vector3.zero, 0f);
            Directory.CreateDirectory(Base + "Prefabs");
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, $"{Base}Prefabs/{model}.prefab");
            Object.DestroyImmediate(root.gameObject);
            return prefab;
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static Transform Prop(string model, Transform parent, Vector3 position, float yaw)
        {
            Transform root = new GameObject(model).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var item = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Base}Props/{model}.fbx"), root);
            item.transform.localPosition = Vector3.zero;
            return root;
        }

        // ---------- 부품 ----------

        private static Light Sun(string name, Vector3 angles, Color color, float intensity, LightShadows shadows)
        {
            var light = new GameObject(name, typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(angles);
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows;
            return light;
        }

        private static ParticleSystem Particles(string name, Transform parent, Vector2 life, Vector2 speed, Vector2 size, float gravity, float angle, int max, Color color)
        {
            var system = new GameObject(name, typeof(ParticleSystem)).GetComponent<ParticleSystem>();
            system.transform.SetParent(parent, false);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.maxParticles = max;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = 0.08f;
            ParticleSystem.SizeOverLifetimeModule over = system.sizeOverLifetime;
            over.enabled = true;
            over.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            renderer.sharedMaterial = LoadOrCreate(Base + "Props/Boar_Dust.mat", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Simple Lit")));
            return system;
        }

        private static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Base}Audio/{name}.wav");

        private static AudioSource Source(Transform parent, string name, string clip, float volume)
        {
            var source = new GameObject(name, typeof(AudioSource)).GetComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            source.loop = clip != null;
            if (clip != null) source.clip = Clip(clip);
            return source;
        }

        private static TextMeshPro WorldText(string name, Transform parent, Vector3 position, float size, Color color)
        {
            var label = new GameObject(name, typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            label.transform.SetParent(parent, false);
            label.transform.localPosition = position;
            label.rectTransform.sizeDelta = new Vector2(3f, 0.6f);
            label.font = font;
            label.fontSharedMaterial = OutlinedText();
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            return label;
        }

        private static Material OutlinedText() => LoadOrCreate(Base + "UI/Text_Outline.mat", () =>
        {
            var material = new Material(font.material);
            material.EnableKeyword("OUTLINE_ON");
            material.SetColor(ShaderUtilities.ID_OutlineColor, Ink);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.28f);
            material.SetFloat(ShaderUtilities.ID_FaceDilate, 0.2f);
            return material;
        });

        private static VolumeProfile Profile()
        {
            string path = Base + "Land/BoarRace_Profile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 0.95f;
            bloom.intensity.value = 0.55f;
            profile.Add<Tonemapping>(true).mode.value = TonemappingMode.Neutral;
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.value = 12f;
            color.contrast.value = 14f;
            color.postExposure.value = 0.1f;
            foreach (VolumeComponent component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            AssetDatabase.SaveAssets();
            return profile;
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
                    for (int i = 0; i < list.Length; i++)
                    {
                        if (list.GetValue(i) is string text) property.GetArrayElementAtIndex(i).stringValue = text;
                        else property.GetArrayElementAtIndex(i).objectReferenceValue = (Object)list.GetValue(i);
                    }
                }
                else property.objectReferenceValue = (Object)value ?? throw new ArgumentException($"{target.GetType().Name}.{name}이 비었습니다.");
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T LoadOrCreate<T>(string path, Func<T> create) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            asset = create();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
