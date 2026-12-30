using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HaemulBibim.Board;
using HaemulBibim.Court;
using HaemulBibim.HealthWalk;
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

namespace HaemulBibim.Hospital.EditorTools
{
    /// <summary>
    /// Source~에서 내보낸 모델, 소리, 그림으로 Hospital.unity를 통째로 만든다. 화면은 HospitalBuilder.Screen.cs에 있다.
    /// 다시 만들면 손으로 고친 내용이 사라지므로 메뉴에 두지 않았다.
    /// </summary>
    public static partial class HospitalBuilder
    {
        private const string Base = "Assets/_Base/Hospital/";
        public const string ScenePath = Base + "Hospital.unity";
        private const string EntryPath = Base + "HospitalEntry.prefab", ProfilePath = Base + "Models/Hospital_Profile.asset";
        private const string Walk = "Assets/_Base/HealthWalk/", Race = "Assets/_Base/HorseRace/";
        private const string Avatar = "Assets/_Base/BoardPlayer/BoardPlayer.prefab", SigmaFace = "Assets/_Base/Emote/SigmaFace.prefab";
        private const float WallHeight = 3f, PatientScale = 1.5f;
        private static readonly Color Lime = new(0.35f, 1f, 0.6f), Fog = new(0.012f, 0.018f, 0.017f);

        private static TMP_FontAsset font;

        // ---------- 가져오기 ----------

        public static void ImportAssets()
        {
            CheckNotPlaying();
            foreach (string path in Directory.GetFiles(Base + "UI", "*.png"))
            {
                var icon = (TextureImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                bool isEntry = path.EndsWith("Entry.png", StringComparison.Ordinal);
                icon.textureType = TextureImporterType.Sprite;
                icon.spriteImportMode = SpriteImportMode.Single;
                icon.alphaIsTransparency = true;
                icon.mipmapEnabled = !isEntry;
                icon.SaveAndReimport();
            }
            foreach (string path in Directory.GetFiles(Base + "Models", "*.png"))
            {
                var texture = (TextureImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                bool isPalette = path.Contains("Palette");
                texture.textureType = path.EndsWith("_N.png", StringComparison.Ordinal) ? TextureImporterType.NormalMap : TextureImporterType.Default;
                texture.mipmapEnabled = !isPalette;
                texture.filterMode = isPalette ? FilterMode.Point : FilterMode.Trilinear;
                texture.anisoLevel = isPalette ? 1 : 8;
                texture.wrapMode = isPalette ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                texture.textureCompression = isPalette ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
                texture.SaveAndReimport();
            }

            var palette = Art("Hospital_Palette");
            Material surface = Mat("Hospital_Palette", "Universal Render Pipeline/Lit");
            surface.SetTexture("_BaseMap", palette);
            surface.SetFloat("_Smoothness", 0.32f);
            Material glow = Mat("Hospital_Glow", "Universal Render Pipeline/Unlit");
            glow.SetTexture("_BaseMap", palette);
            glow.SetColor("_BaseColor", new Color(2.4f, 2.4f, 2.4f));
            Material bulb = Mat("Monster_Bulb", "Universal Render Pipeline/Unlit");
            bulb.SetColor("_BaseColor", new Color(2f, 2.5f, 2.2f));
            foreach (string name in new[] { "Ward_Wall", "Ward_Floor", "Ward_Ceil" })
            {
                // 색의 알파가 매끄러움이다. 젖은 바닥과 타일만 빛을 되비춘다.
                Material ward = Mat(name, "Universal Render Pipeline/Lit");
                ward.SetTexture("_BaseMap", Art(name));
                ward.SetTexture("_BumpMap", Art(name + "_N"));
                ward.EnableKeyword("_NORMALMAP");
                ward.SetFloat("_SmoothnessTextureChannel", 1f);
                ward.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                ward.SetFloat("_Smoothness", 1f);
            }
            BuildBeam();

            foreach (string path in Directory.GetFiles(Base + "Models", "*.fbx"))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = importer.importCameras = importer.importLights = false;
                foreach (string name in new[] { "Hospital_Palette", "Hospital_Glow", "Ward_Wall", "Ward_Floor", "Ward_Ceil", "Monster_Bulb" })
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), AssetDatabase.LoadAssetAtPath<Material>($"{Base}Models/{name}.mat"));
                importer.SaveAndReimport();
            }
            BuildProfile();
            AssetDatabase.SaveAssets();
        }

