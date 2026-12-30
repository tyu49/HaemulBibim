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
using Random = System.Random;

namespace HaemulBibim.SubwayBoss.EditorTools
{
    /// <summary>
    /// Source~에서 내보낸 모델, 동작, 소리로 SubwayBoss.unity를 통째로 만든다.
    /// 다시 만들면 손으로 고친 내용이 사라지므로 메뉴에 두지 않았다.
    /// </summary>
    public static partial class SubwayBossBuilder
    {
        private const string Base = "Assets/_Base/SubwayBoss/";
        private const string ScenePath = Base + "SubwayBoss.unity";
        private const string Race = "Assets/_Base/HorseRace/", Walk = "Assets/_Base/HealthWalk/";
        private const string Avatar = "Assets/_Base/BoardPlayer/BoardPlayer.prefab";
        private const string AvatarController = "Assets/_Base/BoardPlayer/BoardPlayer.controller";
        private const string SurfaceSource = "Assets/_Member/Latte_Lover/BoardIsland/BoardTownKit/BoardTown_Surface.mat";
        private const float HeroScale = 1.5f, BossScale = 3.4f;
        private static readonly string[] Dances = { "VictoryRide", "TakeTheL", "Breakdance", "BadChallenge" };
        private static readonly string[] Loops = { "HeroIdle", "HeroMoveF", "HeroMoveB", "HeroMoveL", "HeroMoveR", "HeroRun", "HeroRevive", "HeroHeld", "BossRest", "BossMoveF", "BossMoveL", "BossMoveR", "BossSit" };
        private static readonly Color Ink = new(0.07f, 0.06f, 0.10f);
        private static readonly Color Haze = new(0.075f, 0.09f, 0.15f);

        private static TMP_FontAsset font;
        private static Material surface;

        // ---------- 가져오기 ----------

        public static void ImportAssets()
        {
            CheckNotPlaying();
            var texture = (TextureImporter)AssetImporter.GetAtPath(Base + "Props/Boss_Palette.png");
            texture.mipmapEnabled = false;
            texture.filterMode = FilterMode.Point;
            texture.textureCompression = TextureImporterCompression.Uncompressed;
            texture.SaveAndReimport();
            surface = LoadOrCreate(Base + "Props/Boss_Palette.mat", () => new Material(AssetDatabase.LoadAssetAtPath<Material>(SurfaceSource)));
            surface.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Base + "Props/Boss_Palette.png"));
            surface.enableInstancing = true;
            EditorUtility.SetDirty(surface);

