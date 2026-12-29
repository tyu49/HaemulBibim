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
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HaemulBibim.HealthWalk.EditorTools
{
    /// <summary>
    /// Source~에서 내보낸 모델, 동작, 소리와 HealthWalkCourse의 코스로 HealthWalk.unity를 통째로 만든다.
    /// 다시 만들면 손으로 고친 내용이 사라지므로 메뉴에 두지 않았다.
    /// </summary>
    public static partial class HealthWalkBuilder
    {
        private const string Base = "Assets/_Base/HealthWalk/";
        private const string ScenePath = Base + "HealthWalk.unity";
        private const string School = "Assets/_Base/SchoolDance/";
        private const string Race = "Assets/_Base/HorseRace/";
        private const string Avatar = "Assets/_Base/BoardPlayer/BoardPlayer.prefab";
        private const string AvatarController = "Assets/_Base/BoardPlayer/BoardPlayer.controller";
        private const string SurfaceSource = "Assets/_Member/Latte_Lover/BoardIsland/BoardTownKit/BoardTown_Surface.mat";
        private const string SeaSource = "Assets/_Base/BoardMap/Shaders/Water_Sea.mat";
        private static readonly string[] Dances = { "VictoryRide", "TakeTheL", "Breakdance", "BadChallenge" };
        private static readonly Color Ink = new(0.13f, 0.12f, 0.2f);

        private static TMP_FontAsset font;
        private static Material surface;
        private static string[] palette;

        // ---------- 가져오기 ----------

        public static void ImportAssets()
        {
            CheckNotPlaying();
            var texture = (TextureImporter)AssetImporter.GetAtPath(Base + "Props/Walk_Palette.png");
            texture.mipmapEnabled = false;
            texture.filterMode = FilterMode.Point;
            texture.textureCompression = TextureImporterCompression.Uncompressed;
            texture.SaveAndReimport();
            surface = LoadOrCreate(Base + "Props/Walk_Palette.mat", () => new Material(AssetDatabase.LoadAssetAtPath<Material>(SurfaceSource)));
            surface.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Base + "Props/Walk_Palette.png"));
            surface.enableInstancing = true;
            EditorUtility.SetDirty(surface);

            foreach (string path in Directory.GetFiles(Base + "Props", "*.fbx"))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = importer.importCameras = importer.importLights = false;
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Walk_Palette"), surface);
                importer.SaveAndReimport();
            }

            string moves = Base + "Moves/HealthWalk_Moves.fbx";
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
                clip.loopTime = clip.name.StartsWith("Run") || clip.name is "CrawlFast" or "Tired" or "PlayerRun" or "PlayerPanic" or "PlayerWarm";
            }
            model.clipAnimations = clips;
            model.SaveAndReimport();

            AnimationClip[] all = AssetDatabase.LoadAllAssetsAtPath(moves).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToArray();
            Controller("Moves/WalkTeacher.controller", all.Where(c => !c.name.StartsWith("Player")).ToDictionary(c => c.name, c => (Motion)c));
            Dictionary<string, Motion> player = all.Where(c => c.name.StartsWith("Player")).ToDictionary(c => c.name, c => (Motion)c);
            var original = AssetDatabase.LoadAssetAtPath<AnimatorController>(AvatarController);
            foreach (ChildAnimatorState state in original.layers[0].stateMachine.states)
                if (Dances.Contains(state.state.name)) player[state.state.name] = state.state.motion;
            Controller("Moves/WalkPlayer.controller", player);
            AssetDatabase.SaveAssets();
        }

        private static void Controller(string path, Dictionary<string, Motion> states)
        {
            AssetDatabase.DeleteAsset(Base + path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(Base + path);
            foreach (KeyValuePair<string, Motion> state in states) controller.layers[0].stateMachine.AddState(state.Key).motion = state.Value;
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
            surface = AssetDatabase.LoadAssetAtPath<Material>(Base + "Props/Walk_Palette.mat");
            palette = File.ReadAllLines(Base + "Source~/palette.txt");
        }

        private static void Build()
        {
            var world = new GameObject("World").transform;
            BuildLand(world);
            BuildScenery(world);
            float end = HealthWalkCourse.Length;

            // 빛과 공기
            Light sun = Sun("Sun", new Vector3(48f, -38f, 0f), new Color(1f, 0.93f, 0.8f), 1.75f, LightShadows.Soft);
            sun.shadowStrength = 0.72f;
            Sun("Fill", new Vector3(28f, 150f, 0f), new Color(0.72f, 0.86f, 1f), 0.45f, LightShadows.None);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.82f, 0.98f);
            RenderSettings.ambientEquatorColor = new Color(0.78f, 0.80f, 0.80f);
            RenderSettings.ambientGroundColor = new Color(0.62f, 0.55f, 0.46f);
            RenderSettings.skybox = LoadOrCreate(Base + "Land/Walk_Sky.mat", () =>
            {
                var sky = new Material(Shader.Find("HaemulBibim/WalkSky"));
                return sky;
            });
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.88f, 0.96f);
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 620f;
            var volume = new GameObject("Volume", typeof(Volume)).GetComponent<Volume>();
            volume.sharedProfile = Profile();

            // 카메라와 백미러
            var view = new GameObject("Camera", typeof(Camera), typeof(AudioListener), typeof(HealthWalkCamera)) { tag = "MainCamera" }.GetComponent<HealthWalkCamera>();
            Camera camera = view.GetComponent<Camera>();
            camera.nearClipPlane = 0.08f;
            camera.farClipPlane = 900f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camera.transform.SetPositionAndRotation(HealthWalkTrack.At(-5.6f, 1.5f, 0.75f).position, Quaternion.identity);
            var mirror = new GameObject("Mirror", typeof(Camera)).GetComponent<Camera>();
            RenderTexture glass = LoadOrCreate(Base + "UI/Mirror.renderTexture", () => new RenderTexture(768, 256, 24) { antiAliasing = 2 });
            mirror.targetTexture = glass;
            mirror.fieldOfView = 33f;
            mirror.nearClipPlane = 0.7f;
            mirror.farClipPlane = 160f;
            mirror.enabled = false;
            Set(view, ("mirror", mirror));

            // 소리
            Transform audio = new GameObject("Audio").transform;
            AudioSource music = Source(audio, "Music", "Chase", 0.4f), stampede = Source(audio, "Stampede", "Stampede", 0.7f), waves = Source(audio, "Waves", "Waves", 0.5f), effects = Source(audio, "Effects", null, 0.9f);

            // 입구 건물
            Animator teacher = TeacherPrefab();
            const float DoorDistance = 26.4f;
            Pose gate = HealthWalkTrack.At(-DoorDistance);
            Transform entrance = Prop("Entrance", world, gate.position, 0f);
            entrance.localScale = Vector3.one * 1.12f;
            var doors = new List<Transform>();
            foreach (int side in new[] { -1, 1 })
            {
                // 문짝 모델은 경첩에서 Unity의 +X로 뻗는다. 오른쪽 문은 뒤집어 단다.
                Transform door = Prop("Door", world, gate.position + new Vector3(side * 2.02f, 0f, 0.02f), 0f);
                door.localScale = new Vector3(-side * 1.12f, 1.12f, 1.12f);
                door.name = side < 0 ? "Door_L" : "Door_R";
                doors.Add(door);
            }
            ParticleSystem doorDust = Particles("DoorDust", world, new Vector2(0.5f, 1.3f), new Vector2(1.5f, 7f), new Vector2(0.1f, 0.38f), -0.03f, 45f, 260, new Color(0.96f, 0.9f, 0.78f));
            doorDust.transform.position = gate.position + new Vector3(0f, 1f, 0.2f);
            ParticleSystem.ShapeModule doorShape = doorDust.shape;
            doorShape.shapeType = ParticleSystemShapeType.Box;
            doorShape.scale = new Vector3(3.2f, 2.6f, 0.2f);

            var horde = new GameObject("Horde", typeof(HealthWalkHorde)).GetComponent<HealthWalkHorde>();
            ParticleSystem hordeDust = Particles("Dust", horde.transform, new Vector2(0.5f, 1.1f), new Vector2(0.4f, 2.2f), new Vector2(0.12f, 0.4f), -0.05f, 60f, 200, new Color(0.96f, 0.91f, 0.8f));
            Set(horde, ("teacher", teacher), ("dust", hordeDust), ("forms", new[] { "CrawlFast", "RunNaruto", "RunTitan", "RunMarathon", "RunHealth" }));
            SetNumbers(horde, "counts", 10, 7, 5, 6, 6);
            SetNumbers(horde, "scales", 1.3f, 1.25f, 2.05f, 1.25f, 1.25f);
            SetNumbers(horde, "speeds", 1.55f, 1.5f, 1.15f, 1.6f, 1.5f);

            var props = new GameObject("Props", typeof(HealthWalkProps)).GetComponent<HealthWalkProps>();
            BuildZones(props);

            var intro = new GameObject("Intro", typeof(HealthWalkIntro)).GetComponent<HealthWalkIntro>();
            Set(intro, ("doors", doors.ToArray()), ("doorDust", doorDust), ("effects", effects), ("waves", waves), ("thumpSound", Clip("Thump")), ("burstSound", Clip("Burst")), ("screamSound", Clip("Scream")), ("gaspSound", Clip("Gasp")));

            Transform avatarRoot = new GameObject("Avatars").transform;
            HealthWalkAvatar[] avatars = Enumerable.Range(0, 4).Select(i => BuildAvatar(avatarRoot, i)).ToArray();

            ParticleSystem lines = Particles("BoostLines", camera.transform, new Vector2(0.25f, 0.45f), new Vector2(16f, 26f), new Vector2(0.03f, 0.06f), 0f, 0f, 120, new Color(0.75f, 0.95f, 1f));
            lines.transform.localPosition = new Vector3(0f, 0f, 9f);
            lines.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            ParticleSystem.MainModule main = lines.main;
            main.duration = 0.9f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            ParticleSystem.EmissionModule emission = lines.emission;
            emission.enabled = true;
            emission.rateOverTime = 90f;
            ParticleSystem.ShapeModule ring = lines.shape;
            ring.shapeType = ParticleSystemShapeType.Circle;
            ring.radius = 4.2f;
            ring.radiusThickness = 0.35f;
            // 원 모양은 바깥으로 쏘므로 앞에서 뒤로 흐르게 속도를 따로 준다.
            main.startSpeed = 0f;
            ParticleSystem.VelocityOverLifetimeModule flow = lines.velocityOverLifetime;
            flow.enabled = true;
            flow.space = ParticleSystemSimulationSpace.Local;
            flow.x = flow.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            flow.z = new ParticleSystem.MinMaxCurve(24f, 34f);
            var lineRenderer = lines.GetComponent<ParticleSystemRenderer>();
            lineRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            lineRenderer.velocityScale = 0.07f;
            lineRenderer.lengthScale = 1f;

            // 시상대
            Pose stand = HealthWalkTrack.At(end + 8.4f);
            Transform podium = Prop("Podium", world, stand.position, 180f);
            var spots = new List<Transform>();
            foreach ((float x, float y) in new[] { (0f, 0.96f), (-1.45f, 0.64f), (1.45f, 0.41f), (-2.9f, 0.21f) })
            {
                var spot = new GameObject("Spot_" + (spots.Count + 1)).transform;
                spot.SetParent(podium, false);
                spot.position = stand.position + stand.rotation * new Vector3(-x, y, 0f);
                spot.rotation = stand.rotation * Quaternion.Euler(0f, 180f, 0f);
                spots.Add(spot);
            }
            // 시상대 앞에 지쳐 엎드린 무리까지 한 화면에 담는다.
            var resultView = new GameObject("ResultView").transform;
            resultView.position = HealthWalkTrack.At(end + 0.35f, 0.5f, 3.5f).position;
            resultView.rotation = Quaternion.LookRotation(HealthWalkTrack.At(end + 8.4f, 0.1f, 1.55f).position - resultView.position);

            HealthWalkHud hud = BuildHud(glass);
            var game = new GameObject("HealthWalkGame", typeof(HealthWalkGame)).GetComponent<HealthWalkGame>();
            Set(game, ("view", view), ("avatars", avatars), ("horde", horde), ("props", props), ("intro", intro), ("hud", hud), ("boostLines", lines), ("podium", spots.ToArray()), ("resultView", resultView), ("victoryDances", Dances),
                ("music", music), ("stampede", stampede), ("effects", effects), ("titleSound", AssetDatabase.LoadAssetAtPath<AudioClip>(Race + "Audio/Intro_Title.wav")), ("jumpSound", Clip("Jump")), ("slideSound", Clip("Slide")), ("laneSound", Clip("Lane")),
                ("turnSound", Clip("Turn")), ("hitSound", Clip("Hit")), ("drinkSound", Clip("Drink")), ("warnSound", Clip("Warn")), ("tackleSound", Clip("Tackle")), ("finishSound", Clip("Finish")), ("resultSound", AssetDatabase.LoadAssetAtPath<AudioClip>(Race + "Audio/Children yay.ogg")));
        }

        private static Animator TeacherPrefab()
        {
            string path = Base + "Moves/WalkTeacher.prefab";
            var item = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(School + "Teacher/Teacher.fbx"));
            Animator animator = item.GetComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Base + "Moves/WalkTeacher.controller");
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (Renderer part in item.GetComponentsInChildren<Renderer>())
                if (part.name is "Revolver" or "Chalk") part.gameObject.SetActive(false);
                else if (part is SkinnedMeshRenderer skin) skin.localBounds = new Bounds(skin.localBounds.center, skin.localBounds.size * 1.8f);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(item, path);
            Object.DestroyImmediate(item);
            return prefab.GetComponent<Animator>();
        }

        private static HealthWalkAvatar BuildAvatar(Transform parent, int index)
        {
            Transform root = new GameObject("Avatar_" + (index + 1)).transform;
            root.SetParent(parent, false);
            var avatar = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Avatar), root);
            Animator animator = avatar.GetComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Base + "Moves/WalkPlayer.controller");
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            TextMeshPro label = WorldText("Name", root, new Vector3(0f, 1.42f, 0f), 3f, Ink);
            var medal = new GameObject("Medal").transform;
            medal.SetParent(root, false);
            var face = new GameObject("Face", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            face.transform.SetParent(medal, false);
            face.transform.localScale = Vector3.one * 0.62f;
            face.sprite = Icon("Medal");
            TextMeshPro number = WorldText("Number", medal, new Vector3(0f, -0.03f, -0.02f), 4.2f, Color.white);
            ParticleSystem dust = Particles("Dust", root, new Vector2(0.25f, 0.55f), new Vector2(0.3f, 1.4f), new Vector2(0.04f, 0.12f), -0.05f, 50f, 60, new Color(0.98f, 0.94f, 0.84f));
            dust.transform.localPosition = new Vector3(0f, 0.05f, -0.1f);
            dust.transform.localRotation = Quaternion.Euler(-50f, 180f, 0f);
            ParticleSystem burst = Particles("Burst", root, new Vector2(0.5f, 1.1f), new Vector2(2f, 6.5f), new Vector2(0.05f, 0.15f), 1.4f, 70f, 160, Color.white);
            burst.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            burst.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var script = root.gameObject.AddComponent<HealthWalkAvatar>();
            Set(script, ("avatar", avatar.GetComponent<BoardPlayerMotion>()), ("nameLabel", label), ("dust", dust), ("burst", burst), ("medal", medal.gameObject), ("medalNumber", number), ("medalFace", face));
            var serialized = new SerializedObject(script);
            SerializedProperty colors = serialized.FindProperty("medalColors");
            Color[] ranks = { new(1f, 0.76f, 0.12f), new(0.66f, 0.72f, 0.8f), new(0.83f, 0.5f, 0.26f), new(0.42f, 0.45f, 0.55f) };
            colors.arraySize = ranks.Length;
            for (int i = 0; i < ranks.Length; i++) colors.GetArrayElementAtIndex(i).colorValue = ranks[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return script;
        }

        private static void BuildZones(HealthWalkProps props)
        {
            var serialized = new SerializedObject(props);
            SerializedProperty zones = serialized.FindProperty("zones");
            string[] names = { "Beach", "Town", "Hill" };
            zones.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
                foreach (string part in new[] { "Low", "Wide", "High", "Block" })
                    zones.GetArrayElementAtIndex(i).FindPropertyRelative(part.ToLowerInvariant()).objectReferenceValue = Wrapped($"{names[i]}_{part}");
            serialized.FindProperty("bottle").objectReferenceValue = Wrapped("Bottle", 1.5f);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // 가져온 모델은 회전값을 갖고 있어 빈 부모로 감싼 프리팹을 쓴다.
        private static GameObject Wrapped(string model, float scale = 1f)
        {
            Transform root = Prop(model, null, Vector3.zero, 0f);
            root.localScale = Vector3.one * scale;
            Directory.CreateDirectory(Base + "Prefabs");
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, $"{Base}Prefabs/{model}.prefab");
            Object.DestroyImmediate(root.gameObject);
            return prefab;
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
            renderer.sharedMaterial = LoadOrCreate(Base + "Props/Walk_Dust.mat", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Simple Lit")));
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
            string path = Base + "Land/HealthWalk_Profile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 1.05f;
            bloom.intensity.value = 0.3f;
            profile.Add<Tonemapping>(true).mode.value = TonemappingMode.Neutral;
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.value = 14f;
            color.contrast.value = 10f;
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

        private static void SetNumbers(Component target, string name, params float[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(name);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                SerializedProperty item = property.GetArrayElementAtIndex(i);
                if (item.propertyType == SerializedPropertyType.Integer) item.intValue = (int)values[i];
                else item.floatValue = values[i];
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