        // 괴물의 등에서 나오는 빛줄기. 끝으로 갈수록 옅어지는 원뿔이다.
        private static void BuildBeam()
        {
            Material material = Mat("Monster_Beam", "Universal Render Pipeline/Particles/Unlit");
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 2f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetColor("_BaseColor", new Color(0.8f, 1f, 0.88f, 0.05f));

            const int Sides = 40, Rings = 8;
            var points = new List<Vector3>();
            var colors = new List<Color>();
            var faces = new List<int>();
            for (int ring = 0; ring <= Rings; ring++)
            {
                float t = ring / (float)Rings, radius = Mathf.Lerp(0.27f, 1.9f, t);
                for (int i = 0; i <= Sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / Sides;
                    points.Add(new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, t * 5.5f));
                    colors.Add(new Color(1f, 1f, 1f, (1f - t) * (1f - t)));
                    if (ring == Rings || i == Sides) continue;
                    int a = ring * (Sides + 1) + i, b = a + Sides + 1;
                    faces.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }
            string path = Base + "Models/Monster_Beam.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) AssetDatabase.CreateAsset(mesh = new Mesh(), path);
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
        }

        private static void BuildProfile()
        {
            AssetDatabase.DeleteAsset(ProfilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            T Add<T>() where T : VolumeComponent
            {
                var part = profile.Add<T>(true);
                part.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(part, profile);
                return part;
            }
            var tone = Add<Tonemapping>();
            tone.mode.value = TonemappingMode.ACES;
            var bloom = Add<Bloom>();
            bloom.threshold.value = 0.95f;
            bloom.intensity.value = 0.9f;
            bloom.scatter.value = 0.72f;
            var vignette = Add<Vignette>();
            vignette.color.value = Color.black;
            vignette.intensity.value = 0.42f;
            vignette.smoothness.value = 0.55f;
            var grain = Add<FilmGrain>();
            grain.type.value = FilmGrainLookup.Medium3;
            grain.intensity.value = 0.42f;
            grain.response.value = 0.5f;
            var color = Add<ColorAdjustments>();
            color.postExposure.value = 0.25f;
            color.contrast.value = 14f;
            color.saturation.value = -18f;
            var fringe = Add<ChromaticAberration>();
            fringe.intensity.value = 0.14f;
            EditorUtility.SetDirty(profile);
        }

        // ---------- 씬 ----------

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
            var planFile = AssetDatabase.LoadAssetAtPath<TextAsset>(Base + "HospitalPlan.txt");
            var plan = new HospitalPlan(planFile.text);
            Vector3 At(HospitalPlan.Item item, float height = 0f) => new(item.Position.x, height, item.Position.y);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.055f, 0.072f, 0.076f);
            RenderSettings.ambientEquatorColor = new Color(0.044f, 0.058f, 0.058f);
            RenderSettings.ambientGroundColor = new Color(0.026f, 0.034f, 0.034f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Fog;
            RenderSettings.fogDensity = 0.062f;
            RenderSettings.reflectionIntensity = 0f;

            // ---------- 병동 ----------
            Transform inside = new GameObject("Inside").transform;
            Prop("Ward", inside, Vector3.zero);
            Transform furniture = Point("Furniture", inside, Vector3.zero);
            var known = new HashSet<string> { "bed", "gurney", "screen", "wheelchair", "trolley", "cabinet", "desk", "optable", "bench", "ivstand" };
            foreach (HospitalPlan.Item item in plan.All)
                if (known.Contains(item.Kind)) Turn(Prop(char.ToUpperInvariant(item.Kind[0]) + item.Kind[1..], furniture, At(item)), item.Yaw);

            Transform hiding = Point("Lockers", inside, Vector3.zero);
            var doors = new List<Transform>();
            foreach (HospitalPlan.Item item in plan.Of("locker"))
            {
                Transform locker = Turn(Prop("Locker", hiding, At(item)), item.Yaw);
                doors.Add(Prop("LockerDoor", locker, new Vector3(-0.345f, 0f, 0.275f)));
            }

            Transform exits = Point("Exits", inside, Vector3.zero);
            var exitLeaves = new List<Transform>();
            var sockets = new List<Transform>();
            foreach (HospitalPlan.Item item in plan.Of("exit"))
            {
                Transform exit = Turn(Prop("ExitFrame", exits, At(item)), item.Yaw);
                exitLeaves.Add(Prop("ExitLeaf", exit, new Vector3(-0.84f, 0f, 0.05f)));
                exitLeaves.Add(Turn(Prop("ExitLeaf", exit, new Vector3(0.84f, 0f, 0.05f)), 180f));
                for (int i = 0; i < 4; i++)
                {
                    Transform socket = Point("Socket_" + (i + 1), exit, new Vector3(0f, 2.70f, 0.15f));
                    Prop("SocketHole", socket, Vector3.zero);
                    Prop("Socket", socket, Vector3.zero);
                    sockets.Add(socket);
                }
                Light over = Lamp(exit, "Over", LightType.Point, new Color(0.7f, 0.9f, 1f), 0.8f, 3f);
                over.transform.localPosition = new Vector3(0f, 2.3f, 0.7f);
            }

            // ---------- 등 ----------
            Transform lamps = Point("Lamps", inside, Vector3.zero);
            var tubes = new List<Light>();
            var tubeModels = new List<Renderer>();
            foreach (HospitalPlan.Item item in plan.Of("tube"))
            {
                Transform tube = Turn(Prop("Tube", lamps, At(item, WallHeight)), item.Yaw);
                tubes.Add(Under(Lamp(tube, "Light", LightType.Point, new Color(0.72f, 1f, 0.92f), 7f, 7.5f), 0.35f));
                tubeModels.Add(tube.GetComponentInChildren<Renderer>());
            }
            foreach (HospitalPlan.Item item in plan.Of("oplamp"))
            {
                Transform lamp = Turn(Prop("Oplamp", lamps, At(item, WallHeight)), item.Yaw);
                tubes.Add(Under(Lamp(lamp, "Light", LightType.Point, new Color(1f, 0.92f, 0.72f), 5f, 5.5f), 1.15f));
                tubeModels.Add(lamp.GetComponentInChildren<Renderer>());
            }
            var guides = new List<Light>();
            var guideModels = new List<Renderer>();
            foreach (HospitalPlan.Item item in plan.Of("guide"))
            {
                Transform guide = Turn(Prop("Guide", lamps, At(item, WallHeight)), item.Yaw);
                guides.Add(Under(Lamp(guide, "Light", LightType.Point, Lime, 4.5f, 6.5f), 0.3f));
                guideModels.Add(guide.GetComponentInChildren<Renderer>());
            }

            var fuses = new Transform[4];
            for (int i = 0; i < fuses.Length; i++)
            {
                fuses[i] = Prop("FusePickup", inside, new Vector3(2f + i, 1.05f, 13f));
                fuses[i].localScale = Vector3.one * 1.5f;
                Lamp(fuses[i], "Light", LightType.Point, new Color(1f, 0.66f, 0.24f), 1.3f, 3.2f);
                AudioSource hum = Voice(fuses[i], "Hum", Clip("Hum"), 0.35f, 1f, 6f);
                hum.loop = hum.playOnAwake = true;
            }

            HospitalMonster monster = Monster(inside);
            var patients = new HospitalPatient[4];
            for (int i = 0; i < 4; i++) patients[i] = Patient(inside, i);

            // ---------- 눈과 손전등 ----------
            var view = new GameObject("Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            view.nearClipPlane = 0.05f;
            view.farClipPlane = 60f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Fog;
            view.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            new GameObject("Volume", typeof(Volume)).GetComponent<Volume>().sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            Transform hand = new GameObject("Flashlight").transform;
            Light beam = Spot(hand, "Beam", new Color(1f, 0.94f, 0.80f), 42f, 17f, 50f, 0.35f);
            beam.shadows = LightShadows.Soft;
            beam.shadowNearPlane = 0.25f;
            Light spill = Spot(hand, "Spill", new Color(0.92f, 0.95f, 0.85f), 3.2f, 7f, 105f, 0.2f);

            // ---------- 바깥 ----------
            Transform outside = new GameObject("Outside").transform;
            outside.position = new Vector3(0f, 0f, 60f);
            Prop("Facade", outside, Vector3.zero);
            Transform doorstep = Point("Doorstep", outside, new Vector3(0f, 0.23f, 0.75f));
            var frontLeaves = new[] { Prop("FacadeLeaf", outside, new Vector3(-0.97f, 0.1f, -0.02f)), Turn(Prop("FacadeLeaf", outside, new Vector3(0.97f, 0.1f, -0.02f)), 180f) };
            Prop("FacadeSign", outside, Vector3.zero);
            Light sign = Lamp(outside, "SignLight", LightType.Point, Lime, 6f, 7f);
            sign.transform.localPosition = new Vector3(0f, 4.1f, 1.1f);
            Light doorGlow = Spot(outside, "DoorGlow", Color.red, 60f, 11f, 80f, 0.3f);
            doorGlow.transform.localPosition = new Vector3(0f, 1.5f, -0.05f);
            doorGlow.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
            Light moon = Lamp(outside, "MoonLight", LightType.Directional, new Color(0.50f, 0.62f, 0.9f), 1.7f, 10f);
            moon.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
            moon.shadows = LightShadows.Soft;
            Light face = Lamp(outside, "FaceLight", LightType.Point, new Color(1f, 0.1f, 0.06f), 2.2f, 3f);
            var visitors = new CourtActor[4];
            for (int i = 0; i < 4; i++) visitors[i] = Actor("Visitor_" + (i + 1), outside, new Vector3((i - 1.5f) * -1.05f, 0f, 3.8f), 180f);
            Transform frontView = Look(outside, "FrontView", new Vector3(0.45f, 1.45f, 8.7f), new Vector3(0f, 1.8f, 0f)), endView = Look(outside, "EndView", new Vector3(0f, 1.55f, 8.3f), new Vector3(0f, 1.15f, 0f));

            // ---------- 소리 ----------
            Transform audio = new GameObject("Audio").transform;
            AudioSource ambience = Source(audio, "AmbienceMusic", Clip("Ambience"), 0.55f), chase = Source(audio, "ChaseMusic", Clip("Chase"), 0.6f),
                effects = Source(audio, "Effects", null, 1f), heart = Source(audio, "Heart", null, 0.9f);
            var voices = new AudioSource[8];
            for (int i = 0; i < voices.Length; i++) voices[i] = Voice(audio, "Voice_" + (i + 1), null, 1f, 1.6f, 22f);

            AudioClip[] steps = { Clip("Step_1"), Clip("Step_2"), Clip("Step_3") };
            var game = new GameObject("HospitalGame", typeof(HospitalGame)).GetComponent<HospitalGame>();
            Set(game, ("planFile", planFile), ("inside", inside.gameObject), ("view", view), ("flashlight", new[] { beam, spill }), ("monster", monster), ("patients", patients),
                ("fuses", fuses), ("lockerDoors", doors.ToArray()), ("exitLeaves", exitLeaves.ToArray()), ("sockets", sockets.ToArray()), ("tubes", tubes.ToArray()), ("guides", guides.ToArray()),
                ("tubeModels", tubeModels.ToArray()), ("guideModels", guideModels.ToArray()), ("hud", BuildHud()), ("ambience", ambience), ("chaseMusic", chase), ("effects", effects), ("heart", heart),
                ("voices", voices), ("stepSounds", steps), ("fuseSound", Clip("Fuse")), ("powerSound", Clip("Power")), ("lockerSound", Clip("Locker")), ("clickSound", Clip("Click")),
                ("buzzSound", Clip("Buzz")), ("alertSound", Clip("Alert")), ("caughtSound", Clip("Caught")), ("heartSound", Clip("Heartbeat")), ("doorSound", Clip("Door")), ("thunderSound", Clip("Thunder")),
                ("throwSound", Clip("Throw")), ("escapeSound", Clip("Escape")), ("failSound", Clip("Fail")), ("outside", outside.gameObject), ("visitors", visitors), ("frontView", frontView),
                ("endView", endView), ("doorstep", doorstep), ("frontLeaves", frontLeaves), ("sign", sign), ("doorGlow", doorGlow), ("moon", moon), ("faceLight", face));
        }

        private static HospitalMonster Monster(Transform parent)
        {
            Transform root = Point("Monster", parent, new Vector3(18f, 0f, 17f));
            Transform hips = Prop("M_Hips", root, new Vector3(0f, 1.12f, 0f)), chest = Prop("M_Chest", hips, new Vector3(0f, 0.12f, 0f));
            Transform neck = Prop("M_Neck", chest, new Vector3(0f, 0.70f, 0.05f)), head = Prop("M_Head", neck, new Vector3(0f, 0.20f, 0.26f)), bulbs = Prop("M_Bulbs", head, Vector3.zero);
            (Transform upper, Transform fore, Transform hand) Arm(float side)
            {
                Transform upper = Prop("M_UpperArm", chest, new Vector3(side * 0.27f, 0.61f, 0f)), fore = Prop("M_Forearm", upper, new Vector3(0f, -0.55f, 0f));
                return (upper, fore, Prop("M_Hand", fore, new Vector3(0f, -0.60f, 0f)));
            }
            (Transform thigh, Transform shin) Leg(float side)
            {
                Transform thigh = Prop("M_Thigh", hips, new Vector3(side * 0.13f, -0.02f, 0f));
                return (thigh, Prop("M_Shin", thigh, new Vector3(0f, -0.55f, 0f)));
            }
            var left = Arm(-1f);
            var right = Arm(1f);
            var legL = Leg(-1f);
            var legR = Leg(1f);

            Light lamp = Spot(head, "Lamp", Color.white, 46f, 15f, 80f, 0.35f);
            lamp.transform.localPosition = new Vector3(0f, 0.10f, 0.16f);
            lamp.shadows = LightShadows.Soft;
            lamp.shadowNearPlane = 0.3f;
            Light glow = Lamp(head, "Glow", LightType.Point, Color.white, 0.22f, 3.2f);
            glow.transform.localPosition = new Vector3(0f, 0.05f, 0.55f);
            Transform cone = Point("Beam", head, new Vector3(0f, 0.10f, 0.12f));
            cone.gameObject.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Base + "Models/Monster_Beam.asset");
            var beam = cone.gameObject.AddComponent<MeshRenderer>();
            beam.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Base + "Models/Monster_Beam.mat");
            beam.shadowCastingMode = ShadowCastingMode.Off;

