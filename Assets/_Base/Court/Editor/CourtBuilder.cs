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

namespace HaemulBibim.Court.EditorTools
{
    /// <summary>
    /// Source~에서 내보낸 모델과 소리로 Court.unity와 입장 창을 통째로 만든다.
    /// 다시 만들면 손으로 고친 내용이 사라지므로 메뉴에 두지 않았다.
    /// </summary>
    public static class CourtBuilder
    {
        private const string Base = "Assets/_Base/Court/";
        public const string ScenePath = Base + "Court.unity";
        private const string EntryPath = Base + "CourtEntry.prefab", LawsuitPath = Base + "Event_Court_Lawsuit.asset";
        private const string Race = "Assets/_Base/HorseRace/", Walk = "Assets/_Base/HealthWalk/", Stage = "Assets/_Base/ColorMemory/Models/", Items = "Assets/_Base/Items/";
        private const string Avatar = "Assets/_Base/BoardPlayer/BoardPlayer.prefab", SigmaFace = "Assets/_Base/Emote/SigmaFace.prefab";
        private const string SurfaceSource = "Assets/_Member/Latte_Lover/BoardIsland/BoardTownKit/BoardTown_Surface.mat";
        private const string TeamLawsuit = "Assets/_Member/KHG/05.SO/BoardEventData/Event_Special_Lawsuit.asset";
        private const float SansHeight = 1.7f, JudgeFloor = 0.78f, BenchZ = 2.7f;
        private static readonly Color Ink = new(0.13f, 0.12f, 0.2f), Yellow = new(1f, 0.82f, 0.2f), Paper = new(0.96f, 0.93f, 0.87f);
        private static readonly Vector2 Middle = new(0.5f, 0.5f), Bottom = new(0.5f, 0f), Top = new(0.5f, 1f);

        private static TMP_FontAsset font;