            foreach (string path in Directory.GetFiles(Base + "Props", "*.fbx"))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = importer.importCameras = importer.importLights = false;
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Boss_Palette"), surface);
                importer.SaveAndReimport();
            }

            string moves = Base + "Moves/Boss_Moves.fbx";
            var model = (ModelImporter)AssetImporter.GetAtPath(moves);
            model.animationType = ModelImporterAnimationType.Generic;
            model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            // 뼈대만 든 파일은 맨 위 노드가 접혀 경로가 달라지므로 그대로 둔다.
            model.preserveHierarchy = true;
            model.animationCompression = ModelImporterAnimationCompression.Optimal;
            model.animationRotationError = 0.2f;
            ModelImporterClipAnimation[] clips = model.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = clip.takeName.Substring(clip.takeName.LastIndexOf('|') + 1);
                clip.loopTime = Loops.Contains(clip.name);
            }
            model.clipAnimations = clips;
            model.SaveAndReimport();

            Dictionary<string, Motion> states = AssetDatabase.LoadAllAssetsAtPath(moves).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name, c => (Motion)c);
            var original = AssetDatabase.LoadAssetAtPath<AnimatorController>(AvatarController);
            foreach (ChildAnimatorState state in original.layers[0].stateMachine.states)
                if (Dances.Contains(state.state.name)) states[state.state.name] = state.state.motion;
            string path2 = Base + "Moves/BossFight.controller";
            AssetDatabase.DeleteAsset(path2);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path2);
            foreach (KeyValuePair<string, Motion> state in states.OrderBy(pair => pair.Key == "HeroIdle" ? 0 : 1)) controller.layers[0].stateMachine.AddState(state.Key).motion = state.Value;

            foreach (string name in new[] { "Battle", "BattleRage", "Fire", "Victory", "Defeat", "Tune" })
            {
                var music = (AudioImporter)AssetImporter.GetAtPath($"{Base}Audio/{name}.wav");
                AudioImporterSampleSettings settings = music.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.CompressedInMemory;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.7f;
                music.defaultSampleSettings = settings;
                music.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
        }

        // ---------- 씬 ----------

        public static void BuildScene()
        {
            CheckNotPlaying();
            Scene previous = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(previous.path) || previous.path == ScenePath) throw new InvalidOperationException("저장된 다른 씬을 연 뒤에 실행합니다.");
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
            surface = AssetDatabase.LoadAssetAtPath<Material>(Base + "Props/Boss_Palette.mat");
        }

        private static void Build()
        {
            Transform world = new GameObject("World").transform;
            BuildStation(world);

            // 무너진 천장으로 달빛이 비스듬히 들고, 불타는 전동차가 아래에서 붉게 비춘다.
            Light moon = Sun("Moon", new Vector3(56f, 148f, 0f), new Color(0.62f, 0.74f, 1f), 2.1f, LightShadows.Soft);
            moon.shadowStrength = 0.72f;
            Sun("Fill", new Vector3(28f, -20f, 0f), new Color(1f, 0.62f, 0.44f), 0.55f, LightShadows.None);
            RenderSettings.sun = moon;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.30f, 0.36f, 0.56f);
            RenderSettings.ambientEquatorColor = new Color(0.27f, 0.26f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.16f, 0.16f);
            Material sky = LoadOrCreate(Base + "Arena/Boss_Sky.mat", () => new Material(Shader.Find("HaemulBibim/WalkSky")));
            sky.SetColor("_Top", new Color(0.05f, 0.07f, 0.17f));
            sky.SetColor("_Middle", new Color(0.12f, 0.16f, 0.32f));
            sky.SetColor("_Horizon", new Color(0.28f, 0.24f, 0.36f));
            sky.SetColor("_SunColor", new Color(0.95f, 0.97f, 1f));
            sky.SetFloat("_SunSize", 0.992f);
            RenderSettings.skybox = sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Haze;
            RenderSettings.fogStartDistance = 16f;
            RenderSettings.fogEndDistance = 75f;
            new GameObject("Volume", typeof(Volume)).GetComponent<Volume>().sharedProfile = Profile();

            var view = new GameObject("Camera", typeof(Camera), typeof(AudioListener), typeof(FightCamera)) { tag = "MainCamera" }.GetComponent<FightCamera>();
            Camera camera = view.GetComponent<Camera>();
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 300f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camera.transform.position = new Vector3(4f, 3f, 12f);

            Transform audio = new GameObject("Audio").transform;
            AudioSource music = Source(audio, "Music", "Battle", 0.42f), rage = Source(audio, "RageMusic", "BattleRage", 0.42f), fire = Source(audio, "Fire", "Fire", 0.35f), effects = Source(audio, "Effects", null, 0.9f);
            fire.playOnAwake = true;

            var intro = new GameObject("Intro", typeof(FightIntro)).GetComponent<FightIntro>();
            Set(intro, ("effects", effects), ("tune", Clip("Tune")), ("titleSound", Clip("Critical")), ("step", Clip("Slam")));

            Transform fighters = new GameObject("Fighters").transform;
            HeroView[] heroes = Enumerable.Range(0, 4).Select(i => BuildHero(fighters, i)).ToArray();
            BossView boss = BuildBoss(fighters);
            FightShots shots = BuildShots();
            FightHud hud = BuildHud();

            var game = new GameObject("FightGame", typeof(FightGame)).GetComponent<FightGame>();
            Set(game, ("view", view), ("heroes", heroes), ("boss", boss), ("shots", shots), ("intro", intro), ("hud", hud), ("victoryDances", Dances),
                ("effects", effects), ("music", music), ("rageMusic", rage), ("victorySound", Clip("Victory")), ("defeatSound", Clip("Defeat")));
        }

        // ---------- 무너진 승강장 ----------

        private static void BuildStation(Transform world)
        {
            var random = new Random(20);
            float Between(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Prop("Arena_Floor", world, Vector3.zero, 0f);
            Prop("Arena_Wall", world, Vector3.zero, 0f);
            Prop("Arena_Dome", world, Vector3.zero, 0f);

            // 우리가 타고 온 차와, 반대편에 처박힌 차, 벽을 뚫고 누운 차
            foreach ((Vector3 at, Vector3 turn) in new[]
            {
                (new Vector3(0.4f, 0.15f, -21.2f), new Vector3(-3f, 4f, 7f)), (new Vector3(-0.8f, 0.5f, 21.4f), new Vector3(4f, 186f, -13f)), (new Vector3(17.8f, 0.3f, 6.5f), new Vector3(2f, -76f, 24f))
            })
            {
                Transform car = Prop("Train", world, at, 0f);
                car.rotation = Quaternion.Euler(turn);
            }

            // 싸우는 원 바깥을 잔해로 두른다.
            for (int i = 0; i < 26; i++)
            {
                float angle = i / 26f * Mathf.PI * 2f + Between(-0.08f, 0.08f), away = Between(13.9f, 15.9f);
                var at = new Vector3(Mathf.Sin(angle) * away, 0f, Mathf.Cos(angle) * away);
                if (Mathf.Abs(at.x) < 2.6f && i % 2 == 0) continue;
                Transform pile = Prop(i % 3 == 0 ? "Rubble_A" : "Rubble_B", world, at, Between(0f, 360f));
                pile.localScale = Vector3.one * Between(0.7f, 1.15f);
            }
            foreach ((string model, float x, float z, float yaw, float roll) in new[]
            {
                ("Vending", -14.6f, 3.6f, 104f, 0f), ("Vending", 12.7f, -7.6f, -58f, 78f), ("Bench", -13.4f, -4.4f, 72f, 0f), ("Bench", -9.4f, 11.4f, 140f, 8f), ("Bench", 9.6f, 11.3f, -150f, 86f), ("Bench", 13.7f, -1.4f, -95f, 0f)
            })
            {
                Transform prop = Prop(model, world, new Vector3(x, roll > 40f ? 0.35f : 0f, z), yaw);
                prop.rotation *= Quaternion.Euler(0f, 0f, roll);
            }

            // 매달린 형광등. 몇 개는 켜져 있다.
            Material tube = Glow("Boss_Tube", new Color(1.9f, 2.5f, 2.7f));
            for (int i = 0; i < 7; i++)
            {
                float angle = i / 7f * Mathf.PI * 2f + 0.5f;
                var at = new Vector3(Mathf.Sin(angle) * 10.8f, Between(5.6f, 6.8f), Mathf.Cos(angle) * 10.8f);
                Transform lamp = Prop("LampCase", world, at, angle * Mathf.Rad2Deg + 90f);
                lamp.rotation *= Quaternion.Euler(0f, 0f, i % 2 == 0 ? Between(-6f, 6f) : Between(18f, 40f));
                if (i % 2 != 0) continue;
                Transform glow = Prop("Glow_Tube", lamp, at, 0f);
                glow.localRotation = Quaternion.identity;
                foreach (Renderer part in glow.GetComponentsInChildren<Renderer>()) part.sharedMaterial = tube;
            }

            foreach ((float x, float z, float size) in new[] { (-3.1f, -14.6f, 1.2f), (3.4f, 15f, 1.5f), (14.4f, 8.6f, 1.3f), (-14.2f, -8.8f, 0.9f) }) Fire(world, new Vector3(x, 0.2f, z), size);
            Embers(world);

            // 달빛 기둥
            Material beam = Additive("Boss_Beam", new Color(0.55f, 0.75f, 1.2f, 0.035f));
            foreach ((float x, float z, float size) in new[] { (0.5f, 3.6f, 3.4f), (-5.5f, -2f, 1.7f) })
            {
                Transform shaft = BandObject("Moonbeam", world, beam);
                shaft.position = new Vector3(x, 0f, z);
                shaft.rotation = Quaternion.Euler(-24f, 148f, 0f);
                shaft.localScale = new Vector3(size, 15f, size);
            }
        }

        private static void Fire(Transform parent, Vector3 at, float size)
        {
            ParticleSystem flame = Particles("Fire", parent, new Vector2(0.4f, 0.95f), new Vector2(1.4f, 3.2f), new Vector2(0.14f * size, 0.42f * size), -0.12f, 12f, 90, new Color(1f, 0.55f, 0.18f));
            flame.transform.SetPositionAndRotation(at, Quaternion.Euler(-90f, 0f, 0f));
            Forever(flame, 60f);
            ParticleSystem.ShapeModule shape = flame.shape;
            shape.radius = 0.6f * size;
            Tint(flame, new Color(1f, 0.85f, 0.4f), new Color(1f, 0.28f, 0.08f));
            flame.GetComponent<ParticleSystemRenderer>().sharedMaterial = Glow("Boss_Flame", new Color(1.7f, 1.3f, 1.1f));
            var light = new GameObject("Light", typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(flame.transform, false);
            light.transform.position = at + new Vector3(-at.x, 0f, -at.z).normalized * 1.4f + Vector3.up * 1.7f;
            light.type = LightType.Point;
            light.color = new Color(1f, 0.46f, 0.18f);
            light.range = 12f;
            light.intensity = 26f * size;
        }

        private static void Embers(Transform parent)
        {
            ParticleSystem embers = Particles("Embers", parent, new Vector2(3f, 6f), Vector2.zero, new Vector2(0.012f, 0.035f), -0.01f, 0f, 220, new Color(1f, 0.6f, 0.25f));
            Forever(embers, 26f);
            embers.transform.position = Vector3.up * 1.5f;
            ParticleSystem.ShapeModule box = embers.shape;
            box.shapeType = ParticleSystemShapeType.Box;
            box.scale = new Vector3(26f, 3f, 26f);
            Flow(embers, new Vector3(-0.5f, 0.3f, -0.5f), new Vector3(0.7f, 1.2f, 0.6f));
            embers.GetComponent<ParticleSystemRenderer>().sharedMaterial = Glow("Boss_Ember", new Color(4f, 2f, 0.9f));
        }

        private static void Forever(ParticleSystem system, float rate)
        {
            ParticleSystem.MainModule main = system.main;
            main.loop = main.playOnAwake = main.prewarm = true;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;
        }

        private static void Tint(ParticleSystem system, Color from, Color to)
        {
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            color.color = gradient;
        }

        // ---------- 재질과 띠 ----------

        private static Material Glow(string name, Color color)
        {
            Material material = LoadOrCreate($"{Base}Props/{name}.mat", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Additive(string name, Color color)
        {
            Material material = Glow(name, color);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 2f);
            material.SetFloat("_Cull", 0f);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 3000;
            return material;
        }

        /// <summary>반지름 1, 높이 1인 띠. 위로 갈수록 옅어진다.</summary>
        private static Transform BandObject(string name, Transform parent, Material material)
        {
            var band = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            band.transform.SetParent(parent, false);
            band.GetComponent<MeshFilter>().sharedMesh = LoadOrCreate(Base + "Props/Band.asset", () =>
            {
                const int Sides = 72;
                var vertices = new List<Vector3>();
                var colors = new List<Color>();
                var triangles = new List<int>();
                for (int i = 0; i <= Sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / Sides;
                    foreach ((float y, float alpha) in new[] { (0f, 1f), (0.35f, 0.45f), (1f, 0f) })
                    {
                        vertices.Add(new Vector3(Mathf.Sin(angle), y, Mathf.Cos(angle)));
                        colors.Add(new Color(1f, 1f, 1f, alpha));
                    }
                    if (i == Sides) break;
                    int n = i * 3;
                    foreach (int j in new[] { 0, 1 }) triangles.AddRange(new[] { n + j, n + j + 1, n + j + 3, n + j + 3, n + j + 1, n + j + 4 });
                }
                var mesh = new Mesh { name = "Band" };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                return mesh;
            });
            var renderer = band.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return band.transform;
        }

        private static FightShots BuildShots()
        {
            Transform root = new GameObject("Shots").transform;
            Transform note = Child(root, "Note");
            Transform body = Prop("Glow_Note", note, Vector3.zero, 0f);
            body.localScale = Vector3.one * 1.5f;
            body.localPosition = new Vector3(-0.2f, 0f, 0f);
            foreach (Renderer part in body.GetComponentsInChildren<Renderer>())
            {
                part.sharedMaterial = Glow("Boss_Note", new Color(3.4f, 0.32f, 0.28f));
                part.shadowCastingMode = ShadowCastingMode.Off;
            }
            Trail(note, 0.42f, 0.24f, new Color(3f, 0.35f, 0.25f));
            Transform ring = Child(root, "Ring");
            Material wave = Additive("Boss_Wave", new Color(5f, 0.75f, 0.5f));
            BandObject("Wall", ring, wave);
            var line = new GameObject("Line", typeof(LineRenderer)).GetComponent<LineRenderer>();
            line.transform.SetParent(ring, false);
            line.useWorldSpace = false;
            line.loop = true;
            line.widthMultiplier = 0.32f;
            line.sharedMaterial = wave;
            line.shadowCastingMode = ShadowCastingMode.Off;
            var shots = root.gameObject.AddComponent<FightShots>();
            Set(shots, ("notePrefab", note.gameObject), ("ringPrefab", ring.gameObject));
            return shots;
        }

        private static TrailRenderer Trail(Transform parent, float width, float seconds, Color color)
        {
            var trail = new GameObject("Trail", typeof(TrailRenderer)).GetComponent<TrailRenderer>();
            trail.transform.SetParent(parent, false);
            trail.time = seconds;
            trail.minVertexDistance = 0.05f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.1f));
            trail.widthMultiplier = width;
            Color tint = color / color.maxColorComponent;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint, 1f) }, new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = fade;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.sharedMaterial = Additive("Boss_Trail", new Color(2.4f, 2.4f, 2.4f));
            return trail;
        }

        // ---------- 싸우는 사람들 ----------

        private static GameObject BuildAvatar(Transform root, float scale)
        {
            var avatar = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Avatar), root);
            avatar.transform.localScale = Vector3.one * scale;
            Animator animator = avatar.GetComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Base + "Moves/BossFight.controller");
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return avatar;
        }

        private static Transform Bone(GameObject avatar, string name) => avatar.GetComponentsInChildren<Transform>().First(bone => bone.name == name);

        /// <summary>손에 쥐는 것. 모델의 +Z(Blender)가 무기가 뻗는 쪽이다.</summary>
        private static Transform Held(string model, Transform hand)
        {
            Transform item = Prop(model, hand, hand.position, 0f);
            item.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            return item;
        }

        private static AudioSource Voice(Transform root, float height)
        {
            var voice = new GameObject("Voice", typeof(AudioSource)).GetComponent<AudioSource>();
            voice.transform.SetParent(root, false);
            voice.transform.localPosition = Vector3.up * height;
            voice.playOnAwake = false;
            voice.spatialBlend = 0.55f;
            voice.minDistance = 6f;
            voice.maxDistance = 40f;
            voice.dopplerLevel = 0f;
            return voice;
        }

        private static ParticleSystem Burst(string name, Transform root, Vector2 life, Vector2 speed, Vector2 size, float gravity, float angle, Color color, Material material = null)
        {
            ParticleSystem system = Particles(name, root, life, speed, size, gravity, angle, 220, color);
            system.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            if (material != null) system.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            return system;
        }

        private static HeroView BuildHero(Transform parent, int index)
        {
            Transform root = Child(parent, "Hero_" + (index + 1));
            GameObject avatar = BuildAvatar(root, HeroScale);
            Transform pole = Held("Pole", Bone(avatar, "Hand.R")), flask = Held("Flask", Bone(avatar, "Hand.L"));
            flask.localScale = Vector3.one * 1.5f;
            Transform tip = Child(pole, "Tip");
            tip.localPosition = new Vector3(0f, 0.36f, 0f);
            TrailRenderer trail = Trail(tip, 0.42f, 0.16f, new Color(2f, 2f, 2f));
            Transform chest = Child(root, "Chest");
            chest.localPosition = new Vector3(0f, 1f, 0f);

            Material sparks = Glow("Boss_Spark", new Color(4.5f, 2.6f, 1.1f));
            ParticleSystem dust = Burst("Dust", root, new Vector2(0.3f, 0.7f), new Vector2(0.8f, 2.4f), new Vector2(0.1f, 0.3f), -0.05f, 65f, new Color(0.62f, 0.62f, 0.70f));
            ParticleSystem spark = Burst("Spark", root, new Vector2(0.12f, 0.38f), new Vector2(4f, 11f), new Vector2(0.03f, 0.10f), 1.2f, 80f, new Color(1f, 0.85f, 0.5f), sparks);
            ParticleSystem heal = Burst("Heal", root, new Vector2(0.6f, 1.2f), new Vector2(0.8f, 2.2f), new Vector2(0.05f, 0.14f), -0.15f, 22f, new Color(0.4f, 1f, 0.55f), Glow("Boss_Heal", new Color(0.7f, 2.6f, 1f)));
            ParticleSystem.ShapeModule around = heal.shape;
            around.radius = 0.5f;
            ParticleSystem charge = Burst("Charge", tip, new Vector2(0.2f, 0.45f), new Vector2(1f, 4f), new Vector2(0.03f, 0.09f), 0f, 90f, new Color(1f, 0.9f, 0.5f), sparks);
            ParticleSystem blood = Burst("Blood", root, new Vector2(0.25f, 0.6f), new Vector2(2f, 6f), new Vector2(0.05f, 0.16f), 1.4f, 80f, new Color(1f, 0.92f, 0.85f));
            blood.transform.localPosition = new Vector3(0f, 1f, 0f);

            TextMeshPro label = WorldText("Name", root, new Vector3(0f, 2.15f, 0f), 2.6f, Color.white);
            AudioClip[] Clips(string name, int count) => Enumerable.Range(0, count).Select(i => Clip(name + "_" + i)).ToArray();
            var hero = root.gameObject.AddComponent<HeroView>();
            Set(hero, ("avatar", avatar.GetComponent<BoardPlayerMotion>()), ("pole", pole), ("flask", flask), ("chest", chest), ("trail", trail), ("nameLabel", label), ("dust", dust), ("spark", spark), ("heal", heal), ("charge", charge), ("blood", blood),
                ("voice", Voice(root, 1f)), ("swings", Clips("Swing", 3)), ("hits", Clips("Hit", 3)), ("steps", Clips("Step", 3)), ("heavySwing", Clip("HeavySwing")), ("critical", Clip("Critical")), ("hurt", Clip("Hurt")), ("roll", Clip("Roll")), ("drink", Clip("Drink")),
                ("charged", Clip("Charged")), ("fall", Clip("Fall")), ("rescued", Clip("Rescue")));
            return hero;
        }

        private static BossView BuildBoss(Transform parent)
        {
            Transform root = Child(parent, "Boss");
            GameObject avatar = BuildAvatar(root, 1f);

            // 옷은 기본자세에서 몸에 맞춰 만들었다. 프리팹은 팔을 조금 벌리고 서 있으므로 기본자세 행렬로 뼈에 붙인다.
            var body = avatar.GetComponentInChildren<SkinnedMeshRenderer>();
            Transform Wear(string model, string bone)
            {
                Transform part = Prop(model, null, Vector3.zero, 0f), target = Bone(avatar, bone);
                Matrix4x4 local = body.sharedMesh.bindposes[Array.IndexOf(body.bones, target)] * body.transform.worldToLocalMatrix * part.localToWorldMatrix;
                part.SetParent(target, false);
                part.localPosition = local.GetColumn(3);
                part.localRotation = local.rotation;
                part.localScale = local.lossyScale;
                return part;
            }
            Wear("Wear_Cap", "Head");
            Wear("Wear_Shades", "Head");
            Transform eyes = Wear("Glow_Eyes", "Head");
            Renderer eye = eyes.GetComponentInChildren<Renderer>();
            eye.sharedMaterial = Glow("Boss_Eyes", new Color(3f, 0.25f, 0.15f));
            Wear("Wear_Vest", "Chest");
            Wear("Wear_Hips", "Hips");
            foreach (string side in new[] { "L", "R" })
            {
                Wear("Wear_Arm" + side, "Arm." + side);
                Wear("Wear_Sleeve" + side, "Forearm." + side);
                Wear("Wear_Thigh" + side, "Thigh." + side);
                Wear("Wear_Shin" + side, "Shin." + side);
                Wear("Wear_Shoe" + side, "Foot." + side);
            }

            Transform danso = Held("Danso", Bone(avatar, "Hand.R")), tip = Child(danso, "Tip"), chest = Child(Bone(avatar, "Chest"), "Mark"), head = Child(Bone(avatar, "Head"), "Mark");
            danso.localScale = Vector3.one * 1.35f;
            tip.localPosition = new Vector3(0f, 0.44f, 0f);
            chest.position = new Vector3(0f, 0.55f, 0f);
            head.position = new Vector3(0f, 0.92f, 0f);
            var eyeLight = new GameObject("EyeLight", typeof(Light)).GetComponent<Light>();
            eyeLight.transform.SetParent(Bone(avatar, "Head"), false);
            eyeLight.transform.position = new Vector3(0f, 0.94f, 0.42f);
            eyeLight.type = LightType.Point;
            eyeLight.color = new Color(1f, 0.14f, 0.08f);
            eyeLight.range = 3f;
            eyeLight.intensity = 0f;
            avatar.transform.localScale = Vector3.one * BossScale;

            TrailRenderer trail = Trail(tip, 0.95f, 0.2f, new Color(2.4f, 0.45f, 0.3f));
            Material sparks = Glow("Boss_Spark", new Color(4.5f, 2.6f, 1.1f));
            Material red = Glow("Boss_Aura", new Color(2.6f, 0.2f, 0.16f));
            ParticleSystem dust = Burst("Dust", root, new Vector2(0.5f, 1.2f), new Vector2(1.5f, 5.5f), new Vector2(0.15f, 0.48f), -0.04f, 72f, new Color(0.58f, 0.58f, 0.66f));
            ParticleSystem debris = Burst("Debris", root, new Vector2(0.6f, 1.1f), new Vector2(3f, 9f), new Vector2(0.06f, 0.24f), 2.2f, 42f, new Color(0.42f, 0.43f, 0.50f));
            debris.GetComponent<ParticleSystemRenderer>().mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            ParticleSystem.MainModule tumble = debris.main;
            tumble.startRotation3D = true;
            tumble.startRotationX = tumble.startRotationY = tumble.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            ParticleSystem burst = Burst("Burst", root, new Vector2(0.25f, 0.7f), new Vector2(4f, 13f), new Vector2(0.05f, 0.18f), 0.9f, 90f, new Color(1f, 0.85f, 0.5f), sparks);
            ParticleSystem breath = Burst("Breath", tip, new Vector2(0.3f, 0.8f), new Vector2(1.5f, 6f), new Vector2(0.05f, 0.16f), 0f, 60f, new Color(1f, 0.4f, 0.3f), red);
            ParticleSystem aura = Burst("Aura", root, new Vector2(0.5f, 1.1f), new Vector2(0.8f, 2.4f), new Vector2(0.06f, 0.2f), -0.2f, 14f, new Color(1f, 0.4f, 0.3f), red);
            ParticleSystem.ShapeModule around = aura.shape;
            around.radius = 0.95f;
            Forever(aura, 42f);
            ParticleSystem.MainModule main = aura.main;
            main.prewarm = false;
            ParticleSystem.EmissionModule emission = aura.emission;
            emission.enabled = false;

            // 2페이즈의 쌍절곤: 단소 두 자루와 사슬 고리 여섯 개
            var nunchaku = root.gameObject.AddComponent<BossNunchaku>();
            Transform[] parts = Enumerable.Range(0, 2).Select(_ => Prop("Danso", root, Vector3.zero, 0f)).ToArray();
            Transform[] links = Enumerable.Range(0, 6).Select(_ => Prop("ChainLink", root, Vector3.zero, 0f)).ToArray();
            Transform end = Child(parts[1], "End");
            end.localPosition = new Vector3(0f, 0.44f, 0f);
            Set(nunchaku, ("held", danso), ("tip", tip), ("parts", parts), ("links", links), ("trail", Trail(end, 1.1f, 0.26f, new Color(2.4f, 0.5f, 0.2f))));
            var rageLight = new GameObject("RageLight", typeof(Light)).GetComponent<Light>();
            rageLight.transform.SetParent(root, false);
            rageLight.transform.localPosition = new Vector3(0f, 6f, 0f);
            rageLight.type = LightType.Point;
            rageLight.color = new Color(1f, 0.24f, 0.12f);
            rageLight.range = 26f;
            rageLight.intensity = 0f;

            // 기 모으기: 빛나는 구슬과 빨려 드는 불티
            Transform orb = Child(root, "Orb");
            BallObject("Core", orb, 0.62f, Glow("Boss_Orb", new Color(6f, 3.4f, 1.6f)));
            BallObject("Shell", orb, 1f, Additive("Boss_OrbShell", new Color(3.2f, 0.7f, 0.2f, 0.55f)));
            ParticleSystem inflow = Burst("Inflow", root, new Vector2(0.45f, 0.6f), new Vector2(-6.5f, -5.5f), new Vector2(0.06f, 0.18f), 0f, 0f, Color.white, sparks);
            ParticleSystem.ShapeModule globe = inflow.shape;
            globe.shapeType = ParticleSystemShapeType.Sphere;
            globe.radius = 3.3f;
            globe.radiusThickness = 0f;
            Forever(inflow, 95f);
            ParticleSystem.MainModule flow = inflow.main;
            flow.prewarm = false;
            flow.simulationSpace = ParticleSystemSimulationSpace.Local;
            ParticleSystem.EmissionModule inflowEmission = inflow.emission;
            inflowEmission.enabled = false;
            AudioSource hum = Voice(root, 3f);
            hum.name = "Hum";
            hum.clip = Clip("Gather");
            hum.loop = true;
            hum.volume = 0.75f;

            var boss = root.gameObject.AddComponent<BossView>();
            Set(boss, ("animator", avatar.GetComponent<Animator>()), ("avatar", avatar.GetComponent<BoardPlayerMotion>()), ("chest", chest), ("head", head), ("leftHand", Bone(avatar, "Hand.L")), ("weaponTip", tip), ("trail", trail), ("eyes", eye), ("eyeLight", eyeLight),
                ("dust", dust), ("debris", debris), ("glint", Star("Glint", root, 2.6f, new Color(3.4f, 3f, 2.2f))), ("danger", Star("Danger", root, 5f, new Color(6f, 0.35f, 0.2f))), ("aura", aura), ("burst", burst), ("breath", breath),
                ("voice", Voice(root, 2f)), ("steps", new[] { Clip("BossStep_0"), Clip("BossStep_1") }), ("swing", Clip("BossSwing")), ("slam", Clip("Slam")), ("glintSound", Clip("Glint")), ("dangerSound", Clip("Danger")), ("roar", Clip("Roar")), ("breakSound", Clip("Break")),
                ("note", Clip("Note")), ("ring", Clip("Ring")), ("whack", Clip("Hit_0")), ("deathFall", Clip("Slam")), ("wave", Clip("Wave")), ("volley", Clip("Volley")), ("link", Clip("Link")),
                ("nunchaku", nunchaku), ("rageLight", rageLight), ("orb", orb), ("inflow", inflow), ("hum", hum));
            return boss;
        }

        private static void BallObject(string name, Transform parent, float size, Material material)
        {
            var ball = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            ball.transform.SetParent(parent, false);
            ball.transform.localScale = Vector3.one * size;
            ball.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            var renderer = ball.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>무기 끝에서 한 번 번쩍이는 십자 별빛</summary>
        private static ParticleSystem Star(string name, Transform root, float size, Color color)
        {
            ParticleSystem star = Particles(name, root, new Vector2(0.38f, 0.38f), Vector2.zero, new Vector2(size, size), 0f, 0f, 4, Color.white);
            var renderer = star.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            Material material = Additive("Boss_" + name, color);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Base + "UI/Star.png"));
            material.SetFloat("_ZTest", (float)CompareFunction.Always);
            renderer.sharedMaterial = material;
            ParticleSystem.SizeOverLifetimeModule over = star.sizeOverLifetime;
            over.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));
            ParticleSystem.RotationOverLifetimeModule turn = star.rotationOverLifetime;
            turn.enabled = true;
            turn.z = 1.2f;
            return star;
        }

        private static VolumeProfile Profile()
        {
            string path = Base + "Arena/SubwayBoss_Profile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile) return profile;
            Directory.CreateDirectory(Base + "Arena");
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 1f;
            bloom.intensity.value = 0.7f;
            profile.Add<Tonemapping>(true).mode.value = TonemappingMode.ACES;
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.value = 14f;
            color.contrast.value = 10f;
            color.postExposure.value = 0.55f;
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = 0.27f;
            vignette.smoothness.value = 0.5f;
            foreach (VolumeComponent component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            AssetDatabase.SaveAssets();
            return profile;
        }
    }
}
