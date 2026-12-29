using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HaemulBibim.ColorMemory.EditorTools
{
    /// <summary>
    /// Source~/build_stage.py가 내보낸 모델로 ColorMemory.unity를 통째로 만든다.
    /// 다시 만들면 손으로 고친 내용이 사라지므로 메뉴에 두지 않았다.
    /// </summary>
    public static class ColorMemoryBuilder
    {
        private const string Base = "Assets/_Base/ColorMemory/";
        public const string ScenePath = Base + "ColorMemory.unity";
        private const string SurfaceSource = "Assets/_Member/Latte_Lover/BoardIsland/BoardTownKit/BoardTown_Surface.mat";
        private const float BoardZ = 9f;

        // 발판의 순서는 화면에서 보이는 대로 윗줄 왼쪽부터, 그다음 아랫줄 왼쪽부터다.
        private static readonly (string name, Color color, float angle)[] Colors =
        {
            ("Red", new Color(1f, 0.10f, 0.08f), 150f),
            ("Yellow", new Color(1f, 0.80f, 0.02f), 90f),
            ("Green", new Color(0.08f, 0.80f, 0.16f), 30f),
            ("Blue", new Color(0.02f, 0.26f, 1f), 210f),
            ("Purple", new Color(0.42f, 0.05f, 0.95f), 270f),
            ("White", new Color(0.88f, 0.90f, 0.95f), 330f),
        };
        private static readonly Vector3[] Seats = { new(-7.8f, 0f, 1.4f), new(-2.6f, 0f, 0f), new(2.6f, 0f, 0f), new(7.8f, 0f, 1.4f) };

        public static void ImportAssets()
        {
            CheckNotPlaying();
            var texture = (TextureImporter)AssetImporter.GetAtPath(Base + "Models/Stage_Palette.png");
            texture.mipmapEnabled = false;
            texture.filterMode = FilterMode.Point;
            texture.textureCompression = TextureImporterCompression.Uncompressed;
            texture.SaveAndReimport();
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(Base + "Models/Stage_Palette.png");

            Material surface = Mat("Stage_Palette", () => new Material(AssetDatabase.LoadAssetAtPath<Material>(SurfaceSource)));
            surface.SetTexture("_BaseMap", map);
            Material glow = Mat("Stage_Glow", () => new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            glow.SetTexture("_BaseMap", map);
            glow.SetColor("_BaseColor", new Color(1.7f, 1.7f, 1.7f));
            Material floor = Mat("Stage_Floor", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
            floor.SetTexture("_BaseMap", map);
            floor.SetFloat("_Smoothness", 0.88f);
            // 조명 하나하나가 바닥에 점으로 맺히지 않게 한다. 무대 반사는 남는다
            floor.SetFloat("_SpecularHighlights", 0f);
            floor.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            foreach ((string name, Color color, float _) in Colors)
            {
                Material pad = Mat("Color_" + name, () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
                pad.SetColor("_BaseColor", color);
                pad.SetFloat("_Smoothness", 0.7f);
                pad.EnableKeyword("_EMISSION");
                pad.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
                pad.SetColor("_EmissionColor", color * 0.12f);
                // 켜진 화면과 전구는 조명에 물들지 않는 단색이다
                Material lit = Mat("Color_" + name + "_Lit", () => new Material(Shader.Find("Universal Render Pipeline/Unlit")));
                lit.SetColor("_BaseColor", color);
            }
            Material black = Mat("Screen_Off", () => new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            black.SetColor("_BaseColor", new Color(0.004f, 0.004f, 0.006f));
            Material off = Mat("Color_Off", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
            off.SetColor("_BaseColor", new Color(0.16f, 0.15f, 0.26f));
            off.SetFloat("_Smoothness", 0.7f);

            foreach (string path in Directory.GetFiles(Base + "Models", "*.fbx"))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = importer.importCameras = importer.importLights = false;
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Stage_Palette"), surface);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Stage_Glow"), glow);
                importer.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>열려 있던 씬을 닫고 새로 만든 무대를 연다. 저장하지 않은 씬이 있으면 멈춘다.</summary>
        public static void BuildScene()
        {
            CheckNotPlaying();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("저장하지 않은 씬이 있습니다.");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Transform stage = new GameObject("Stage").transform;
            Transform floor = Prop("Floor", stage, Vector3.zero);
            floor.GetComponentInChildren<Renderer>().sharedMaterial = Load("Stage_Floor");
            Solid(floor);
            Prop("Floor_Lines", stage, Vector3.zero);
            Prop("Scoreboard", stage, new Vector3(0f, 0f, BoardZ));
            Prop("Curtain", stage, Vector3.zero);
            for (int i = 0; i < 3; i++) Prop($"Arch_{i + 1}", stage, new Vector3(0f, 0.6f, 12.2f + i * 2.2f));
            Prop("Crowd_L", stage, Vector3.zero);
            Prop("Crowd_R", stage, Vector3.zero);
            Prop("Truss", stage, new Vector3(0f, 14.2f, 5f));

            BuildScreen();

            GameObject station = StationPrefab();
            Transform seats = new GameObject("Stations").transform;
            for (int i = 0; i < Seats.Length; i++)
            {
                var seat = (GameObject)PrefabUtility.InstantiatePrefab(station, seats);
                seat.name = $"Station_{i + 1}";
                seat.transform.position = Seats[i];
            }

            BuildLights();

            var camera = new GameObject("Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            camera.transform.position = new Vector3(0f, 12.4f, -14.6f);
            camera.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 2.9f, 3.8f) - camera.transform.position);
            camera.fieldOfView = 41f;
            camera.farClipPlane = 120f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.03f, 0.12f);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            new GameObject("Volume", typeof(Volume)).GetComponent<Volume>().sharedProfile = Profile();

            var probe = new GameObject("Floor_Reflection", typeof(ReflectionProbe)).GetComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0f, 1.6f, 2f);
            probe.size = new Vector3(56f, 40f, 56f);
            probe.boxProjection = true;
            probe.resolution = 256;
            probe.mode = ReflectionProbeMode.Baked;
            probe.nearClipPlane = 0.5f;
            foreach (Renderer part in stage.GetComponentsInChildren<Renderer>()) GameObjectUtility.SetStaticEditorFlags(part.gameObject, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic);
            EditorSceneManager.SaveScene(scene, ScenePath);
            string cube = Base + "Models/Floor_Reflection.exr";
            if (!Lightmapping.BakeReflectionProbe(probe, cube)) throw new InvalidOperationException("반사 굽기 실패");
            AssetDatabase.ImportAsset(cube);
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(cube);
            EditorSceneManager.SaveScene(scene);
        }

        private static void BuildScreen()
        {
            Transform screen = Prop("Screen", null, new Vector3(0f, 0f, BoardZ));
            Renderer panel = screen.GetComponentInChildren<Renderer>();
            panel.sharedMaterial = Load("Screen_Off");
            // 켜진 색이 무대 바닥까지 번지게 한다
            Light glow = Lamp(screen, "Glow", LightType.Spot, Color.white, 330f);
            glow.transform.localPosition = new Vector3(0f, 5.4f, -1.2f);
            glow.transform.rotation = Quaternion.Euler(60f, 180f, 0f);
            glow.range = 12f;
            glow.spotAngle = 130f;
            glow.innerSpotAngle = 40f;
            glow.enabled = false;
            var serialized = new SerializedObject(screen.gameObject.AddComponent<ColorMemoryScreen>());
            serialized.FindProperty("screen").objectReferenceValue = panel;
            serialized.FindProperty("glow").objectReferenceValue = glow;
            serialized.FindProperty("off").objectReferenceValue = Load("Screen_Off");
            SerializedProperty colors = serialized.FindProperty("colors");
            colors.arraySize = Colors.Length;
            for (int i = 0; i < Colors.Length; i++) colors.GetArrayElementAtIndex(i).objectReferenceValue = Load("Color_" + Colors[i].name + "_Lit");
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject StationPrefab()
        {
            Transform root = new GameObject("Station").transform;
            Solid(Prop("Station", root, Vector3.zero));
            foreach ((string name, Color _, float angle) in Colors)
            {
                float a = angle * Mathf.Deg2Rad;
                Transform pad = Prop("Pad", root, new Vector3(Mathf.Cos(a) * 1.5f, 0.42f, Mathf.Sin(a) * 1.5f));
                pad.name = "Pad_" + name;
                pad.GetComponentInChildren<Renderer>().sharedMaterial = Load("Color_" + name);
            }
            // 카메라 쪽으로 기울어진 입력 표시판
            Vector3 normal = new Vector3(0f, 1f, -1f).normalized;
            for (int i = 0; i < 8; i++)
            {
                Transform bulb = Prop("Bulb", root, new Vector3(-1.33f + i * 0.38f, 0.42f, -2.62f) + normal * 0.11f);
                bulb.name = $"Answer_{i + 1}";
                bulb.rotation = Quaternion.FromToRotation(Vector3.up, normal);
                bulb.localScale = Vector3.one * 0.145f;
                bulb.GetComponentInChildren<Renderer>().sharedMaterial = Load("Color_Off");
            }
            Transform spot = new GameObject("PlayerSpot").transform;
            spot.SetParent(root, false);
            spot.localPosition = new Vector3(0f, 0.36f, 0f);
            Directory.CreateDirectory(Base + "Prefabs");
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, Base + "Prefabs/Station.prefab");
            Object.DestroyImmediate(root.gameObject);
            return prefab;
        }

        private static void BuildLights()
        {
            Transform root = new GameObject("Lights").transform;
            Light key = Lamp(root, "Key", LightType.Directional, new Color(0.86f, 0.84f, 1f), 1.35f);
            key.transform.rotation = Quaternion.Euler(52f, 24f, 0f);
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.6f;
            RenderSettings.sun = key;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.42f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.34f, 0.66f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.20f, 0.46f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.16f, 0.07f, 0.32f);
            RenderSettings.fogStartDistance = 26f;
            RenderSettings.fogEndDistance = 70f;

            // 자리마다 내리꽂는 조명
            for (int i = 0; i < Seats.Length; i++)
            {
                Vector3 from = new(Seats[i].x * 0.85f, 14f, 5f), aim = Seats[i] + Vector3.up * 0.3f;
                Transform fixture = Prop("Spotlight", root, from);
                fixture.name = $"Spot_{i + 1}";
                fixture.rotation = Quaternion.FromToRotation(Vector3.down, aim - from);
                Light spot = Lamp(fixture, "Light", LightType.Spot, new Color(1f, 0.92f, 0.78f), 330f);
                spot.transform.SetPositionAndRotation(from, Quaternion.LookRotation(aim - from));
                spot.range = 24f;
                spot.spotAngle = 30f;
                spot.innerSpotAngle = 20f;
            }
            Light back = Lamp(root, "Back_Light", LightType.Point, new Color(0.62f, 0.3f, 1f), 160f);
            back.transform.position = new Vector3(0f, 7f, 20f);
            back.range = 13f;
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

        // 가져온 모델은 회전값을 갖고 있어 빈 부모로 감싼다.
        private static Transform Prop(string model, Transform parent, Vector3 position)
        {
            Transform root = new GameObject(model).transform;
            root.SetParent(parent, false);
            var item = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Base}Models/{model}.fbx"), root);
            item.transform.localPosition = Vector3.zero;
            root.localPosition = position;
            return root;
        }

        private static void Solid(Transform prop)
        {
            MeshFilter mesh = prop.GetComponentInChildren<MeshFilter>();
            mesh.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
        }

        private static VolumeProfile Profile()
        {
            string path = Base + "Models/ColorMemory_Profile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 0.9f;
            bloom.intensity.value = 0.8f;
            bloom.scatter.value = 0.68f;
            profile.Add<Tonemapping>(true).mode.value = TonemappingMode.Neutral;
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.value = 12f;
            color.contrast.value = 14f;
            color.postExposure.value = 0.35f;
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = 0.26f;
            vignette.smoothness.value = 0.5f;
            foreach (VolumeComponent component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Base}Models/{name}.mat");

        private static Material Mat(string name, Func<Material> create)
        {
            Material material = Load(name);
            if (!material) AssetDatabase.CreateAsset(material = create(), $"{Base}Models/{name}.mat");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void CheckNotPlaying()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Play 중에는 만들 수 없습니다.");
        }
    }
}