            AudioSource breath = Voice(root, "Breath", Clip("Breath"), 0.85f, 1.4f, 13f), steps = Voice(root, "Steps", null, 0.95f, 1.8f, 19f);
            breath.transform.localPosition = Vector3.up * 1.9f;
            breath.loop = true;
            Renderer[] arms = left.upper.GetComponentsInChildren<Renderer>().Concat(right.upper.GetComponentsInChildren<Renderer>()).ToArray();
            var script = root.gameObject.AddComponent<HospitalMonster>();
            Set(script, ("hips", hips), ("chest", chest), ("neck", neck), ("head", head), ("armL", left.upper), ("armR", right.upper), ("forearmL", left.fore), ("forearmR", right.fore),
                ("handL", left.hand), ("handR", right.hand), ("thighL", legL.thigh), ("thighR", legR.thigh), ("shinL", legL.shin), ("shinR", legR.shin),
                ("bulbs", bulbs.GetComponentInChildren<Renderer>()), ("beam", beam), ("lamp", lamp), ("glow", glow), ("breath", breath), ("steps", steps),
                ("breathMuffle", breath.GetComponent<AudioLowPassFilter>()), ("stepMuffle", steps.GetComponent<AudioLowPassFilter>()),
                ("stepSounds", new[] { Clip("MonsterStep_1"), Clip("MonsterStep_2"), Clip("MonsterStep_3") }),
                ("hiddenFromSelf", root.GetComponentsInChildren<Renderer>().Except(arms).ToArray()));
            return script;
        }

        private static HospitalPatient Patient(Transform parent, int index)
        {
            Transform root = Point("Patient_" + (index + 1), parent, new Vector3(1f + index, 0f, 5.5f));
            CourtActor actor = Actor("Body", root, Vector3.zero, 0f);
            actor.transform.localScale = Vector3.one * PatientScale;
            Light lamp = Spot(root, "Flashlight", new Color(1f, 0.92f, 0.78f), 26f, 12f, 48f, 0.35f);
            lamp.transform.localPosition = new Vector3(0.25f, 1.05f, 0.42f);
            lamp.shadows = LightShadows.Hard;
            AudioSource steps = Voice(root, "Steps", null, 0.9f, 1.5f, 15f);
            var script = root.gameObject.AddComponent<HospitalPatient>();
            Set(script, ("actor", actor), ("moves", AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Walk + "Moves/WalkPlayer.controller")), ("lamp", lamp), ("steps", steps));
            root.gameObject.SetActive(false);
            return script;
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

        // ---------- 부품 ----------

        private static Texture2D Art(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Base}Models/{name}.png");
        private static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Base}Audio/{name}.wav");

        // 가져온 모델은 회전값을 갖고 있어 빈 부모로 감싼다.
        private static Transform Prop(string model, Transform parent, Vector3 position)
        {
            Transform root = Point(model, parent, position);
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Base}Models/{model}.fbx"), root);
            return root;
        }

        private static Transform Turn(Transform target, float yaw)
        {
            target.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return target;
        }

        private static Transform Point(string name, Transform parent, Vector3 position)
        {
            Transform point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.localPosition = position;
            return point;
        }

        private static Transform Look(Transform parent, string name, Vector3 from, Vector3 aim)
        {
            Transform point = Point(name, parent, from);
            point.localRotation = Quaternion.LookRotation(aim - from);
            return point;
        }

        private static Light Lamp(Transform parent, string name, LightType type, Color color, float intensity, float range)
        {
            var light = new GameObject(name, typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(parent, false);
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            return light;
        }

        private static Light Under(Light light, float drop)
        {
            light.transform.localPosition = Vector3.down * drop;
            return light;
        }

        private static Light Spot(Transform parent, string name, Color color, float intensity, float range, float angle, float inner)
        {
            Light light = Lamp(parent, name, LightType.Spot, color, intensity, range);
            light.spotAngle = angle;
            light.innerSpotAngle = angle * inner;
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

        // 그 자리에서 들리는 소리. 벽 너머면 스크립트가 먹먹하게 만든다.
        private static AudioSource Voice(Transform parent, string name, AudioClip clip, float volume, float near, float far)
        {
            AudioSource source = Source(parent, name, clip, volume);
            source.loop = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = near;
            source.maxDistance = far;
            source.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 22000f;
            return source;
        }

        private static Material Mat(string name, string shader)
        {
            string path = $"{Base}Models/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) AssetDatabase.CreateAsset(material = new Material(Shader.Find(shader)), path);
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
                    for (int i = 0; i < list.Length; i++)
                        property.GetArrayElementAtIndex(i).objectReferenceValue = (Object)list.GetValue(i) ? (Object)list.GetValue(i) : throw new ArgumentException($"{target.GetType().Name}.{name}[{i}]이 비었습니다.");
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