        public static void ImportAssets()
        {
            CheckNotPlaying();
            var texture = (TextureImporter)AssetImporter.GetAtPath(Base + "Models/Court_Palette.png");
            texture.mipmapEnabled = false;
            texture.filterMode = FilterMode.Point;
            texture.textureCompression = TextureImporterCompression.Uncompressed;
            texture.SaveAndReimport();
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(Base + "Models/Court_Palette.png");
            Material surface = Mat("Court_Palette", () => new Material(AssetDatabase.LoadAssetAtPath<Material>(SurfaceSource)));
            surface.SetTexture("_BaseMap", map);
            Material glow = Mat("Court_Glow", () => new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            glow.SetTexture("_BaseMap", map);
            glow.SetColor("_BaseColor", new Color(1.6f, 1.6f, 1.6f));
            Mat("Sparks", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
            // 안팎 어디서 봐도 새까만 구
            Material shell = Mat("Domain_Shell", () => new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            shell.SetColor("_BaseColor", new Color(0.012f, 0f, 0.006f));
            shell.SetFloat("_Cull", (float)CullMode.Off);
            foreach (string path in Directory.GetFiles(Base + "Models", "*.fbx"))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = importer.importCameras = importer.importLights = false;
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Court_Palette"), surface);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Court_Glow"), glow);
                importer.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>팀원의 소송 카드를 복제해 설명만 바꾼다. 원본은 고치지 않는다.</summary>
        public static void CopyLawsuit()
        {
            CheckNotPlaying();
            if (AssetDatabase.LoadAssetAtPath<BoardEventSO>(LawsuitPath) == null) AssetDatabase.CopyAsset(TeamLawsuit, LawsuitPath);
            var copy = new SerializedObject(AssetDatabase.LoadAssetAtPath<BoardEventSO>(LawsuitPath));
            copy.FindProperty("description").stringValue = "더 비싼 변호사가 이긴다. 아마도.";
            copy.ApplyModifiedPropertiesWithoutUndo();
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
            // ---------- 법정 ----------
            Transform court = new GameObject("Courtroom").transform;
            Prop(Base + "Models/Room.fbx", court, Vector3.zero);
            Prop(Base + "Models/Bench.fbx", court, new Vector3(0f, 0f, BenchZ));
            Prop(Base + "Models/Chair.fbx", court, new Vector3(0f, JudgeFloor, BenchZ + 0.92f));
            Prop(Base + "Models/Block.fbx", court, new Vector3(-0.3f, 1.315f, BenchZ - 0.04f));
            Transform judgeBlock = Point("JudgeBlock", court, new Vector3(-0.3f, 1.38f, BenchZ - 0.04f));
            CourtActor judge = Actor("Judge", court, new Vector3(0f, JudgeFloor, BenchZ + 0.38f), 180f);
            Transform beard = Prop(Base + "Models/Beard.fbx", Bone(judge, "Head"), Vector3.zero);
            beard.SetPositionAndRotation(Bone(judge, "Head").position, judge.transform.rotation);
            beard.localScale = Vector3.one / beard.parent.lossyScale.x;

            var parties = new CourtActor[2];
            var lawyers = new CourtLawyer[2];
            var podiumBlocks = new Transform[2];
            Transform people = new GameObject("Parties").transform;
            for (int seat = 0; seat < 2; seat++)
            {
                float side = seat == 0 ? -1f : 1f, yaw = side * -150f;
                Transform place = Point(seat == 0 ? "Side_Left" : "Side_Right", court, new Vector3(side * 1.5f, 0f, 0.55f));
                place.localRotation = Quaternion.Euler(0f, yaw + 360f, 0f);
                Prop(Base + "Models/Podium.fbx", place, new Vector3(0f, 0f, 0.42f)).localRotation = Quaternion.Euler(0f, 180f, 0f);
                Prop(Base + "Models/Block.fbx", place, new Vector3(0.22f, 0.53f, 0.42f));
                podiumBlocks[seat] = Point("Block_Top", place, new Vector3(0.22f, 0.595f, 0.42f));
                lawyers[seat] = Lawyer(place, new Vector3(side * -0.95f, 0f, 0.05f));
                // 당사자는 영역전개 중에도 보여야 하므로 법정 밖에 둔다.
                parties[seat] = Actor(seat == 0 ? "Plaintiff" : "Defendant", people, place.position, place.eulerAngles.y);
            }

            var audience = new CourtActor[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Transform box = Point("Audience_" + (i + 1), court, new Vector3(side * 3.55f, 0f, 1.9f));
                box.localRotation = Quaternion.Euler(0f, side * -140f, 0f);
                Prop(Base + "Models/JuryBox.fbx", box, Vector3.zero).localRotation = Quaternion.Euler(0f, 180f, 0f);
                audience[i] = Actor("Seat", box, new Vector3(0f, 0.2f, 0f), 0f);
            }

            Transform props = new GameObject("Props").transform;
            Transform gavel = Prop(Base + "Models/Gavel.fbx", props, judgeBlock.position);
            Transform crown = Prop("Assets/_Base/ArmWrestle/Models/Crown.fbx", props, Vector3.zero);

            // ---------- 영역전개 ----------
            Transform domain = new GameObject("Domain").transform;
            Prop(Base + "Models/DomainFloor.fbx", domain, Vector3.zero);
            (float x, float z, float scale)[] places = { (0f, 4.6f, 1.25f), (-2.5f, 3.9f, 1.1f), (2.5f, 3.9f, 1.1f), (-4.4f, 2.1f, 1f), (4.4f, 2.1f, 1f), (-7f, 5.5f, 1.3f), (7f, 5.5f, 1.3f) };
            var guillotines = new Transform[places.Length];
            var blades = new Transform[places.Length];
            for (int i = 0; i < places.Length; i++)
            {
                Transform stand = Point("Guillotine_" + (i + 1), domain, new Vector3(places[i].x, 0f, places[i].z));
                stand.localRotation = Quaternion.Euler(0f, places[i].x * 9f, 0f);
                stand.localScale = Vector3.one * places[i].scale;
                Prop(Base + "Models/Guillotine.fbx", stand, Vector3.zero);
                blades[i] = Prop(Base + "Models/Blade.fbx", stand, new Vector3(0f, 3.3f, 0f));
                guillotines[i] = stand;
            }
            Light Rim(string name, Vector3 from, Color color, float power)
            {
                Light rim = Lamp(domain, name, LightType.Spot, color, power);
                rim.transform.SetPositionAndRotation(from, Quaternion.LookRotation(Vector3.up * 0.8f - from));
                rim.range = 12f;
                rim.spotAngle = 75f;
                return rim;
            }
            Rim("Rim_Left", new Vector3(-4f, 2.4f, 3f), new Color(1f, 0.08f, 0.1f), 55f);
            Rim("Rim_Right", new Vector3(4f, 2.4f, 3f), new Color(1f, 0.08f, 0.1f), 55f);
            Rim("Front", new Vector3(0f, 4.2f, -4f), new Color(1f, 0.86f, 0.84f), 26f);
            Transform shell = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
            shell.name = "Domain_Shell";
            Object.DestroyImmediate(shell.GetComponent<Collider>());
            shell.SetParent(props, false);
            var shellRenderer = shell.GetComponent<MeshRenderer>();
            shellRenderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Base + "Models/Domain_Shell.mat");
            shellRenderer.shadowCastingMode = ShadowCastingMode.Off;
            Transform sans = Sans(props);
            Light sansLight = Lamp(props, "SansLight", LightType.Point, new Color(0.25f, 0.7f, 1f), 14f);
            sansLight.range = 4f;
            sansLight.gameObject.SetActive(false);

            // ---------- 카메라와 조명 ----------
            var camera = new GameObject("Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            camera.transform.position = new Vector3(0f, 1.95f, -4.3f);
            camera.transform.LookAt(new Vector3(0f, 1.05f, 1.2f));
            camera.fieldOfView = 46f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 60f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.08f, 0.07f);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            new GameObject("Volume", typeof(Volume)).GetComponent<Volume>().sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Stage + "ColorMemory_Profile.asset");
            (Light key, Light[] partyLights) = BuildLights(court, props);

            // ---------- 소리 ----------
            Transform audio = new GameObject("Audio").transform;
            AudioSource music = Source(audio, "Music", Clip("Tension"), 0.5f), effects = Source(audio, "Effects", null, 1f);
            var channel = AssetDatabase.LoadAssetAtPath<Object>(Race + "Data/SoundEventChannel.asset");
            var introSound = new GameObject("IntroSound", typeof(AudioSource), typeof(SoundManager));
            introSound.transform.SetParent(audio, false);
            Set(introSound.GetComponent<SoundManager>(), ("_soundChannel", channel));

            CourtHud hud = BuildHud();
            HorseRaceIntro intro = BuildIntro(channel);
            var game = new GameObject("CourtGame", typeof(CourtGame)).GetComponent<CourtGame>();
            AudioClip RaceClip(string search) => AssetDatabase.FindAssets(search + " t:AudioClip", new[] { Race + "Audio" }).Select(id => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(id))).First();
            Set(game, ("view", camera), ("parties", parties), ("lawyers", lawyers), ("audience", audience), ("judge", judge), ("beard", beard), ("gavel", gavel),
                ("judgeBlock", judgeBlock), ("podiumBlocks", podiumBlocks), ("courtroom", court.gameObject), ("key", key), ("partyLights", partyLights), ("crown", crown),
                ("sparks", Sparks(props)), ("intro", intro), ("hud", hud), ("music", music), ("effects", effects),
                ("tensionMusic", Clip("Tension")), ("victoryMusic", RaceClip("GANGNAM")), ("domainMusic", RaceClip("MEGALOVANIA")),
                ("gavelSound", Clip("Gavel")), ("gavelFastSound", Clip("GavelFast")), ("gavelFinalSound", Clip("GavelFinal")), ("tickSound", Clip("Tick")), ("coinSound", Clip("Coin")),
                ("hireSound", Clip("Hire")), ("drumrollSound", Clip("Drumroll")), ("scratchSound", Clip("Scratch")), ("domainSound", Clip("Domain")), ("bladeSound", Clip("Blade")),
                ("throwSound", Clip("Throw")), ("impactSound", Clip("Impact")), ("shatterSound", Clip("Shatter")), ("sansVoice", RaceClip("Sans_Voice")), ("cheerSound", RaceClip("Children")),
                ("domain", domain.gameObject), ("shell", shell), ("guillotines", guillotines), ("blades", blades), ("sans", sans), ("sansLight", sansLight));
            var values = new SerializedObject(game);
            values.FindProperty("sansHeight").floatValue = SansHeight;
            values.ApplyModifiedPropertiesWithoutUndo();
        }

