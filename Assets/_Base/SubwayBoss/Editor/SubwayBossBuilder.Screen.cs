using System;
using System.IO;
using System.Linq;
using HaemulBibim.Board;
using HaemulBibim.HealthWalk;
using HorseRace;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HaemulBibim.SubwayBoss.EditorTools
{
    // 화면 그림과 HUD, 보드 연결
    public static partial class SubwayBossBuilder
    {
        private const string Ward = "Assets/_Base/Hospital/UI/";

        // ---------- 아이콘 ----------

        public static void DrawIcons()
        {
            CheckNotPlaying();
            Directory.CreateDirectory(Base + "UI");
            Color steel = new(0.86f, 0.91f, 1f), gold = new(1f, 0.8f, 0.35f);
            // 비스듬히 든 봉
            float Pole(Vector2 p) => Line(p, new Vector2(-0.62f, -0.62f), new Vector2(0.58f, 0.58f)) - 0.085f;
            Draw("Light", p => (Pole(p), Line(p, new Vector2(-0.62f, -0.62f), new Vector2(-0.3f, -0.3f)) < 0.12f ? new Color(0.92f, 0.3f, 0.26f) : steel));
            Draw("Heavy", p =>
            {
                float rays = float.MaxValue;
                foreach (float angle in new[] { -15f, 45f, 105f })
                {
                    var way = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                    rays = Mathf.Min(rays, Line(p - new Vector2(0.36f, 0.36f), way * 0.3f, way * 0.52f) - 0.075f);
                }
                float pole = Line(p, new Vector2(-0.66f, -0.66f), new Vector2(0.36f, 0.36f)) - 0.11f;
                return (Union(pole, rays), rays < pole ? gold : steel);
            });
            // 한 바퀴 도는 화살표
            Draw("Roll", p =>
            {
                float angle = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg, ring = Mathf.Abs(p.magnitude - 0.52f) - 0.1f;
                if (angle is > -20f and < 45f) ring = Mathf.Max(ring, 0.1f);
                var tip = new Vector2(0.5f, -0.02f);
                float head = Mathf.Max(Mathf.Abs(p.x - tip.x) - (p.y - tip.y + 0.42f) * 0.8f, p.y - tip.y);
                return (Union(ring, head), steel);
            });
            Draw("Lock", p =>
            {
                float ring = Mathf.Abs(p.magnitude - 0.55f) - 0.07f, dot = p.magnitude - 0.17f, ticks = float.MaxValue;
                for (int i = 0; i < 4; i++)
                {
                    var way = new Vector2(Mathf.Cos(i * Mathf.PI / 2f), Mathf.Sin(i * Mathf.PI / 2f));
                    ticks = Mathf.Min(ticks, Line(p, way * 0.55f, way * 0.8f) - 0.07f);
                }
                return (Union(Union(ring, ticks), dot), dot < ring ? new Color(1f, 0.35f, 0.28f) : steel);
            });
            Draw("Flask", p =>
            {
                float body = Box(p - new Vector2(0f, -0.2f), new Vector2(0.30f, 0.36f)) - 0.14f, neck = Box(p - new Vector2(0f, 0.42f), new Vector2(0.14f, 0.14f)), cap = Box(p - new Vector2(0f, 0.66f), new Vector2(0.2f, 0.07f)) - 0.03f;
                float cross = Union(Box(p - new Vector2(0f, -0.2f), new Vector2(0.24f, 0.075f)), Box(p - new Vector2(0f, -0.2f), new Vector2(0.075f, 0.24f)));
                return (Union(Union(body, neck), cap), cross < 0f || cap < 0f ? Color.white : new Color(0.2f, 0.72f, 0.42f));
            });
            // 왼쪽 단추, 오른쪽 단추가 눌린 마우스
            foreach ((string name, float side) in new[] { ("MouseLeft", -1f), ("MouseRight", 1f) })
                Draw(name, p =>
                {
                    float body = Box(p, new Vector2(0.18f, 0.4f)) - 0.32f;
                    bool isButton = p.y > 0.12f && p.x * side > 0.03f, isLine = Mathf.Abs(p.y - 0.12f) < 0.04f || p.y > 0.12f && Mathf.Abs(p.x) < 0.04f;
                    return (body, isLine ? Ink : isButton ? new Color(1f, 0.42f, 0.32f) : Color.white);
                });
            Draw("Dot", p => (p.magnitude - 0.32f, Color.white));
            Star();
            AssetDatabase.SaveAssets();
        }

        // 무기 끝이 번쩍일 때 쓰는 십자 별빛
        private static void Star()
        {
            var texture = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            for (int y = 0; y < IconSize; y++)
                for (int x = 0; x < IconSize; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / IconSize * 2f - 1f), v = Mathf.Abs((y + 0.5f) / IconSize * 2f - 1f), r = Mathf.Sqrt(u * u + v * v), fade = Mathf.Clamp01(1f - r);
                    float light = fade * fade * (0.012f / (u + 0.012f) + 0.012f / (v + 0.012f)) + 0.05f * fade / (r * r + 0.05f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(light)));
                }
            SaveSprite("Star", texture);
        }

        // ---------- HUD ----------

        private static readonly Vector2 Middle = new(0.5f, 0.5f), TopLeft = new(0f, 1f), Bottom = new(0.5f, 0f);

        private static FightHud BuildHud()
        {
            var canvas = new GameObject("FightCanvas", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            Transform root = canvas.transform;
            CanvasGroup Group(Component item) => item.gameObject.AddComponent<CanvasGroup>();
            Sprite help = AssetDatabase.LoadAssetAtPath<Sprite>(Ward + "Help.png"), ringSprite = AssetDatabase.LoadAssetAtPath<Sprite>(Ward + "Ring.png"), down = AssetDatabase.LoadAssetAtPath<Sprite>(Ward + "Down.png"), coin = AssetDatabase.LoadAssetAtPath<Sprite>(Ward + "Coin.png");

            Image danger = Picture("Danger", root, WalkIcon("Vignette"), Middle, Vector2.zero, Vector2.zero, new Color(0.62f, 0.02f, 0.03f, 0.5f)), hurt = Picture("Hurt", root, WalkIcon("Vignette"), Middle, Vector2.zero, Vector2.zero, new Color(0.95f, 0.08f, 0.05f, 0.75f));
            Stretch(danger.rectTransform, Vector2.zero, Vector2.one);
            Stretch(hurt.rectTransform, Vector2.zero, Vector2.one);

            RectTransform fight = Rect("Fight", root, Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(fight, Vector2.zero, Vector2.one);
            RectTransform health = Bar("Health", fight, TopLeft, new Vector2(320f, -62f), new Vector2(520f, 24f), new Color(0.80f, 0.14f, 0.15f)), stamina = Bar("Stamina", fight, TopLeft, new Vector2(250f, -92f), new Vector2(380f, 16f), new Color(0.30f, 0.66f, 0.30f));
            Image flask = Picture("Flask", fight, Icon("Flask"), new Vector2(0f, 0f), new Vector2(120f, 120f), new Vector2(120f, 120f));
            TextMeshProUGUI flasks = Label("Flasks", fight, new Vector2(0f, 0f), new Vector2(182f, 84f), 54f);
            flasks.rectTransform.sizeDelta = new Vector2(90f, 80f);

            RectTransform[] mates = Enumerable.Range(0, 3).Select(i =>
            {
                RectTransform row = Rect("Mate_" + (i + 1), fight, TopLeft, new Vector2(60f, -150f - i * 62f), Vector2.zero);
                TextMeshProUGUI name = Label("Name", row, Middle, new Vector2(150f, 0f), 27f);
                name.rectTransform.sizeDelta = new Vector2(300f, 40f);
                name.alignment = TextAlignmentOptions.Left;
                Bar("Bar", row, Middle, new Vector2(120f, -25f), new Vector2(240f, 12f), new Color(0.80f, 0.14f, 0.15f));
                Picture("Down", row, down, Middle, new Vector2(272f, -12f), new Vector2(46f, 46f), new Color(1f, 0.4f, 0.35f));
                return row;
            }).ToArray();

            // 쓰러진 자리: 고리가 다 차면 일어난다.
            RectTransform[] rescues = Enumerable.Range(0, 4).Select(i =>
            {
                RectTransform mark = Rect("Rescue_" + (i + 1), fight, Vector2.zero, Vector2.zero, new Vector2(96f, 96f));
                Picture("Back", mark, WalkIcon("Runner"), Middle, Vector2.zero, new Vector2(104f, 104f), new Color(0.10f, 0.09f, 0.14f, 0.85f));
                Image fill = Picture("Fill", mark, WalkIcon("Runner"), Middle, Vector2.zero, new Vector2(104f, 104f), new Color(0.35f, 0.95f, 0.5f));
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Radial360;
                fill.fillOrigin = (int)Image.Origin360.Top;
                fill.fillAmount = 0f;
                Picture("Icon", mark, help, Middle, Vector2.zero, new Vector2(66f, 66f));
                Key("Key", mark, new Vector2(0f, 78f), "E", 58f);
                return mark;
            }).ToArray();

            TextMeshProUGUI bossName = Label("BossName", fight, Bottom, new Vector2(-360f, 158f), 38f);
            bossName.rectTransform.sizeDelta = new Vector2(500f, 60f);
            bossName.alignment = TextAlignmentOptions.Left;
            bossName.text = "단소살인마";
            RectTransform bossHealth = Bar("BossHealth", fight, Bottom, new Vector2(0f, 122f), new Vector2(1220f, 20f), new Color(0.72f, 0.10f, 0.12f));
            TextMeshProUGUI bossDamage = Label("BossDamage", fight, Bottom, new Vector2(500f, 158f), 42f);
            bossDamage.rectTransform.sizeDelta = new Vector2(220f, 60f);
            bossDamage.alignment = TextAlignmentOptions.Right;
            bossDamage.rectTransform.pivot = new Vector2(1f, 0.5f);
            bossDamage.rectTransform.anchoredPosition = new Vector2(610f, 158f);
            Image lockMark = Picture("Lock", fight, Icon("Dot"), Vector2.zero, Vector2.zero, new Vector2(34f, 34f));

            // 처음에만 뜨는 조작 안내: 키와 그림
            RectTransform keys = Rect("Keys", fight, Bottom, new Vector2(0f, 262f), new Vector2(1300f, 100f));
            void Pair(float x, Sprite action, Action<Transform> key)
            {
                RectTransform pair = Rect("Pair", keys, Middle, new Vector2(x, 0f), new Vector2(180f, 90f));
                key(pair);
                Picture("Action", pair, action, Middle, new Vector2(50f, 0f), new Vector2(72f, 72f));
            }
            Pair(-565f, Icon("Light"), at => Picture("Mouse", at, Icon("MouseLeft"), Middle, new Vector2(-28f, 0f), new Vector2(82f, 82f)));
            Pair(-380f, Icon("Heavy"), at => Picture("Mouse", at, Icon("MouseRight"), Middle, new Vector2(-28f, 0f), new Vector2(82f, 82f)));
            Pair(-150f, Icon("Roll"), at =>
            {
                Image space = Picture("Space", at, WalkIcon("KeySpace"), Middle, new Vector2(-62f, 0f), new Vector2(150f, 150f));
                Picture("Mark", space.transform, WalkIcon("KeySpaceMark"), Middle, Vector2.zero, new Vector2(98f, 98f));
            });
            Pair(60f, Icon("Lock"), at => Key("Key", at, new Vector2(-28f, 0f), "Q", 76f));
            Pair(240f, Icon("Flask"), at => Key("Key", at, new Vector2(-28f, 0f), "R", 76f));
            Pair(420f, help, at => Key("Key", at, new Vector2(-28f, 0f), "E", 76f));

            RectTransform top = Box("LetterboxTop", root, Color.black, new Vector2(0f, 0.88f), Vector2.one), bottom = Box("LetterboxBottom", root, Color.black, Vector2.zero, new Vector2(1f, 0.12f));
            top.pivot = new Vector2(0.5f, 1f);
            bottom.pivot = new Vector2(0.5f, 0f);
            foreach (RectTransform bar in new[] { top, bottom }) bar.offsetMin = bar.offsetMax = Vector2.zero;

            TextMeshProUGUI title = Label("Title", root, Middle, new Vector2(0f, -250f), 170f);
            title.text = "단소살인마";
            title.color = new Color(0.96f, 0.93f, 0.86f);

            // 결과: 어두운 띠 위의 글자
            RectTransform result = Rect("Result", root, Middle, new Vector2(0f, 300f), Vector2.zero);
            result.anchorMin = new Vector2(0f, 0.5f);
            result.anchorMax = new Vector2(1f, 0.5f);
            result.sizeDelta = new Vector2(0f, 250f);
            result.anchoredPosition = new Vector2(0f, 330f);
            Box("Band", result, new Color(0.02f, 0.02f, 0.04f, 0.72f), Vector2.zero, Vector2.one);
            TextMeshProUGUI resultText = Label("Text", result, Middle, Vector2.zero, 150f);
            RectTransform money = Rect("Money", root, Middle, new Vector2(0f, -150f), new Vector2(400f, 110f));
            Picture("Coin", money, coin, Middle, new Vector2(-105f, 0f), new Vector2(96f, 96f));
            TextMeshProUGUI moneyText = Label("Amount", money, Middle, new Vector2(60f, 0f), 76f);
            moneyText.rectTransform.sizeDelta = new Vector2(320f, 110f);

            Image again = Picture("Again", root, WalkIcon("KeySpace"), Bottom, new Vector2(0f, 90f), new Vector2(210f, 210f));
            Picture("Icon", again.transform, WalkIcon("Again"), Middle, Vector2.zero, new Vector2(60f, 60f));
            RectTransform flash = Box("Flash", root, new Color(1f, 0.96f, 0.9f), Vector2.zero, Vector2.one);

            var hud = canvas.gameObject.AddComponent<FightHud>();
            Set(hud, ("fight", Group(fight)), ("health", health), ("stamina", stamina), ("flasks", flasks), ("flaskIcon", flask.rectTransform), ("mates", mates), ("rescues", rescues), ("bossHealth", bossHealth), ("bossDamage", bossDamage), ("lockMark", lockMark.rectTransform),
                ("keys", Group(keys)), ("hurt", Group(hurt)), ("flash", Group(flash)), ("danger", Group(danger)), ("titleGroup", Group(title)), ("title", title.rectTransform), ("resultGroup", Group(result)), ("resultText", resultText), ("moneyGroup", Group(money)), ("moneyText", moneyText),
                ("again", Group(again)), ("letterbox", new[] { top, bottom }));
            var serialized = new SerializedObject(hud);
            serialized.FindProperty("winColor").colorValue = new Color(1f, 0.83f, 0.42f);
            serialized.FindProperty("loseColor").colorValue = new Color(0.86f, 0.12f, 0.12f);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return hud;
        }

        private static RectTransform Bar(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            RectTransform bar = Rect(name, parent, anchor, position, size);
            RectTransform edge = Box("Edge", bar, new Color(0.62f, 0.56f, 0.44f, 0.9f), Vector2.zero, Vector2.one);
            edge.offsetMin = new Vector2(-3f, -3f);
            edge.offsetMax = new Vector2(3f, 3f);
            Box("Back", bar, new Color(0.06f, 0.05f, 0.08f, 1f), Vector2.zero, Vector2.one);
            Box("Ghost", bar, new Color(0.93f, 0.78f, 0.36f), Vector2.zero, Vector2.one);
            Box("Fill", bar, color, Vector2.zero, Vector2.one);
            return bar;
        }

        private static void Key(string name, Transform parent, Vector2 position, string letter, float size)
        {
            Image key = Picture(name, parent, WalkIcon("Key"), Middle, position, new Vector2(size, size));
            TextMeshProUGUI label = Label("Letter", key.transform, Middle, new Vector2(0f, size * 0.03f), size * 0.5f);
            label.rectTransform.sizeDelta = new Vector2(size, size);
            label.text = letter;
            label.color = Ink;
            label.fontSharedMaterial = font.material;
        }

        // ---------- 보드 연결 ----------

        /// <summary>열려 있는 보드 씬에 BoardSubwayBoss를 더한다. 씬은 저장하지 않는다.</summary>
        public static BoardSubwayBoss ConnectBoard()
        {
            CheckNotPlaying();
            var race = Object.FindAnyObjectByType<BoardHorseRace>(FindObjectsInactive.Include);
            if (race == null) throw new InvalidOperationException("Test_BoardMap을 연 뒤에 실행합니다.");
            if (Object.FindAnyObjectByType<BoardSubwayBoss>(FindObjectsInactive.Include) != null) throw new InvalidOperationException("이미 연결되어 있습니다.");

            var bridge = new GameObject("BoardSubwayBoss", typeof(Unity.Netcode.NetworkObject), typeof(BoardSubwayBoss));
            SceneManager.MoveGameObjectToScene(bridge, race.gameObject.scene);
            // 드나들 때 화면을 가리는 데만 쓴다.
            var entry = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Walk + "HealthWalkEntry.prefab"), bridge.transform);
            var source = new SerializedObject(race);
            SerializedProperty paused = source.FindProperty("pausedOnBoard");

            // 달리던 기차가 터지는 불덩이, 연기, 파편
            Transform root = bridge.transform;
            Material fire = Glow("Boss_Blast", new Color(1.25f, 0.85f, 0.5f));
            ParticleSystem ball = Blast("Fire", root, 130, new Vector2(0.45f, 1.25f), new Vector2(3f, 14f), new Vector2(1f, 3.4f), -0.1f, new Color(1f, 0.6f, 0.2f), fire);
            Tint(ball, new Color(1f, 0.9f, 0.5f), new Color(1f, 0.25f, 0.06f));
            ParticleSystem smoke = Blast("Smoke", root, 34, new Vector2(1.4f, 2.8f), new Vector2(1.5f, 6f), new Vector2(0.8f, 2.6f), -0.25f, Color.white, null);
            Tint(smoke, new Color(0.85f, 0.42f, 0.2f), new Color(0.38f, 0.36f, 0.4f));
            // 불덩이가 먼저 보이고 연기가 뒤따른다.
            ParticleSystem.MainModule late = smoke.main;
            late.startDelay = 0.3f;
            ParticleSystem scraps = Blast("Scraps", root, 60, new Vector2(0.8f, 1.6f), new Vector2(8f, 20f), new Vector2(0.12f, 0.5f), 2.4f, new Color(0.34f, 0.36f, 0.42f), null);
            scraps.GetComponent<ParticleSystemRenderer>().mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            AudioSource sound = Source(root, "ExplosionSound", null, 1f);
            sound.clip = Clip("Explosion");
            sound.loop = false;

            Set(bridge.GetComponent<BoardSubwayBoss>(), ("board", source.FindProperty("board").objectReferenceValue), ("status", Object.FindAnyObjectByType<BoardPlayerStatus>(FindObjectsInactive.Include)), ("panel", entry.GetComponent<HealthWalkEntryPanel>()),
                ("explosion", new[] { ball, smoke, scraps }), ("explosionSound", sound),
                ("pausedOnBoard", Enumerable.Range(0, paused.arraySize).Select(i => paused.GetArrayElementAtIndex(i).objectReferenceValue).ToArray()));
            EditorSceneManager.MarkSceneDirty(bridge.scene);

            if (EditorBuildSettings.scenes.All(scene => scene.path != ScenePath))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(ScenePath, true)).ToArray();
            return bridge.GetComponent<BoardSubwayBoss>();
        }

        private static ParticleSystem Blast(string name, Transform root, short count, Vector2 life, Vector2 speed, Vector2 size, float gravity, Color color, Material material)
        {
            ParticleSystem blast = Burst(name, root, life, speed, size, gravity, 80f, color, material);
            ParticleSystem.EmissionModule emission = blast.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
            ParticleSystem.ShapeModule shape = blast.shape;
            shape.radius = 1.4f;
            return blast;
        }

        /// <summary>이번 판에 처음 나올 때 뜨는 안내를 더한다. 이름이 BoardSubwayBoss가 부르는 것과 같아야 뜬다.</summary>
        public static void AddGuide()
        {
            const string title = "단소살인마";
            ImportSprite(Base + "UI/Guide.png");
            var tutorial = new SerializedObject(AssetDatabase.LoadMainAssetAtPath("Assets/_Base/Tutorial/Resources/TutorialAssets.asset"));
            SerializedProperty guides = tutorial.FindProperty("guides");
            for (int i = 0; i < guides.arraySize; i++)
                if (guides.GetArrayElementAtIndex(i).FindPropertyRelative("key").stringValue == title) return;
            SerializedProperty guide = AddRow(guides);
            guide.FindPropertyRelative("key").stringValue = guide.FindPropertyRelative("title").stringValue = title;
            guide.FindPropertyRelative("line").stringValue = "지하철이 습격당했네! 힘을 합쳐 단소살인마를 쓰러뜨리게.\n공격이 닿는 순간 굴러서 피하고, 쓰러진 동료는 일으켜 주게나.";
            guide.FindPropertyRelative("picture").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(Base + "UI/Guide.png");
            SerializedProperty keys = guide.FindPropertyRelative("controls");
            (string key, string action)[] rows = { ("Space", "구르기"), ("좌클릭", "공격"), ("R", "회복"), ("E", "일으키기") };
            keys.arraySize = rows.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                keys.GetArrayElementAtIndex(i).FindPropertyRelative("key").stringValue = rows[i].key;
                keys.GetArrayElementAtIndex(i).FindPropertyRelative("action").stringValue = rows[i].action;
            }
            tutorial.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
    }
}
