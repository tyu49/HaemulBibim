using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HaemulBibim.Board;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HaemulBibim.OfficeEscape.EditorTools
{
    /// <summary>
    /// Source~의 배치표를 읽어 상사와 사무실 프리팹, 확인용 씬을 만든다.
    /// 통째로 다시 만들기 때문에 메뉴에 두지 않았다. 손으로 고친 뒤에는 실행하지 않는다.
    /// </summary>
    public static class OfficeEscapeBuilder
    {
        private const string Base = "Assets/_Base/OfficeEscape/";
        private const string OfficePrefab = Base + "Prefabs/Office.prefab";
        private const string BossPrefab = Base + "Prefabs/Boss.prefab";
        private const string PlayerPrefab = Base + "Prefabs/OfficePlayer.prefab";
        private const string AvatarPrefab = "Assets/_Base/BoardPlayer/BoardPlayer.prefab";
        // 폭탄돌리기의 달리기와 치기 동작. 읽기만 한다.
        private const string TagController = "Assets/_Member/Latte_Lover/BombTag/BombTag.controller";
        private const string SurfaceSource = "Assets/_Member/Latte_Lover/BoardIsland/BoardTownKit/BoardTown_Surface.mat";
        private const float BossScale = 1.2f;

        // 부딪히지 않아야 하는 것과 움직여야 하는 것
        private static readonly HashSet<string> NoCollider = new() { "Room", "Window", "ExitDoor", "ExitSign", "Clock", "Clock_Hour", "Clock_Minute", "Rug_Boss", "Mat_Station", "Whiteboard", "ExitButton_Cap", "Laptop", "Papers", "Mug", "Nameplate", "Monitor", "DeskLamp", "Phone", "ExitButton_Base" };
        private static readonly HashSet<string> Moving = new() { "ExitButton_Cap", "Clock_Hour", "Clock_Minute", "Wall_Front" };

        public static void BuildAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Play 중에는 만들 수 없습니다.");
            OfficeEscapeScreenBuilder.ImportIcons();
            BuildBoss();
            BuildOffice();
            BuildPlayer();
            AssetDatabase.SaveAssets();
        }

        // ---------- 상사 ----------
        private static void BuildBoss()
        {
            Texture(Base + "Boss/Boss_Palette.png", true);
            Material skin = Lit(Base + "Boss/Boss_Palette.mat", Base + "Boss/Boss_Palette.png");
            // 그늘에서도 상사가 바닥에 묻히지 않게 제 색으로 살짝 빛난다.
            // 이 플래그가 없으면 URP가 저장할 때 발광을 끈다.
            skin.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            skin.EnableKeyword("_EMISSION");
            skin.SetTexture("_EmissionMap", skin.GetTexture("_BaseMap"));
            skin.SetColor("_EmissionColor", new Color(0.24f, 0.22f, 0.17f));
            string model = Base + "Boss/Boss.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(model);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            Remap(importer, "Boss_Palette", skin);
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = clip.takeName.Substring(clip.takeName.LastIndexOf('|') + 1);
                clip.loopTime = clip.name is "BossCrawl" or "BossCrawlLook";
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            string controllerPath = Base + "Boss/Boss.controller";
            AssetDatabase.DeleteAsset(controllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter(new AnimatorControllerParameter { name = "CrawlRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            AnimatorStateMachine states = controller.layers[0].stateMachine;
            AnimationClip[] all = AssetDatabase.LoadAllAssetsAtPath(model).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToArray();
            foreach (string name in new[] { "BossCrawlLook", "BossCrawl", "BossCrawlAlert", "BossPounce", "BossSpot" })
            {
                AnimatorState state = states.AddState(name);
                state.motion = all.First(c => c.name == name);
                if (name != "BossCrawl") continue;
                state.speedParameter = "CrawlRate";
                state.speedParameterActive = true;
            }

            var boss = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(model));
            boss.name = "Boss";
            boss.transform.localScale = Vector3.one * BossScale;
            Animator animator = boss.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            // 몸에 닿았는지 보는 콜라이더. 길을 막지는 않는다.
            boss.AddComponent<Rigidbody>().isKinematic = true;
            var touch = boss.AddComponent<CapsuleCollider>();
            touch.isTrigger = true;
            touch.center = new Vector3(0f, 0.35f, 0f);
            touch.radius = 0.3f;
            touch.height = 0.7f;
            Set(boss.AddComponent<BossPatrol>(), ("gaze", AddGaze(boss)));
            PrefabUtility.SaveAsPrefabAsset(boss, BossPrefab);
            Object.DestroyImmediate(boss);
        }

        // 머리에 붙은 불빛이 상사가 보는 쪽 바닥을 비춘다. BossPatrol은 이 불빛이 향한 쪽에서 플레이어를 찾는다.
        private static Transform AddGaze(GameObject boss)
        {
            Transform head = boss.GetComponentsInChildren<Transform>().First(t => t.name == "Head");
            var gaze = new GameObject("Gaze", typeof(Light)).GetComponent<Light>();
            gaze.transform.SetParent(head, false);
            gaze.transform.position = boss.transform.TransformPoint(new Vector3(0f, 0.95f, 0.25f));
            gaze.transform.rotation = boss.transform.rotation * Quaternion.Euler(27f, 0f, 0f);
            gaze.type = LightType.Spot;
            gaze.color = new Color(1f, 0.36f, 0.2f);
            gaze.intensity = 10f;
            gaze.range = 5f;
            gaze.spotAngle = 52f;
            gaze.innerSpotAngle = 40f;
            gaze.shadows = LightShadows.Soft;
            return gaze.transform;
        }

        // ---------- 사무실 ----------
        private static void BuildOffice()
        {
            Texture(Base + "Office/Office_Palette.png", true);
            Texture(Base + "Office/Office_Sunset.png", false);
            var materials = new Dictionary<string, Material>
            {
                ["Office_Palette"] = Lit(Base + "Office/Office_Palette.mat", Base + "Office/Office_Palette.png"),
                ["Office_Glow"] = Unlit(Base + "Office/Office_Glow.mat", Base + "Office/Office_Palette.png"),
                ["Office_Sunset"] = Unlit(Base + "Office/Office_Sunset.mat", Base + "Office/Office_Sunset.png"),
            };
            foreach (string file in Directory.GetFiles(Base + "Office/Models", "*.fbx"))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = importer.importCameras = importer.importLights = false;
                foreach (KeyValuePair<string, Material> pair in materials) Remap(importer, pair.Key, pair.Value);
                importer.SaveAndReimport();
            }

            var root = new GameObject("Office");
            try
            {
                Dictionary<string, Transform> groups = new[] { "Room", "Maze", "Stations", "BossDesk", "Props" }.ToDictionary(n => n, n => Child(root.transform, n));
                foreach (string[] c in File.ReadLines(Base + "Source~/layout.tsv").Select(l => l.Split('\t')))
                {
                    var item = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Base}Office/Models/{c[0]}.fbx"), groups[GroupOf(c)]);
                    Vector3 position = new(F(c[1]), F(c[2]), F(c[3]));
                    // FBX 루트에 들어 있는 축 변환을 지우지 않도록 앞에서 곱한다.
                    item.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, F(c[4]), 0f) * item.transform.localRotation);
                    if (!NoCollider.Contains(c[0])) FitCollider(item.AddComponent<BoxCollider>(), c[0]);
                    if (!Moving.Contains(c[0])) GameObjectUtility.SetStaticEditorFlags(item, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                    // 버튼은 어두운 방에서도 눈에 띄게 스스로 빛난다.
                    if (c[0] == "ExitButton_Cap") item.GetComponentInChildren<Renderer>().sharedMaterial = materials["Office_Glow"];
                    // 시계는 6시 1분 전. 앞에서 보아 시계 방향으로 돌린다.
                    if (c[0] == "Clock_Hour") item.transform.localRotation = Quaternion.AngleAxis(-179.5f, Vector3.forward) * item.transform.localRotation;
                    if (c[0] == "Clock_Minute") item.transform.localRotation = Quaternion.AngleAxis(6f, Vector3.forward) * item.transform.localRotation;
                    // 카메라 쪽 벽은 꺼 둔다. 방을 네 벽으로 막을 때 켠다.
                    if (c[0] == "Wall_Front") item.SetActive(false);
                }

                AddRoomColliders(groups["Room"]);
                FillPatrol(root);
                AddButtons(root);
                PrefabUtility.SaveAsPrefabAsset(root, OfficePrefab);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // 화분은 잎이 아니라 화분 크기로 막는다.
        private static void FitCollider(BoxCollider box, string name)
        {
            if (name != "Plant") return;
            box.center = new Vector3(0f, 0.4f, 0f);
            box.size = new Vector3(0.38f, 0.8f, 0.38f);
        }

        private static string GroupOf(string[] c)
        {
            switch (c[0])
            {
                case "Room": case "Window": case "ExitDoor": case "ExitSign": case "Wall_Front": case "Clock": case "Clock_Hour": case "Clock_Minute": return "Room";
                case "Partition": case "Partition_Glass": case "Partition_Boss": case "Post": case "Post_Boss": case "Shelf_Low": case "Planter": case "Cabinet_Row": return "Maze";
                case "Desk_Boss": case "Chair_Boss": case "Rug_Boss": case "Nameplate": case "Monitor": case "DeskLamp": case "Phone": return "BossDesk";
                case "Desk_Station": case "Mat_Station": case "ExitButton_Base": case "ExitButton_Cap": case "Laptop": return "Stations";
                case "Papers": case "Mug": return Mathf.Abs(F(c[1])) < 1f && F(c[3]) < -3f ? "BossDesk" : "Stations";
                default: return "Props";
            }
        }

        private static void AddRoomColliders(Transform room)
        {
            var body = Child(room, "RoomColliders").gameObject;
            void Box(Vector3 center, Vector3 size) { var box = body.AddComponent<BoxCollider>(); box.center = center; box.size = size; }
            Box(new Vector3(0f, -0.1f, 0f), new Vector3(18.4f, 0.2f, 10.9f));
            Box(new Vector3(0f, 1.25f, -5.35f), new Vector3(18.4f, 2.5f, 0.2f));
            Box(new Vector3(0f, 1.25f, 5.35f), new Vector3(18.4f, 2.5f, 0.2f));   // 벽이 안 보여도 앞으로 나가지 못하게 한다
            Box(new Vector3(-9.1f, 1.25f, 0f), new Vector3(0.2f, 2.5f, 10.9f));
            Box(new Vector3(9.1f, 1.25f, 0f), new Vector3(0.2f, 2.5f, 10.9f));
        }

        private static void FillPatrol(GameObject root)
        {
            var map = root.AddComponent<OfficePatrolMap>();
            var nodes = new List<Vector3>();
            var links = new List<List<OfficePatrolMap.Link>>();
            var stations = new List<Transform>();
            Transform parent = Child(root.transform, "StationPoints");
            foreach (string[] c in File.ReadLines(Base + "Source~/patrol.tsv").Select(l => l.Split('\t')))
            {
                if (c[0] == "node")
                {
                    nodes.Add(new Vector3(F(c[2]), F(c[3]), F(c[4])));
                    links.Add(new List<OfficePatrolMap.Link>());
                }
                else if (c[0] == "gate")
                {
                    int a = int.Parse(c[1]), b = int.Parse(c[2]);
                    Vector3 gate = new(F(c[3]), F(c[4]), F(c[5]));
                    links[a].Add(new OfficePatrolMap.Link { to = b, gate = gate });
                    links[b].Add(new OfficePatrolMap.Link { to = a, gate = gate });
                }
                else if (c[0] == "route") map.route = c[1].Split(',').Select(int.Parse).ToArray();
                else if (c[0] == "station")
                {
                    Transform point = Child(parent, "Station_" + (stations.Count + 1));
                    point.SetLocalPositionAndRotation(new Vector3(F(c[1]), F(c[2]), F(c[3])), Quaternion.Euler(0f, F(c[4]), 0f));
                    stations.Add(point);
                }
            }

            map.nodes = nodes.Select((p, i) => new OfficePatrolMap.Node { position = p, links = links[i].ToArray() }).ToArray();
            map.stations = stations.ToArray();
            int Nearest(Vector3 p) => Enumerable.Range(0, nodes.Count).OrderBy(i => (nodes[i] - p).sqrMagnitude).First();
            map.lookStops = stations.Select(s => System.Array.IndexOf(map.route, Nearest(s.localPosition))).Where(i => i > 0).Distinct().OrderBy(i => i).ToArray();
        }

        private static void AddButtons(GameObject root)
        {
            var map = root.GetComponent<OfficePatrolMap>();
            Transform prompts = Child(root.transform, "ButtonPrompts");
            foreach (Transform cap in root.GetComponentsInChildren<Transform>().Where(t => t.name == "ExitButton_Cap").ToArray())
            {
                int station = Enumerable.Range(0, map.stations.Length).OrderBy(i => (map.stations[i].position - cap.position).sqrMagnitude).First();
                SpriteRenderer prompt = Picture("Prompt_" + (station + 1), prompts, "Press", 0.62f);
                prompt.transform.position = cap.position + Vector3.up * 0.8f;
                Set(cap.gameObject.AddComponent<OfficeButton>(), ("map", map), ("station", station), ("prompt", prompt.transform));
            }
        }

        // ---------- 플레이어 ----------
        private static void BuildPlayer()
        {
            var root = new GameObject("OfficePlayer", typeof(Rigidbody), typeof(CapsuleCollider), typeof(OfficePlayer));
            try
            {
                var avatar = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AvatarPrefab), root.transform);
                avatar.GetComponent<Animator>().runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(TagController);
                var body = root.GetComponent<Rigidbody>();
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.Continuous;
                body.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
                var capsule = root.GetComponent<CapsuleCollider>();
                capsule.center = new Vector3(0f, 0.56f, 0f);
                capsule.height = 1.1f;
                capsule.radius = 0.2f;
                AnimationClip down = AssetDatabase.LoadAllAssetsAtPath(Base + "Boss/Boss.fbx").OfType<AnimationClip>().First(c => c.name == "PlayerDown");
                TextMeshPro label = NameLabel(root.transform);
                SpriteRenderer mark = Picture("LocalMark", root.transform, "Ring", 0.95f);
                mark.color = new Color(1f, 0.82f, 0.2f);
                mark.transform.SetLocalPositionAndRotation(new Vector3(0f, 0.03f, 0f), Quaternion.Euler(90f, 0f, 0f));
                Set(root.GetComponent<OfficePlayer>(), ("nameLabel", label), ("localMark", mark.gameObject), ("danceController", AssetDatabase.LoadAssetAtPath<GameObject>(AvatarPrefab).GetComponent<Animator>().runtimeAnimatorController), ("avatar", avatar.GetComponent<BoardPlayerMotion>()), ("downClip", down), ("splash", AddSplash(root.transform)));
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static TextMeshPro NameLabel(Transform parent)
        {
            var label = new GameObject("Name", typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            label.transform.SetParent(parent, false);
            label.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            label.rectTransform.sizeDelta = new Vector2(4f, 1f);
            label.rectTransform.pivot = new Vector2(0.5f, 0.35f);
            label.font = OfficeEscapeScreenBuilder.Font;
            label.fontSharedMaterial = OfficeEscapeScreenBuilder.OutlinedText;
            label.fontSize = 3f;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        // 가로와 세로가 size인 그림
        private static SpriteRenderer Picture(string name, Transform parent, string sprite, float size)
        {
            var picture = new GameObject(name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            picture.transform.SetParent(parent, false);
            picture.sprite = OfficeEscapeScreenBuilder.Icon(sprite);
            picture.transform.localScale = Vector3.one * (size / picture.sprite.bounds.size.x);
            return picture;
        }

        // 물감 방울처럼 튀어 바닥에 떨어지는 파티클. 색과 개수는 OfficePlayer가 정한다.
        private static ParticleSystem AddSplash(Transform parent)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Base + "Boss/Splash.mat");
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Particles/Simple Lit"));
                AssetDatabase.CreateAsset(material, Base + "Boss/Splash.mat");
            }
            var splash = new GameObject("Splash", typeof(ParticleSystem)).GetComponent<ParticleSystem>();
            splash.transform.SetParent(parent, false);
            splash.transform.SetLocalPositionAndRotation(new Vector3(0f, 0.25f, 0f), Quaternion.Euler(-90f, 0f, 0f));
            ParticleSystem.MainModule main = splash.main;
            main.playOnAwake = main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.115f);
            main.gravityModifier = 1.6f;
            main.maxParticles = 300;
            ParticleSystem.EmissionModule emission = splash.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = splash.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 42f;
            shape.radius = 0.2f;
            ParticleSystem.SizeOverLifetimeModule size = splash.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 0.85f), new Keyframe(1f, 0f)));
            ParticleSystem.CollisionModule collision = splash.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.dampen = 0.55f;
            collision.bounce = 0.3f;
            collision.radiusScale = 0.5f;
            var renderer = splash.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return splash;
        }

        // ---------- 확인용 씬 ----------
        /// <summary>확인용 씬을 새로 만들어 덮어쓴다. 다른 열린 씬은 건드리지 않는다.</summary>
        public static void BuildScene()
        {
            string path = Base + "OfficeEscape.unity";
            Scene previous = SceneManager.GetActiveScene();
            if (previous.path == path) throw new System.InvalidOperationException("다른 씬을 연 뒤에 실행합니다.");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                var office = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(OfficePrefab), scene);
                var boss = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab), scene);
                var map = office.GetComponent<OfficePatrolMap>();
                boss.transform.position = map.nodes[map.route[0]].position;
                Set(boss.GetComponent<BossPatrol>(), ("map", map));

                var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
                camera.transform.position = new Vector3(0f, 14.3f, 14.9f);
                camera.transform.LookAt(new Vector3(0f, 0f, 0.25f));
                camera.fieldOfView = 31.4f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.23f, 0.21f, 0.33f);

                Sun("Key Light", new Vector3(-0.62f, -0.62f, 0.48f), new Color(1f, 0.66f, 0.38f), 1.35f, LightShadows.Soft);
                Sun("Fill Light", new Vector3(0.35f, -0.6f, -0.72f), new Color(0.74f, 0.74f, 1f), 0.6f, LightShadows.None);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.36f, 0.35f, 0.52f);
                RenderSettings.skybox = null;
                OfficeEscapeScreenBuilder.Build(camera, map, boss.GetComponent<BossPatrol>(), AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<OfficePlayer>());
                EditorSceneManager.SaveScene(scene, path);
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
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

        // ---------- 도구 ----------
        private static void Set(Component target, params (string name, object value)[] fields)
        {
            var serialized = new SerializedObject(target);
            foreach ((string name, object value) in fields)
            {
                SerializedProperty property = serialized.FindProperty(name);
                if (value is int number) property.intValue = number;
                else property.objectReferenceValue = (Object)value;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static void Remap(ModelImporter importer, string name, Material material) =>
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);

        private static void Texture(string path, bool palette)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.mipmapEnabled = !palette;
            importer.filterMode = palette ? FilterMode.Point : FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = palette ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        // 보드 건물과 같은 재질 설정에 색표만 바꿔 끼운다.
        private static Material Lit(string path, string texture)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Material>(SurfaceSource));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texture));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Unlit(string path, string texture)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texture));
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
