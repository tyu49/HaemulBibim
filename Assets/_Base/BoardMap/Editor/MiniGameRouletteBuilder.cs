using System;
using System.Linq;
using HaemulBibim.ArmWrestle;
using HaemulBibim.ColorMemory;
using HaemulBibim.Tyu.MiniGame.BombPass;
using HaemulBibim.Tyu.MiniGame.FiveSecondTimer;
using HaemulBibim.Tyu.MiniGame.Roulette;
using HaemulBibim.Tyu.MiniGame.Ui;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HaemulBibim.Board.EditorTools
{
    /// <summary>폭탄 돌리기와 5초 감각의 화면을 만들고, 라운드 룰렛을 보드 씬에 잇는다. 필요할 때만 스크립트로 부른다.</summary>
    public static class MiniGameRouletteBuilder
    {
        private const string BombScene = "Assets/_Member/tyu/BombTag.unity", FiveScene = "Assets/_Member/tyu/TImer/FiveTimer.unity";
        private const string Race = "Assets/_Base/HorseRace/", Walk = "Assets/_Base/HealthWalk/", Arm = "Assets/_Base/ArmWrestle/", Colors = "Assets/_Base/ColorMemory/", Pictures = "Assets/_Member/tyu/Textures/MiniGame/";
        private static readonly Color Ink = new(0.13f, 0.12f, 0.2f), Yellow = new(1f, 0.82f, 0.2f);
        private static readonly Vector2 Middle = new(0.5f, 0.5f), Top = new(0.5f, 1f), Bottom = new(0.5f, 0f);

        private static TMP_FontAsset Font => AssetDatabase.FindAssets("Recipekorea t:TMP_FontAsset", new[] { Race + "Fonts" }).Select(id => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(id))).First();

        // ---------- 미니게임 화면 ----------

        /// <summary>BombTag.unity의 화면 표시만 새로 만든다.</summary>
        public static void BuildBomb() => Edit(BombScene, scene =>
        {
            var controller = Find<BombPassGameController>(scene);
            var vignette = Find<BombPassDangerVignette>(scene);
            var edge = (RawImage)new SerializedObject(vignette).FindProperty("edgeOverlayImage").objectReferenceValue;
            edge.transform.SetParent(null, false);
            Remove(scene, "BombPassCanvas", "Hud", "Intro");

            Transform root = Canvas(scene, "Hud", 10);
            edge.transform.SetParent(root, false);
            Stretch(edge.rectTransform);

            var hud = root.gameObject.AddComponent<BombTagHud>();
            var serialized = new SerializedObject(hud);
            SerializedProperty tags = serialized.FindProperty("tags");
            tags.arraySize = 4;
            RectTransform list = Row("Players", root, Top, new Vector2(0f, -58f), 20f);
            for (int i = 0; i < 4; i++)
            {
                Image pill = Pill("Player_" + (i + 1), list, new Vector2(300f, 70f), Ink);
                Image body = Pill("Body", pill.transform, new Vector2(42f, 42f), Color.white, new Vector2(-116f, 0f));
                TextMeshProUGUI label = Text("Name", pill.transform, Middle, new Vector2(22f, 0f), 34f);
                label.rectTransform.sizeDelta = new Vector2(220f, 60f);
                label.enableAutoSizing = true;
                label.fontSizeMin = 18f;
                label.fontSizeMax = 34f;
                Image bomb = Picture("Bomb", pill.transform, Icon("Assets/_Base/SchoolDance/Icons/Bomb.png"), Middle, new Vector2(-116f, 4f), Vector2.one * 84f, Color.white);
                bomb.gameObject.SetActive(false);
                SerializedProperty tag = tags.GetArrayElementAtIndex(i);
                tag.FindPropertyRelative("group").objectReferenceValue = Group(pill);
                tag.FindPropertyRelative("body").objectReferenceValue = body;
                tag.FindPropertyRelative("playerName").objectReferenceValue = label;
                tag.FindPropertyRelative("bomb").objectReferenceValue = bomb.rectTransform;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();

            TextMeshProUGUI fuse = Text("Fuse", root, Vector2.zero, Vector2.zero, 92f);
            RectTransform controls = Rect("Controls", root, Bottom, new Vector2(0f, 90f), new Vector2(700f, 160f));
            MoveKeys(controls, new Vector2(-220f, 0f), 62f);
            RectTransform run = Run(controls, new Vector2(0f, -32f), 74f);
            RectTransform slap = Slap(controls, new Vector2(190f, 0f), 170f);
            CanvasGroup stamina = Stamina(root, out Image staminaFill);
            Image flash = Flash(root);
            MiniGameRankList ranks = Ranks(root, flash);
            Set(hud, ("controller", controller), ("view", Find<Camera>(scene)), ("fuse", fuse.rectTransform), ("fuseSeconds", fuse), ("number", Number(root)), ("controls", Group(controls)),
                ("slapIcon", slap), ("runIcon", run), ("stamina", stamina), ("staminaFill", staminaFill), ("source", Source(root)), ("tiredSound", Clip(Walk + "Audio/Gasp.wav")),
                ("ranks", ranks), ("retry", Retry(root)));
            foreach (BombPassParticipant person in scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<BombPassParticipant>(true))) GaitEffects(person);


            Transform intro = Canvas(scene, "Intro", 20);
            RectTransform panel = Intro(intro, "폭탄 돌리기!", icons =>
            {
                RectTransform keys = Rect("Move", icons, Middle, new Vector2(-330f, 0f), new Vector2(300f, 200f));
                MoveKeys(keys, Vector2.zero, 92f);
                return new[] { keys, Run(icons, new Vector2(0f, -48f), 112f), Slap(icons, new Vector2(300f, 0f), 260f) };
            });
            var popup = intro.gameObject.AddComponent<BombPassIntroGuidePopup>();
            Set(popup, ("rootPanel", panel.gameObject));
            Set(controller, ("introGuidePopup", popup));
            SetFloat(controller, "introGuideDuration", 3f);
        });

        /// <summary>FiveTimer.unity의 화면 표시만 새로 만든다.</summary>
        public static void BuildFive() => Edit(FiveScene, scene =>
        {
            Remove(scene, "FiveSecondTimerCanvas", "FiveSecondTimerGuideCanvas", "Hud", "Intro");
            Transform root = Canvas(scene, "Hud", 10);
            Image press = Picture("Press", root, WalkIcon("KeySpace"), Bottom, new Vector2(0f, 110f), Vector2.one * 230f, Color.white);
            Image tied = Pill("Tied", root, Vector2.one * 270f, Yellow, new Vector2(0f, 160f));
            Picture("Icon", tied.transform, WalkIcon("Again"), Middle, Vector2.zero, Vector2.one * 190f, Color.white);
            Image flash = Flash(root);
            var hud = root.gameObject.AddComponent<FiveTimerHud>();
            Set(hud, ("controller", Find<FiveSecondTimerGameController>(scene)), ("press", Group(press)), ("pressIcon", press.rectTransform), ("number", Number(root)), ("tied", tied.rectTransform),
                ("flash", flash.GetComponent<CanvasGroup>()), ("ranks", Ranks(root, flash)));

            Transform intro = Canvas(scene, "Intro", 20);
            RectTransform panel = Intro(intro, "5초 감각!", icons => new[] { Picture("Space", icons, WalkIcon("KeySpace"), Middle, Vector2.zero, Vector2.one * 260f, Color.white).rectTransform });
            var popup = intro.gameObject.AddComponent<FiveSecondTimerIntroGuidePopup>();
            Set(popup, ("popupRoot", panel.gameObject), ("canvasGroup", Group(panel)));
            SetFloat(popup, "displayDuration", 2.6f);
        });

        // ---------- 보드 씬 ----------

        /// <summary>열려 있는 Test_BoardMap에 룰렛을 잇는다. 씬은 저장하지 않는다.</summary>
        public static void ConnectBoard()
        {
            CheckNotPlaying();
            var arm = Object.FindAnyObjectByType<BoardArmWrestle>(FindObjectsInactive.Include);
            var color = Object.FindAnyObjectByType<BoardColorMemory>(FindObjectsInactive.Include);
            if (arm == null || color == null) throw new InvalidOperationException("Test_BoardMap을 연 뒤에 실행합니다.");
            if (Object.FindAnyObjectByType<BoardMiniGames>(FindObjectsInactive.Include) != null) throw new InvalidOperationException("이미 연결되어 있습니다.");
            Scene scene = arm.gameObject.scene;

            var source = new SerializedObject(arm);
            Object board = source.FindProperty("board").objectReferenceValue;
            SerializedProperty list = source.FindProperty("pausedOnBoard");
            Object[] paused = Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();

            BoardSceneMiniGame bomb = SceneGame(scene, "BoardBombTag", board, paused, "BombTag", 1, 300f);
            BoardSceneMiniGame five = SceneGame(scene, "BoardFiveTimer", board, paused, "FiveTimer", 2, 180f);

            // 룰렛의 색과 소리 설정은 그대로 두고 F3~F5 입력만 떼어 낸다.
            var overlay = Object.FindAnyObjectByType<MiniGameRouletteOverlay>(FindObjectsInactive.Include);
            GameObject root = overlay.gameObject;
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(root);
            root.name = "BoardMiniGames";
            var look = new SerializedObject(overlay);
            look.FindProperty("labelFont").objectReferenceValue = Font;
            look.FindProperty("labelMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(Walk + "UI/Text_Outline.mat");
            look.FindProperty("popupSize").vector2Value = new Vector2(920f, 600f);
            look.ApplyModifiedPropertiesWithoutUndo();

            var games = root.AddComponent<BoardMiniGames>();
            Set(games, ("board", board), ("roulette", overlay));
            var serialized = new SerializedObject(games);
            SerializedProperty rows = serialized.FindProperty("games");
            AddGame(rows, "팔씨름 대회", Arm + "UI/Entry.png", arm);
            AddGame(rows, "기억력 시험", Colors + "UI/Entry.png", color);
            AddGame(rows, "폭탄 돌리기", Pictures + "MiniGame_BombTag.jpg", bomb);
            AddGame(rows, "5초 감각", Pictures + "MiniGame_FiveTimer.jpg", five);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);

            foreach (string path in new[] { BombScene, FiveScene })
                if (EditorBuildSettings.scenes.All(entry => entry.path != path))
                    EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(path, true)).ToArray();
        }

        /// <summary>열려 있지 않은 씬에서 예전 F3~F5 테스트 오브젝트를 지운다.</summary>
        public static void RemoveTestLoader(string path) => Edit(path, scene => Remove(scene, "BombTagAdditiveLoader"));

        private static BoardSceneMiniGame SceneGame(Scene scene, string name, Object board, Object[] paused, string sceneName, int minPlayers, float playTimeout)
        {
            var bridge = new GameObject(name, typeof(NetworkObject), typeof(BoardSceneMiniGame));
            SceneManager.MoveGameObjectToScene(bridge, scene);
            Transform canvas = Canvas(scene, "Cover", 10000);
            canvas.SetParent(bridge.transform, false);
            Image black = Picture("Black", canvas, null, Middle, Vector2.zero, Vector2.zero, Color.black);
            Stretch(black.rectTransform);
            var game = bridge.GetComponent<BoardSceneMiniGame>();
            Set(game, ("board", board), ("cover", canvas.gameObject.AddComponent<CanvasGroup>()), ("pausedOnBoard", paused));
            var serialized = new SerializedObject(game);
            serialized.FindProperty("sceneName").stringValue = sceneName;
            serialized.FindProperty("minPlayers").intValue = minPlayers;
            serialized.FindProperty("playTimeout").floatValue = playTimeout;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return game;
        }

        private static void AddGame(SerializedProperty rows, string name, string picture, MonoBehaviour game)
        {
            SerializedProperty row = rows.GetArrayElementAtIndex(rows.arraySize++);
            row.FindPropertyRelative("name").stringValue = name;
            row.FindPropertyRelative("picture").objectReferenceValue = Icon(picture);
            row.FindPropertyRelative("game").objectReferenceValue = game;
        }

        // ---------- 부품 ----------

        private static void MoveKeys(Transform parent, Vector2 center, float size)
        {
            (string letter, Vector2 at)[] keys = { ("W", new Vector2(0f, 0.52f)), ("A", new Vector2(-1.04f, -0.52f)), ("S", new Vector2(0f, -0.52f)), ("D", new Vector2(1.04f, -0.52f)) };
            foreach ((string letter, Vector2 at) in keys)
            {
                Image key = Picture("Key_" + letter, parent, WalkIcon("Key"), Middle, center + at * size, Vector2.one * size, Color.white);
                TextMeshProUGUI label = Text("Letter", key.transform, Middle, new Vector2(0f, size * 0.05f), size * 0.5f);
                label.text = letter;
                label.fontSharedMaterial = label.font.material;
                label.color = Ink;
            }
        }

        private static RectTransform Slap(Transform parent, Vector2 position, float size)
        {
            Image key = Picture("Slap", parent, WalkIcon("KeySpaceMark"), Middle, position, Vector2.one * size, Color.white);
            Picture("Fist", key.transform, Icon(Arm + "UI/Fist.png"), Middle, new Vector2(0f, size * 0.42f), Vector2.one * size * 0.5f, Color.white);
            return key.rectTransform;
        }

        private static RectTransform Run(Transform parent, Vector2 position, float size)
        {
            Image key = Picture("Run", parent, Icon(Arm + "UI/Shift.png"), Middle, position, Vector2.one * size, Color.white);
            Picture("Shoe", key.transform, Icon(Pictures + "RunShoe.png"), Middle, new Vector2(0f, size * 0.98f), Vector2.one * size * 1.1f, Color.white);
            return key.rectTransform;
        }

        private static CanvasGroup Stamina(Transform root, out Image fill)
        {
            Image back = Pill("Stamina", root, new Vector2(132f, 26f), Ink);
            fill = Pill("Fill", back.transform, new Vector2(122f, 16f), Color.white);
            // 왼쪽을 붙잡고 줄어든다.
            fill.rectTransform.pivot = fill.rectTransform.anchorMin = fill.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            fill.rectTransform.anchoredPosition = new Vector2(5f, 0f);
            return Group(back);
        }

        // 달릴 때의 흙먼지와 지쳤을 때의 땀방울. 말마다 하나씩 단다.
        private static void GaitEffects(BombPassParticipant person)
        {
            Transform old = person.transform.Find("GaitEffects");
            if (old) Object.DestroyImmediate(old.gameObject);
            Transform holder = new GameObject("GaitEffects").transform;
            holder.SetParent(person.transform, false);
            ParticleSystem dust = Particles("Dust", holder, new Vector3(0f, -0.5f, 0f), new Color(0.98f, 0.92f, 0.76f), new Vector2(0.3f, 0.7f), 30f, 0.6f, 0.9f, -0.05f);
            ParticleSystem sweat = Particles("Sweat", holder, new Vector3(0f, 0.62f, 0f), new Color(0.45f, 0.82f, 1f), new Vector2(0.18f, 0.3f), 14f, 0.65f, 3f, 1f);
            Set(person, ("runDust", dust), ("tiredSweat", sweat));
        }

        private static ParticleSystem Particles(string name, Transform parent, Vector3 position, Color color, Vector2 size, float rate, float life, float speed, float gravity)
        {
            var particles = new GameObject(name).AddComponent<ParticleSystem>();
            particles.transform.SetParent(parent, false);
            particles.transform.localPosition = position;
            particles.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystem.MainModule main = particles.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.maxParticles = 60;
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = rate;
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 40f;
            shape.radius = 0.14f;
            ParticleSystem.SizeOverLifetimeModule shrink = particles.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Walk + "Props/Walk_Dust.mat");
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return particles;
        }

        private static TextMeshProUGUI Number(Transform root)
        {
            TextMeshProUGUI number = Text("Number", root, Middle, new Vector2(0f, 60f), 340f);
            number.color = Yellow;
            return number;
        }

        private static GameObject Retry(Transform root)
        {
            Image retry = Picture("Retry", root, WalkIcon("KeySpace"), Bottom, new Vector2(0f, 90f), Vector2.one * 210f, Color.white);
            Picture("Icon", retry.transform, WalkIcon("Again"), Middle, Vector2.zero, Vector2.one * 60f, Color.white);
            return retry.gameObject;
        }

        private static Image Flash(Transform root)
        {
            Image flash = Picture("Flash", root, null, Middle, Vector2.zero, Vector2.zero, new Color(1f, 0.98f, 0.92f));
            Stretch(flash.rectTransform);
            Group(flash).alpha = 0f;
            return flash;
        }

        private static MiniGameRankList Ranks(Transform root, Image flash)
        {
            RectTransform holder = Rect("Ranks", root, Middle, new Vector2(0f, 40f), Vector2.zero);
            var ranks = holder.gameObject.AddComponent<MiniGameRankList>();
            Set(ranks, ("flash", flash.GetComponent<CanvasGroup>()), ("source", Source(holder)), ("rowSound", Clip(Colors + "Audio/Hop.wav")), ("winSound", Clip(Arm + "Audio/Slam.wav")));
            var serialized = new SerializedObject(ranks);
            SerializedProperty rows = serialized.FindProperty("rows");
            rows.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                bool first = i == 0;
                float height = first ? 170f : 104f, size = first ? 112f : 62f;
                Image back = Pill("Rank_" + (i + 1), holder, new Vector2(first ? 980f : 760f, height), Ink, new Vector2(0f, first ? 210f : 50f - (i - 1) * 124f));
                TextMeshProUGUI rank = Text("Rank", back.transform, Middle, new Vector2(first ? -340f : -270f, 0f), size);
                rank.rectTransform.sizeDelta = new Vector2(280f, height);
                rank.color = first ? Yellow : Color.white;
                Image body = Pill("Body", back.transform, Vector2.one * size * 0.8f, Color.white, new Vector2(first ? -160f : -130f, 0f));
                TextMeshProUGUI label = Text("Name", back.transform, Middle, new Vector2(first ? 160f : 130f, 0f), size);
                label.rectTransform.sizeDelta = new Vector2(first ? 520f : 420f, height);
                label.alignment = TextAlignmentOptions.Left;
                label.enableAutoSizing = true;
                label.fontSizeMin = 24f;
                label.fontSizeMax = size;
                label.color = rank.color;
                SerializedProperty row = rows.GetArrayElementAtIndex(i);
                row.FindPropertyRelative("root").objectReferenceValue = back.rectTransform;
                row.FindPropertyRelative("body").objectReferenceValue = body;
                row.FindPropertyRelative("rank").objectReferenceValue = rank;
                row.FindPropertyRelative("playerName").objectReferenceValue = label;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return ranks;
        }

        private static RectTransform Intro(Transform canvas, string title, Func<Transform, RectTransform[]> makeIcons)
        {
            RectTransform panel = Rect("Panel", canvas, Middle, Vector2.zero, Vector2.zero);
            Stretch(panel);
            TextMeshProUGUI text = Text("Title", panel, Middle, new Vector2(0f, 150f), 210f);
            text.text = title;
            text.color = Yellow;
            RectTransform icons = Rect("Icons", panel, Middle, new Vector2(0f, -190f), new Vector2(900f, 260f));
            RectTransform[] made = makeIcons(icons);
            Image flash = Flash(panel);
            var slam = panel.gameObject.AddComponent<TitleSlam>();
            Set(slam, ("title", text.rectTransform), ("titleGroup", Group(text)), ("flash", flash.GetComponent<CanvasGroup>()), ("icons", made), ("source", Source(canvas)), ("hit", Clip(Race + "Audio/Intro_Title.wav")));
            panel.gameObject.SetActive(false);
            return panel;
        }

        private static void Edit(string path, Action<Scene> change)
        {
            CheckNotPlaying();
            if (SceneManager.GetSceneByPath(path).isLoaded) throw new InvalidOperationException("다른 씬을 연 뒤에 실행합니다.");
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                change(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void Remove(Scene scene, params string[] names)
        {
            foreach (GameObject root in scene.GetRootGameObjects().Where(root => names.Contains(root.name))) Object.DestroyImmediate(root);
        }

        private static T Find<T>(Scene scene) where T : Component => scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<T>(true)).First(found => found);

        private static Sprite WalkIcon(string name) => Icon($"{Walk}UI/{name}.png");

        private static Sprite Icon(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static AudioClip Clip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);

        private static AudioSource Source(Transform parent)
        {
            var source = parent.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        private static Transform Canvas(Scene scene, string name, int order)
        {
            var canvas = new GameObject(name, typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            SceneManager.MoveGameObjectToScene(canvas.gameObject, scene);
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

        // 켜진 자식만 가운데로 모은다.
        private static RectTransform Row(string name, Transform parent, Vector2 anchor, Vector2 position, float gap)
        {
            RectTransform rect = Rect(name, parent, anchor, position, new Vector2(1800f, 80f));
            var row = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = gap;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = row.childForceExpandWidth = row.childForceExpandHeight = false;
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

        private static Image Pill(string name, Transform parent, Vector2 size, Color color, Vector2 position = default)
        {
            Image image = Picture(name, parent, WalkIcon("Bar"), Middle, position, size, color);
            image.type = Image.Type.Sliced;
            // 양 끝이 반원이 되게 한다.
            image.pixelsPerUnitMultiplier = image.sprite.border.x * 100f / image.sprite.pixelsPerUnit / (size.y * 0.5f);
            return image;
        }

        private static TextMeshProUGUI Text(string name, Transform parent, Vector2 anchor, Vector2 position, float size)
        {
            var label = Rect(name, parent, anchor, position, new Vector2(1500f, size * 1.4f)).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = Font;
            label.fontSharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Walk + "UI/Text_Outline.mat");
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

        private static void SetFloat(Component target, string name, float value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(name).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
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
