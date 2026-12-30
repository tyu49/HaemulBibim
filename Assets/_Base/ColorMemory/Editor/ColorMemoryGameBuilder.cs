using System;
using System.Linq;
using HaemulBibim.Board;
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

namespace HaemulBibim.ColorMemory.EditorTools
{
    /// <summary>ColorMemoryBuilder가 만든 맵에 캐릭터, 화면 표시, 진행을 얹는다. 맵은 건드리지 않는다.</summary>
    public static class ColorMemoryGameBuilder
    {
        private const string Base = "Assets/_Base/ColorMemory/", Race = "Assets/_Base/HorseRace/", Walk = "Assets/_Base/HealthWalk/";
        private static readonly string[] ColorNames = { "Red", "Yellow", "Green", "Blue", "Purple", "White" };
        private static readonly string[] Letters = { "Q", "W", "E", "A", "S", "D" };
        private static readonly Color Ink = new(0.13f, 0.12f, 0.2f), Yellow = new(1f, 0.82f, 0.2f);
        private static readonly Vector2 Middle = new(0.5f, 0.5f);

        private static TMP_FontAsset font;

        /// <summary>열려 있는 씬은 그대로 두고 ColorMemory.unity만 뒤에서 열어 고친다. 다시 실행하면 게임 부분만 새로 만든다.</summary>
        public static void AddGame()
        {
            CheckNotPlaying();
            if (SceneManager.GetSceneByPath(ColorMemoryBuilder.ScenePath).isLoaded) throw new InvalidOperationException("다른 씬을 연 뒤에 실행합니다.");
            font = AssetDatabase.FindAssets("Recipekorea t:TMP_FontAsset", new[] { Race + "Fonts" }).Select(id => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(id))).First();
            BuildSeat();
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.OpenScene(ColorMemoryBuilder.ScenePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                foreach (GameObject old in scene.GetRootGameObjects().Where(root => root.name is "Game" or "Hud" or "Intro")) Object.DestroyImmediate(old);
                Build(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void BuildSeat()
        {
            string path = Base + "Prefabs/Station.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            foreach (string old in new[] { "Avatar", "Name", "Keys", "LocalMark" })
                if (root.transform.Find(old) is { } found) Object.DestroyImmediate(found.gameObject);
            if (root.TryGetComponent(out ColorMemorySeat made)) Object.DestroyImmediate(made);

            Transform[] pads = ColorNames.Select(name => root.transform.Find("Pad_" + name)).ToArray();
            var avatar = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Base/BoardPlayer/BoardPlayer.prefab"), root.transform);
            avatar.name = "Avatar";
            avatar.transform.localPosition = root.transform.Find("PlayerSpot").localPosition;
            avatar.GetComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;

            TextMeshPro label = WorldText("Name", root.transform, "이름", 5f);
            label.transform.localPosition = new Vector3(0f, 2.75f, 0f);

            Transform keys = new GameObject("Keys").transform;
            keys.SetParent(root.transform, false);
            for (int i = 0; i < pads.Length; i++)
            {
                TextMeshPro letter = WorldText("Key_" + Letters[i], keys, Letters[i], 7f);
                // 발판 위에 눕히되 카메라 쪽으로 조금 세워 읽기 쉽게 한다.
                letter.transform.localPosition = pads[i].localPosition + new Vector3(0f, 0.3f, 0f);
                letter.transform.localRotation = Quaternion.Euler(55f, 0f, 0f);
            }

            // 자리 모델을 조금 키워 겹치면 테두리만 노랗게 보인다.
            Transform mark = Object.Instantiate(root.transform.Find("Station").gameObject, root.transform).transform;
            mark.name = "LocalMark";
            foreach (Collider solid in mark.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(solid);
            mark.localScale = new Vector3(1.05f, 0.5f, 1.05f);
            foreach (Renderer part in mark.GetComponentsInChildren<Renderer>()) part.sharedMaterials = part.sharedMaterials.Select(_ => Mat("Color_Yellow_Lit")).ToArray();

            Set(root.AddComponent<ColorMemorySeat>(), ("avatar", avatar.GetComponent<BoardPlayerMotion>()), ("nameLabel", label), ("keys", keys.gameObject), ("localMark", mark.gameObject), ("pads", pads),
                ("bulbs", Enumerable.Range(1, 8).Select(i => root.transform.Find("Answer_" + i).GetComponentInChildren<Renderer>()).ToArray()),
                ("padColors", ColorNames.Select(name => Mat("Color_" + name)).ToArray()), ("litColors", ColorNames.Select(name => Mat($"Color_{name}_Lit")).ToArray()),
                ("bulbOff", Mat("Color_Off")), ("bulbHidden", Hidden()), ("bulbUnused", Mat("Screen_Off")));
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // 남이 입력한 칸. 색은 알 수 없고 넣었다는 것만 보인다.
        private static Material Hidden()
        {
            Material material = Mat("Color_Hidden");
            if (!material) AssetDatabase.CreateAsset(material = new Material(Shader.Find("Universal Render Pipeline/Unlit")), Base + "Models/Color_Hidden.mat");
            material.SetColor("_BaseColor", new Color(0.52f, 0.5f, 0.66f));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Build(Scene scene)
        {
            T Find<T>() where T : Component => scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<T>(true)).First(found => found);
            var screen = Find<ColorMemoryScreen>();
            var serialized = new SerializedObject(screen);
            serialized.FindProperty("preview").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            ColorMemorySeat[] seats = scene.GetRootGameObjects().First(root => root.name == "Stations").GetComponentsInChildren<ColorMemorySeat>(true).OrderBy(seat => seat.name).ToArray();

            var game = new GameObject("Game", typeof(ColorMemoryGame)).GetComponent<ColorMemoryGame>();
            Object channel = AssetDatabase.LoadAssetAtPath<Object>(Race + "Data/SoundEventChannel.asset");
            AudioClip victory = AssetDatabase.FindAssets("GANGNAM t:AudioClip", new[] { Race + "Audio" }).Select(id => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(id))).First();
            AudioSource effects = Source(game.transform, "Effects", 1f), music = Source(game.transform, "Music", 0.4f);
            music.loop = true;
            AddIntroSound(game.transform, channel);
            Set(game, ("view", Find<Camera>()), ("screen", screen), ("seats", seats), ("confetti", Confetti(game.transform)), ("intro", BuildIntro(channel, game.transform)), ("hud", BuildHud()),
                ("effects", effects), ("music", music), ("tones", Enumerable.Range(0, 6).Select(i => Clip("Tone_" + i)).ToArray()),
                ("countSound", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Base/ArmWrestle/Audio/Count.wav")), ("goSound", Clip("Go")), ("hopSound", Clip("Hop")), ("wrongSound", Clip("Wrong")), ("rightSound", Clip("Right")), ("tickSound", Clip("Tick")),
                ("cheerSound", AssetDatabase.LoadAssetAtPath<AudioClip>(Race + "Audio/Children yay.ogg")), ("victoryMusic", victory));
        }

        // 인트로는 소리를 채널로 보내기만 하므로 이 씬에서 받아 틀어 준다.
        private static void AddIntroSound(Transform parent, Object channel)
        {
            var sound = new GameObject("IntroSound", typeof(AudioSource), typeof(SoundManager));
            sound.transform.SetParent(parent, false);
            Set(sound.GetComponent<SoundManager>(), ("_soundChannel", channel));
        }

        // 카운트다운 숫자. 검은 전광판 위에 겹쳐 보인다.
        private static TextMeshProUGUI AddCount(Transform hud)
        {
            TextMeshProUGUI count = Text("Count", hud, Middle, new Vector2(0f, 270f), 380f);
            count.color = Yellow;
            count.fontStyle = FontStyles.Bold;
            return count;
        }

        private static ParticleSystem Confetti(Transform parent)
        {
            var system = new GameObject("Confetti", typeof(ParticleSystem)).GetComponent<ParticleSystem>();
            system.transform.SetParent(parent, false);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = main.loop = false;
            main.duration = 6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.17f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.gravityModifier = 0.7f;
            var gradient = new Gradient { mode = GradientMode.Fixed };
            gradient.SetKeys(ColorNames.Select((name, i) => new GradientColorKey(Mat($"Color_{name}_Lit").GetColor("_BaseColor"), (i + 1) / 6f)).ToArray(), new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(gradient) { mode = ParticleSystemGradientMode.RandomColor };
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 130), new ParticleSystem.Burst(0.4f, 45, 45, 10, 0.55f) });
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.radius = 0.3f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            ParticleSystem.LimitVelocityOverLifetimeModule drag = system.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 2.2f;
            drag.dampen = 0.12f;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Base/ArmWrestle/Models/Sparks.mat");
            return system;
        }

        private static ColorMemoryHud BuildHud()
        {
            Transform root = Canvas("Hud", 10);
            Image[] rounds = Enumerable.Range(0, ColorMemoryMatch.RoundCount).Select(i => Pill("Round_" + (i + 1), root, new Vector2(0.5f, 1f), new Vector2((i - 1) * 78f, -44f), new Vector2(64f, 26f), Color.white)).ToArray();

            Image eye = Picture("Eye", root, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Base/PlayerCorner/Art/FreeCamEye.png"), Middle, new Vector2(0f, -60f), Vector2.one * 300f, Color.white);
            RectTransform clock = Rect("Clock", root, new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(760f, 34f));
            Image back = Pill("Back", clock, Middle, Vector2.zero, new Vector2(760f, 34f), Ink);
            Image track = Pill("Track", back.transform, Middle, Vector2.zero, new Vector2(748f, 22f), new Color(0.3f, 0.28f, 0.42f));
            track.gameObject.AddComponent<Mask>();
            Image fill = Picture("Fill", track.transform, null, Middle, Vector2.zero, Vector2.zero, Color.white);
            Stretch(fill.rectTransform);
            TextMeshProUGUI seconds = Text("Seconds", clock, Middle, new Vector2(-440f, 6f), 84f);

            Image retry = Picture("Retry", root, WalkIcon("KeySpace"), new Vector2(0.5f, 0f), new Vector2(0f, 90f), Vector2.one * 210f, Color.white);
            Picture("Icon", retry.transform, WalkIcon("Again"), Middle, Vector2.zero, Vector2.one * 60f, Color.white);
            Image flash = Picture("Flash", root, null, Middle, Vector2.zero, Vector2.zero, new Color(1f, 0.98f, 0.92f));
            Stretch(flash.rectTransform);

            var hud = root.gameObject.AddComponent<ColorMemoryHud>();
            Set(hud, ("rounds", rounds), ("eye", Group(eye)), ("clock", Group(clock)), ("flash", Group(flash)), ("clockFill", fill.rectTransform), ("clockImage", fill), ("seconds", seconds), ("count", AddCount(root)), ("retry", retry.gameObject));
            return hud;
        }

        private static HorseRaceIntro BuildIntro(Object channel, Transform game)
        {
            Transform canvas = Canvas("Intro", 20);
            RectTransform tiles = Rect("Tiles", canvas, Middle, Vector2.zero, Vector2.zero);
            Stretch(tiles);
            TextMeshProUGUI text = Text("Title", canvas, Middle, new Vector2(0f, 60f), 210f);
            text.text = "색깔 맞추기!";
            text.color = Yellow;
            var intro = canvas.gameObject.AddComponent<HorseRaceIntro>();
            Object Sound(string name) => AssetDatabase.LoadAssetAtPath<Object>($"{Race}Data/{name}.asset");
            Set(intro, ("tileRoot", tiles), ("title", text.rectTransform), ("titleGroup", Group(text)), ("soundChannel", channel), ("hitSound", Sound("Intro_Hit")), ("riseSound", Sound("Intro_Rise")), ("titleSound", Sound("Intro_Title")));
            var serialized = new SerializedObject(intro);
            serialized.FindProperty("returnPosition").vector3Value = new Vector3(8f, 7f, -6f);
            serialized.FindProperty("returnLookAt").vector3Value = new Vector3(0f, 3f, 4f);
            SerializedProperty shots = serialized.FindProperty("shots");
            shots.arraySize = 0;
            // 내 자리, 발판, 화면 순으로 보여 준다.
            Shot(shots, "내 얼굴", true, new Vector3(1.1f, 1.5f, 3.4f), new Vector3(-0.85f, 1.15f, 0f), new Vector3(-0.3f, 0f, 0f), 6f, 32f, new RectInt(0, 0, 8, 9));
            Shot(shots, "발판", true, new Vector3(-0.6f, 5.6f, -2.2f), new Vector3(-2.2f, 0.3f, 0f), new Vector3(0.5f, 0f, 0f), -8f, 46f, new RectInt(8, 0, 8, 9));
            Shot(shots, "화면", false, new Vector3(-3.5f, 1.2f, -3f), new Vector3(0f, 5.2f, 9f), new Vector3(0.7f, 0.3f, 0f), 5f, 52f, new RectInt(0, 3, 16, 3), new RectInt(0, 1, 16, 7));
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return intro;
        }

        private static void Shot(SerializedProperty shots, string name, bool fromSeat, Vector3 position, Vector3 lookAt, Vector3 drift, float roll, float fov, params RectInt[] windows)
        {
            SerializedProperty shot = shots.GetArrayElementAtIndex(shots.arraySize++);
            shot.FindPropertyRelative("name").stringValue = name;
            shot.FindPropertyRelative("fromFirstSeat").boolValue = fromSeat;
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

        /// <summary>입장 창. 건강걷기의 것을 복사해 말과 그림만 바꾼다.</summary>
        public static void BuildEntry()
        {
            CheckNotPlaying();
            string path = Base + "ColorMemoryEntry.prefab";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CopyAsset(Walk + "HealthWalkEntry.prefab", path);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            var panel = new SerializedObject(root.GetComponent<HealthWalkEntryPanel>());
            panel.FindProperty("waitingPrompt").stringValue = "색깔 맞추기?";
            panel.ApplyModifiedPropertiesWithoutUndo();
            Transform paper = root.transform.Find("Popup/Card/Paper");
            paper.Find("Art").GetComponent<RawImage>().texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Base + "UI/Entry.png");
            paper.Find("Question").GetComponent<TextMeshProUGUI>().text = "색깔 맞추기";
            root.name = "ColorMemoryEntry";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        /// <summary>열려 있는 보드 씬에 BoardColorMemory를 더한다. 씬은 저장하지 않는다.</summary>
        public static void ConnectBoard()
        {
            CheckNotPlaying();
            var race = Object.FindAnyObjectByType<BoardHorseRace>(FindObjectsInactive.Include);
            if (race == null) throw new InvalidOperationException("Test_BoardMap을 연 뒤에 실행합니다.");
            if (Object.FindAnyObjectByType<BoardColorMemory>(FindObjectsInactive.Include) != null) throw new InvalidOperationException("이미 연결되어 있습니다.");

            var bridge = new GameObject("BoardColorMemory", typeof(Unity.Netcode.NetworkObject), typeof(BoardColorMemory));
            SceneManager.MoveGameObjectToScene(bridge, race.gameObject.scene);
            var entry = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Base + "ColorMemoryEntry.prefab"), bridge.transform);
            var source = new SerializedObject(race);
            SerializedProperty paused = source.FindProperty("pausedOnBoard");
            Set(bridge.GetComponent<BoardColorMemory>(), ("board", source.FindProperty("board").objectReferenceValue), ("panel", entry.GetComponent<HealthWalkEntryPanel>()),
                ("pausedOnBoard", Enumerable.Range(0, paused.arraySize).Select(i => paused.GetArrayElementAtIndex(i).objectReferenceValue).ToArray()));
            EditorSceneManager.MarkSceneDirty(bridge.scene);

            if (EditorBuildSettings.scenes.All(scene => scene.path != ColorMemoryBuilder.ScenePath))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(ColorMemoryBuilder.ScenePath, true)).ToArray();
        }

        // ---------- 부품 ----------

        private static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Base}Models/{name}.mat");
        private static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Base}Audio/{name}.wav");
        private static Sprite WalkIcon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Walk}UI/{name}.png");
        private static Material OutlinedText() => AssetDatabase.LoadAssetAtPath<Material>(Walk + "UI/Text_Outline.mat");

        private static AudioSource Source(Transform parent, string name, float volume)
        {
            var source = new GameObject(name, typeof(AudioSource)).GetComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            return source;
        }

        private static TextMeshPro WorldText(string name, Transform parent, string text, float size)
        {
            var label = new GameObject(name, typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            label.transform.SetParent(parent, false);
            label.rectTransform.sizeDelta = new Vector2(5f, 1.4f);
            label.font = font;
            label.fontSharedMaterial = OutlinedText();
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = text;
            return label;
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

        private static TextMeshProUGUI Text(string name, Transform parent, Vector2 anchor, Vector2 position, float size)
        {
            var label = Rect(name, parent, anchor, position, new Vector2(1500f, size * 1.4f)).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSharedMaterial = OutlinedText();
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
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