        private static CourtActor Actor(string name, Transform parent, Vector3 position, float yaw)
        {
            Transform seat = Point(name, parent, position);
            seat.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var avatar = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Avatar), seat);
            avatar.GetComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (SkinnedMeshRenderer skin in avatar.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.updateWhenOffscreen = true;
            var script = seat.gameObject.AddComponent<CourtActor>();
            Set(script, ("avatar", avatar.GetComponent<BoardPlayerMotion>()), ("sigmaFace", AssetDatabase.LoadAssetAtPath<GameObject>(SigmaFace)));
            return script;
        }

        private static Transform Bone(CourtActor actor, string name) =>
            actor.transform.GetComponentsInChildren<Transform>(true).First(bone => bone.name == name);

        private static CourtLawyer Lawyer(Transform place, Vector3 position)
        {
            CourtActor actor = Actor("Lawyer", place, position, 0f);
            Transform chest = Bone(actor, "Chest"), hand = Bone(actor, "Hand.L");
            // 넥타이는 가슴 앞에, 가방은 왼손 아래에 붙인다. 위치는 서 있는 자세에서 잰 값이다.
            GameObject Attach(string model, Transform bone, Vector3 world)
            {
                Transform part = Prop($"{Base}Models/{model}.fbx", bone, Vector3.zero);
                part.SetPositionAndRotation(world, actor.transform.rotation);
                part.localScale = Vector3.one / bone.lossyScale.x;
                return part.gameObject;
            }
            GameObject Tie(string model) => Attach(model, chest, actor.transform.TransformPoint(new Vector3(0f, 0.665f, 0.135f)));
            GameObject Case(string model) => Attach(model, hand, hand.position + Vector3.down * 0.03f);
            var lawyer = actor.gameObject.AddComponent<CourtLawyer>();
            Set(lawyer, ("actor", actor));
            Fill(lawyer, "ties", null, Tie("Tie_Blue"), Tie("Tie_Red"), Tie("Tie_Gold"));
            Fill(lawyer, "cases", null, Case("Case_Brown"), Case("Case_Brown"), Case("Case_Gold"));
            return lawyer;
        }

        /// <summary>경마장의 샌즈를 발이 원점에 오고 키가 SansHeight가 되게 감싼다. 앞은 +Z다.</summary>
        private static Transform Sans(Transform parent)
        {
            Transform root = Point("Sans", parent, Vector3.zero);
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Race + "Prefabs/Sans Rig.prefab"), root);
            rig.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            var animator = rig.GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
            skin.updateWhenOffscreen = true;
            rig.transform.localScale *= SansHeight / Mathf.Max(0.01f, skin.bounds.size.y);
            Bounds bounds = skin.bounds;
            rig.transform.position += root.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            return root;
        }

        private static (Light, Light[]) BuildLights(Transform court, Transform props)
        {
            Transform root = new GameObject("Lights").transform;
            Light key = Lamp(root, "Key", LightType.Directional, new Color(1f, 0.93f, 0.82f), 1.05f);
            key.transform.rotation = Quaternion.Euler(48f, 32f, 0f);
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.6f;
            RenderSettings.sun = key;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.5f, 0.52f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.39f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.22f, 0.2f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.22f, 0.14f, 0.11f);
            RenderSettings.fogStartDistance = 9f;
            RenderSettings.fogEndDistance = 30f;
            Light Spot(Transform parent, string name, Vector3 from, Vector3 aim, Color color, float power, float angle)
            {
                Light spot = Lamp(parent, name, LightType.Spot, color, power);
                spot.transform.SetPositionAndRotation(from, Quaternion.LookRotation(aim - from));
                spot.range = 9f;
                spot.spotAngle = angle;
                spot.innerSpotAngle = angle * 0.6f;
                return spot;
            }
            Spot(court, "Spot_Judge", new Vector3(0f, 4.4f, 0.6f), new Vector3(0f, 1.5f, BenchZ + 0.3f), new Color(1f, 0.92f, 0.78f), 16f, 42f);
            Spot(court, "Emblem", new Vector3(0f, 1.9f, 3.6f), new Vector3(0f, 3.4f, 4.6f), new Color(1f, 0.75f, 0.4f), 7f, 90f);
            Light[] parties = new[] { -1f, 1f }.Select(side => Spot(props, side < 0f ? "Spot_Left" : "Spot_Right",
                new Vector3(side * 1.5f, 4.6f, -0.9f), new Vector3(side * 1.5f, 0.6f, 0.55f), new Color(1f, 0.95f, 0.82f), 70f, 34f)).ToArray();
            return (key, parties);
        }

        private static ParticleSystem Sparks(Transform parent)
        {
            var system = new GameObject("Sparks", typeof(ParticleSystem)).GetComponent<ParticleSystem>();
            system.transform.SetParent(parent, false);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.045f);
            main.gravityModifier = 0.8f;
            main.maxParticles = 600;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.05f;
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

        private static CourtHud BuildHud()
        {
            Transform root = Canvas("CourtCanvas", 10);
            root.gameObject.AddComponent<GraphicRaycaster>();
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Image danger = Picture("Danger", root, WalkIcon("Vignette"), Middle, Vector2.zero, Vector2.zero, new Color(0.95f, 0.02f, 0.06f, 0.5f));
            Stretch(danger.rectTransform);

            var bars = new RectTransform[2];
            for (int i = 0; i < 2; i++)
            {
                bars[i] = Picture(i == 0 ? "Bar_Top" : "Bar_Bottom", root, null, i == 0 ? Top : Bottom, Vector2.zero, new Vector2(0f, 96f), Color.black).rectTransform;
                bars[i].anchorMin = new Vector2(0f, 1 - i);
                bars[i].anchorMax = new Vector2(1f, 1 - i);
                bars[i].pivot = new Vector2(0.5f, 1 - i);
            }

            // 양측의 이름표. 아래에 낸 돈이 나온다.
            RectTransform top = Rect("Top", root, Top, new Vector2(0f, -92f), new Vector2(1700f, 150f));
            var plates = new Image[2];
            var names = new TextMeshProUGUI[2];
            var fees = new TextMeshProUGUI[2];
            var checks = new RectTransform[2];
            var thinking = new RectTransform[2];
            var deltas = new TextMeshProUGUI[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                plates[i] = Pill("Plate_" + i, top, new Vector2(side * 560f, 0f), new Vector2(480f, 84f), Color.gray);
                names[i] = Text("Name", plates[i].transform, Vector2.zero, 46f);
                names[i].rectTransform.sizeDelta = new Vector2(440f, 70f);
                names[i].enableAutoSizing = true;
                names[i].fontSizeMin = 20f;
                names[i].fontSizeMax = 46f;
                fees[i] = Text("Fee", top, new Vector2(side * 560f, -92f), 84f);
                fees[i].color = Yellow;
                checks[i] = Picture("Check", top, ItemIcon("Check"), Middle, new Vector2(side * 560f, -98f), Vector2.one * 92f).rectTransform;
                thinking[i] = Picture("Thinking", top, ItemIcon("Clock"), Middle, new Vector2(side * 560f, -98f), Vector2.one * 74f).rectTransform;
                deltas[i] = Text("Delta_" + i, root, new Vector2(side * 640f, 400f), 130f);
                deltas[i].rectTransform.sizeDelta = new Vector2(620f, 180f);
            }
            TextMeshProUGUI timer = Text("Timer", top, new Vector2(0f, 0f), 92f);

            // 변호사비를 정하는 창
            RectTransform hire = Rect("Hire", root, Middle, Vector2.zero, Vector2.zero);
            Stretch(hire);
            CanvasGroup hireGroup = hire.gameObject.AddComponent<CanvasGroup>();
            Image card = Pill("Card", hire, Vector2.zero, new Vector2(1240f, 250f), new Color(Ink.r, Ink.g, Ink.b, 0.94f));
            card.rectTransform.anchorMin = card.rectTransform.anchorMax = Bottom;
            card.rectTransform.anchoredPosition = new Vector2(0f, 165f);
            Picture("Cash", card.transform, ItemIcon("Bank"), Middle, new Vector2(-250f, 62f), Vector2.one * 88f);
            TextMeshProUGUI fee = Text("Fee", card.transform, new Vector2(0f, 62f), 96f);
            fee.color = Yellow;
            Picture("Wallet", card.transform, ItemIcon("Bag"), Middle, new Vector2(238f, 62f), Vector2.one * 62f);
            TextMeshProUGUI money = Text("Money", card.transform, new Vector2(360f, 62f), 46f);
            money.rectTransform.sizeDelta = new Vector2(190f, 70f);
            float[] stepX = { -535f, -425f, 235f, 345f };
            var steps = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                bool big = i is 0 or 3;
                Image button = Pill("Step_" + i, card.transform, new Vector2(stepX[i], -58f), new Vector2(big ? 104f : 88f, big ? 104f : 88f), Paper);
                button.raycastTarget = true;
                Sprite icon = ItemIcon(i < 2 ? "Minus" : "Plus");
                // 큰 단추는 표시가 둘이다.
                if (!big) Picture("Icon", button.transform, icon, Middle, Vector2.zero, Vector2.one * 54f);
                else for (int k = -1; k <= 1; k += 2) Picture("Icon", button.transform, icon, Middle, new Vector2(k * 19f, 0f), Vector2.one * 42f);
                steps[i] = MakeButton(button);
            }
            Slider slider = BuildSlider(card.transform, new Vector2(-95f, -58f), new Vector2(480f, 34f));
            Image ok = Pill("Confirm", card.transform, new Vector2(500f, -20f), new Vector2(170f, 170f), new Color(0.32f, 0.78f, 0.4f));
            ok.raycastTarget = true;
            Picture("Icon", ok.transform, ItemIcon("Check"), Middle, Vector2.zero, Vector2.one * 112f);

            TextMeshProUGUI title = Text("DomainTitle", root, new Vector2(0f, 20f), 340f);
            title.rectTransform.sizeDelta = new Vector2(1900f, 460f);
            title.text = "영역전개";
            title.color = new Color(1f, 0.12f, 0.14f);
            Image retry = Picture("Retry", root, WalkIcon("KeySpace"), Bottom, new Vector2(0f, 90f), Vector2.one * 210f);
            Picture("Icon", retry.transform, WalkIcon("Again"), Middle, Vector2.zero, Vector2.one * 60f);
            Image flash = Picture("Flash", root, null, Middle, Vector2.zero, Vector2.zero, new Color(1f, 0.98f, 0.92f));
            Stretch(flash.rectTransform);

            var hud = root.gameObject.AddComponent<CourtHud>();
            Set(hud, ("hire", hireGroup), ("hireCard", card.rectTransform), ("feeLabel", fee), ("moneyLabel", money), ("slider", slider), ("steps", steps), ("confirm", MakeButton(ok)), ("timer", timer),
                ("top", Group(top)), ("plates", plates), ("names", names), ("fees", fees), ("checks", checks), ("thinking", thinking), ("bars", bars), ("deltas", deltas),
                ("domainTitle", title), ("danger", Group(danger)), ("flash", Group(flash)), ("retry", retry.gameObject));
            return hud;
        }

        private static Button MakeButton(Image image)
        {
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

        private static Slider BuildSlider(Transform parent, Vector2 position, Vector2 size)
        {
            RectTransform root = Rect("Slider", parent, Middle, position, size);
            Image back = Pill("Back", root, Vector2.zero, size, new Color(0.3f, 0.29f, 0.42f));
            Stretch(back.rectTransform);
            back.raycastTarget = true;
            RectTransform area = Rect("FillArea", root, Middle, Vector2.zero, Vector2.zero);
            Stretch(area);
            Image fill = Pill("Fill", area, Vector2.zero, Vector2.zero, Yellow);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            RectTransform handleArea = Rect("HandleArea", root, Middle, Vector2.zero, Vector2.zero);
            Stretch(handleArea);
            Image handle = Picture("Handle", handleArea, ItemIcon("Circle"), Middle, Vector2.zero, new Vector2(66f, 32f), Color.white);
            handle.raycastTarget = true;
            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.wholeNumbers = true;
            slider.maxValue = 100f;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            return slider;
        }

        private static HorseRaceIntro BuildIntro(Object channel)
        {
            Transform canvas = Canvas("Intro", 20);
            RectTransform tiles = Rect("Tiles", canvas, Middle, Vector2.zero, Vector2.zero);
            Stretch(tiles);
            TextMeshProUGUI text = Text("Title", canvas, new Vector2(0f, 60f), 230f);
            text.text = "재판!";
            text.color = Yellow;
            var intro = canvas.gameObject.AddComponent<HorseRaceIntro>();
            Set(intro, ("tileRoot", tiles), ("title", text.rectTransform), ("titleGroup", Group(text)), ("soundChannel", channel), ("hitSound", AssetDatabase.LoadAssetAtPath<Object>(Race + "Data/Intro_Hit.asset")),
                ("riseSound", AssetDatabase.LoadAssetAtPath<Object>(Race + "Data/Intro_Rise.asset")), ("titleSound", AssetDatabase.LoadAssetAtPath<Object>(Race + "Data/Intro_Title.asset")));
            var serialized = new SerializedObject(intro);
            serialized.FindProperty("returnPosition").vector3Value = new Vector3(1.6f, 2.9f, -3.2f);
            serialized.FindProperty("returnLookAt").vector3Value = new Vector3(0f, 1.2f, 2f);
            SerializedProperty shots = serialized.FindProperty("shots");
            Shot(shots, "고소한 사람", new Vector3(-0.35f, 0.85f, -1.35f), new Vector3(-1.02f, 0.84f, 0.75f), new Vector3(-0.15f, 0f, 0.1f), -5f, 32f, 1.05f, new RectInt(0, 0, 8, 9));
            Shot(shots, "고소당한 사람", new Vector3(0.35f, 0.85f, -1.35f), new Vector3(1.02f, 0.84f, 0.75f), new Vector3(0.15f, 0f, 0.1f), 5f, 32f, 1.05f, new RectInt(8, 0, 8, 9));
            Shot(shots, "판사", new Vector3(0.45f, 1.52f, 0.95f), new Vector3(0f, 1.62f, BenchZ + 0.3f), new Vector3(-0.12f, 0.03f, 0.35f), 0f, 36f, 1.5f, new RectInt(4, 2, 8, 5), new RectInt(0, 1, 16, 7));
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

        // ---------- 보드 연결 ----------

        /// <summary>건강걷기의 입장 팝업을 본떠 상대의 얼굴을 고르는 창을 만든다. 그림은 미리 UI/Entry.png에 저장해 둔다.</summary>
        public static void BuildEntry()
        {
            CheckNotPlaying();
            LoadFont();
            // 이미 있으면 덮어써서 보드 씬의 연결(guid)을 지킨다.
            GameObject root = PrefabUtility.LoadPrefabContents(Walk + "HealthWalkEntry.prefab");
            GameObject itemsUi = PrefabUtility.LoadPrefabContents(Items + "ItemsUI.prefab");
            try
            {
                var old = root.GetComponent<HealthWalkEntryPanel>();
                var source = new SerializedObject(old);
                Object Old(string field) => source.FindProperty(field).objectReferenceValue;
                var panel = root.AddComponent<CourtEntryPanel>();
                Transform paper = root.transform.Find("Popup/Card/Paper");
                paper.Find("Art").GetComponent<RawImage>().texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Base + "UI/Entry.png");
                paper.Find("Question").GetComponent<TextMeshProUGUI>().text = "법원";
                var rule = paper.Find("Stakes").GetComponent<TextMeshProUGUI>();
                rule.gameObject.SetActive(true);
                // 얼굴 밑의 이름과 겹치지 않게 시간은 X 단추 밑으로 옮긴다.
                var clock = (RectTransform)((TextMeshProUGUI)Old("cardTimer")).transform;
                clock.anchoredPosition = new Vector2(320f, -832f);
                clock.sizeDelta = new Vector2(150f, 50f);

                // 들어가기 단추 자리에 고소할 상대의 얼굴을 놓는다.
                var enter = (Button)Old("enterButton");
                Transform holder = enter.transform.parent;
                Object.DestroyImmediate(enter.gameObject);
                RectTransform row = Rect("Faces", holder, Top, new Vector2(-150f, -735f), new Vector2(560f, 170f));
                var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                layout.spacing = 26f;
                layout.childAlignment = TextAnchor.MiddleCenter;
                layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = layout.childForceExpandHeight = false;
                PlayerFace template = itemsUi.GetComponentsInChildren<PlayerFace>(true).First(face => face.button != null);
                var faces = new Object[3];
                for (int i = 0; i < 3; i++)
                {
                    PlayerFace face = Object.Instantiate(template, row, false);
                    face.name = "Face_" + (i + 1);
                    float size = ((RectTransform)face.transform).sizeDelta.x;
                    // 배치가 원래 크기로 되므로 크기는 LayoutElement 대신 배율과 간격으로 맞춘다.
                    face.transform.localScale = Vector3.one * (160f / size);
                    layout.spacing = 176f - size;
                    faces[i] = face;
                }
                var pass = (Button)Old("passButton");
                var passRect = (RectTransform)pass.transform;
                passRect.sizeDelta = new Vector2(150f, 130f);
                passRect.anchoredPosition = new Vector2(320f, -735f);
                foreach (TextMeshProUGUI label in pass.GetComponentsInChildren<TextMeshProUGUI>()) Object.DestroyImmediate(label.gameObject);
                Picture("Icon", pass.transform, ItemIcon("Close"), Middle, Vector2.zero, Vector2.one * 82f);

                Set(panel, ("dim", Old("dim")), ("card", Old("card")), ("cardTimer", Old("cardTimer")), ("rule", rule), ("faces", faces), ("passButton", pass),
                    ("waiting", Old("waiting")), ("waitingLabel", Old("waitingLabel")), ("cover", Old("cover")));
                Object.DestroyImmediate(old);
                root.name = "CourtEntry";
                PrefabUtility.SaveAsPrefabAsset(root, EntryPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(itemsUi);
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>열려 있는 보드 씬에 BoardCourt를 더하고 Court 씬을 빌드 목록에 넣는다. 보드 씬은 저장하지 않는다.</summary>
        public static void ConnectBoard()
        {
            CheckNotPlaying();
            var race = Object.FindAnyObjectByType<BoardHorseRace>(FindObjectsInactive.Include);
            var items = Object.FindAnyObjectByType<BoardItems>(FindObjectsInactive.Include);
            if (race == null || items == null) throw new InvalidOperationException("Test_BoardMap을 연 뒤에 실행합니다.");
            if (Object.FindAnyObjectByType<BoardCourt>(FindObjectsInactive.Include) != null) throw new InvalidOperationException("이미 연결되어 있습니다.");

            var bridge = new GameObject("BoardCourt", typeof(Unity.Netcode.NetworkObject), typeof(BoardCourt));
            SceneManager.MoveGameObjectToScene(bridge, race.gameObject.scene);
            var entry = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(EntryPath), bridge.transform);
            var source = new SerializedObject(race);
            SerializedProperty paused = source.FindProperty("pausedOnBoard");
            Set(bridge.GetComponent<BoardCourt>(), ("board", source.FindProperty("board").objectReferenceValue), ("status", source.FindProperty("status").objectReferenceValue), ("items", items),
                ("panel", entry.GetComponent<CourtEntryPanel>()), ("lawsuit", AssetDatabase.LoadAssetAtPath<BoardEventSO>(LawsuitPath)),
                ("pausedOnBoard", Enumerable.Range(0, paused.arraySize).Select(i => paused.GetArrayElementAtIndex(i).objectReferenceValue).ToArray()));
            EditorSceneManager.MarkSceneDirty(bridge.scene);

            if (EditorBuildSettings.scenes.All(scene => scene.path != ScenePath))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(ScenePath, true)).ToArray();
        }

        // ---------- 부품 ----------

        private static void LoadFont() =>
            font = AssetDatabase.FindAssets("Recipekorea t:TMP_FontAsset", new[] { Race + "Fonts" }).Select(id => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(id))).First();

        private static Sprite ItemIcon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Items}UI/{name}.png");
        private static Material OutlinedText() => AssetDatabase.LoadAssetAtPath<Material>(Walk + "UI/Text_Outline.mat");
        private static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Base}Audio/{name}.wav");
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
            // 낮은 것은 알약, 큰 것은 모서리만 둥글게.
            image.pixelsPerUnitMultiplier = image.sprite.border.x * 100f / image.sprite.pixelsPerUnit / Mathf.Min(size.y * 0.5f, 28f);
            return image;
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

        private static void Fill(Component target, string field, params GameObject[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty list = serialized.FindProperty(field);
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
