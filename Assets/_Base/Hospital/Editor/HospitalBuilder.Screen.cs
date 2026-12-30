using System;
using System.Linq;
using HaemulBibim.Board;
using HaemulBibim.HealthWalk;
using HorseRace;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HaemulBibim.Hospital.EditorTools
{
    /// <summary>탈출 화면과 입장 창, 보드 연결을 만든다.</summary>
    public static partial class HospitalBuilder
    {
        private static readonly Vector2 Middle = new(0.5f, 0.5f), Bottom = new(0.5f, 0f), Top = new(0.5f, 1f), BottomLeft = Vector2.zero, TopLeft = new(0f, 1f);
        private static readonly Color Dark = new(0.03f, 0.04f, 0.045f, 0.72f);

        private static HospitalHud BuildHud()
        {
            Transform root = Canvas("HospitalCanvas", 10);
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Image danger = Picture("Danger", root, WalkIcon("Vignette"), Middle, Vector2.zero, Vector2.zero, new Color(0.75f, 0.02f, 0.03f, 0.55f));
            Stretch(danger.rectTransform);
            RectTransform waves = Rect("Ripples", root, Middle, Vector2.zero, Vector2.zero);
            Stretch(waves);
            var ripples = new Image[12];

            // 가운데 위: 남은 시간, 모은 퓨즈, 출구
            RectTransform play = Rect("Play", root, Middle, Vector2.zero, Vector2.zero);
            Stretch(play);
            TextMeshProUGUI timer = Text("Timer", play, Top, new Vector2(0f, -62f), 84f);
            RectTransform row = Rect("Goal", play, Top, new Vector2(0f, -146f), new Vector2(520f, 64f));
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var fuses = new Image[4];
            for (int i = 0; i < 4; i++) fuses[i] = Picture("Fuse_" + (i + 1), row, Icon("Fuse"), Middle, Vector2.zero, new Vector2(40f, 56f));
            Image exit = Picture("Exit", row, Icon("Exit"), Middle, Vector2.zero, Vector2.one * 60f);

            // 왼쪽 위: 사람들. 다치면 쓰러진 그림이 되고, 구해지는 만큼 둘레가 찬다
            var rows = new RectTransform[4];
            var faces = new Image[4];
            var helpRings = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                rows[i] = Rect("Person_" + (i + 1), play, TopLeft, new Vector2(140f, -58f), new Vector2(200f, 60f));
                faces[i] = Picture("Face", rows[i], Icon("Person"), Middle, new Vector2(-72f, 0f), Vector2.one * 52f);
                helpRings[i] = Radial("Help", rows[i], new Vector2(-72f, 0f), 66f);
            }

            // 가운데 아래: 숨기·뒤지기, 스태미나, 덮치기
            RectTransform use = Rect("Use", play, Bottom, new Vector2(0f, 250f), new Vector2(240f, 110f));
            Image useKey = Key(use, "E", new Vector2(-64f, 0f), 84f);
            Image useRing = Radial("Ring", use, new Vector2(52f, 0f), 130f);
            Image useIcon = Picture("Icon", use, Icon("Hide"), Middle, new Vector2(52f, 0f), Vector2.one * 92f);
            RectTransform stamina = Rect("Stamina", play, Bottom, new Vector2(0f, 74f), new Vector2(420f, 40f));
            Pill("Back", stamina, new Vector2(20f, 0f), new Vector2(360f, 18f), new Color(0f, 0f, 0f, 0.6f));
            Image fill = Picture("Fill", stamina, WalkIcon("Bar"), Middle, new Vector2(20f, 0f), new Vector2(352f, 10f));
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            Picture("Icon", stamina, Icon("Stamina"), Middle, new Vector2(-190f, 0f), Vector2.one * 44f);
            RectTransform claw = Rect("Claw", play, Bottom, new Vector2(-80f, 104f), Vector2.one * 130f);
            Picture("Back", claw, Icon("Claw"), Middle, Vector2.zero, Vector2.one * 118f, new Color(1f, 1f, 1f, 0.18f));
            Image clawFill = Picture("Fill", claw, Icon("Claw"), Middle, Vector2.zero, Vector2.one * 118f);
            clawFill.type = Image.Type.Filled;
            clawFill.fillMethod = Image.FillMethod.Vertical;
            RectTransform trap = Rect("Trap", play, Bottom, new Vector2(80f, 104f), Vector2.one * 130f);
            Picture("Back", trap, Icon("Trap"), Middle, Vector2.zero, Vector2.one * 118f, new Color(1f, 1f, 1f, 0.18f));
            Image trapFill = Picture("Fill", trap, Icon("Trap"), Middle, Vector2.zero, Vector2.one * 118f);
            trapFill.type = Image.Type.Filled;
            trapFill.fillMethod = Image.FillMethod.Vertical;
            TextMeshProUGUI trapWait = Text("Wait", trap, Middle, Vector2.zero, 56f);

            RectTransform personKeys = Rect("Keys_Person", play, BottomLeft, new Vector2(120f, 84f), Vector2.zero);
            RectTransform monsterKeys = Rect("Keys_Monster", play, BottomLeft, new Vector2(120f, 84f), Vector2.zero);
            (string key, string icon)[] forPerson = { ("Shift", "Stamina"), ("E", "Hide"), ("F", "Light") }, forMonster = { ("좌클릭", "Claw"), ("우클릭", "Trap"), ("E", "Locker") };
            for (int i = 0; i < forPerson.Length; i++) KeyLine(personKeys, forPerson[i].key, forPerson[i].icon, i);
            for (int i = 0; i < forMonster.Length; i++) KeyLine(monsterKeys, forMonster[i].key, forMonster[i].icon, i);

            RectTransform watch = Rect("Watch", root, Bottom, new Vector2(0f, 90f), new Vector2(520f, 84f));
            Pill("Back", watch, Vector2.zero, new Vector2(440f, 78f), Dark);
            Picture("Icon", watch, Icon("Watch"), Middle, new Vector2(-160f, 0f), Vector2.one * 64f);
            TextMeshProUGUI watchName = Text("Name", watch, Middle, new Vector2(36f, 0f), 42f);
            Fit(watchName, new Vector2(300f, 66f));

            // 전환
            Image cover = Picture("Cover", root, null, Middle, Vector2.zero, Vector2.zero, Color.black);
            Stretch(cover.rectTransform);
            // 괴물이 눈을 감고 기다리는 동안에도 소리의 물결은 보여야 한다.
            waves.SetAsLastSibling();
            for (int i = 0; i < ripples.Length; i++) ripples[i] = Picture("Ripple_" + (i + 1), waves, Icon("Ring"), Middle, Vector2.zero, Vector2.one * 250f);
            TextMeshProUGUI countdown = Text("Countdown", root, Middle, Vector2.zero, 260f);
            countdown.color = new Color(1f, 0.2f, 0.14f);
            RectTransform role = Rect("Role", root, Middle, Vector2.zero, new Vector2(900f, 700f));
            Image roleIcon = Picture("Icon", role, Icon("Person"), Middle, new Vector2(0f, 70f), Vector2.one * 330f);
            RectTransform roleMonster = Rect("Monster", role, Middle, new Vector2(0f, -190f), new Vector2(700f, 120f));
            Picture("Icon", roleMonster, Icon("Monster"), Middle, new Vector2(-150f, 0f), Vector2.one * 110f, new Color(1f, 0.3f, 0.25f));
            TextMeshProUGUI roleName = Text("Name", roleMonster, Middle, new Vector2(75f, 0f), 62f);
            Fit(roleName, new Vector2(320f, 90f));
            Image flash = Picture("Flash", root, null, Middle, Vector2.zero, Vector2.zero, Color.white);
            Stretch(flash.rectTransform);

            // 머리 위의 보상
            var rewards = new RectTransform[4];
            var money = new TextMeshProUGUI[4];
            var health = new TextMeshProUGUI[4];
            for (int i = 0; i < 4; i++)
            {
                rewards[i] = Rect("Reward_" + (i + 1), root, Middle, Vector2.zero, new Vector2(10f, 10f));
                var stack = rewards[i].gameObject.AddComponent<VerticalLayoutGroup>();
                stack.spacing = 6f;
                stack.childAlignment = TextAnchor.LowerCenter;
                stack.childControlWidth = stack.childControlHeight = stack.childForceExpandWidth = stack.childForceExpandHeight = false;
                health[i] = Chip(rewards[i], "Health", "Heart", new Color(1f, 0.4f, 0.42f));
                money[i] = Chip(rewards[i], "Money", "Coin", new Color(1f, 0.82f, 0.3f));
            }
            Image retry = Picture("Retry", root, WalkIcon("KeySpace"), Bottom, new Vector2(0f, 90f), Vector2.one * 210f);
            Picture("Icon", retry.transform, WalkIcon("Again"), Middle, Vector2.zero, Vector2.one * 60f);

            var hud = root.gameObject.AddComponent<HospitalHud>();
            Set(hud, ("play", Group(play)), ("personKeys", Group(personKeys)), ("monsterKeys", Group(monsterKeys)), ("use", Group(use)), ("stamina", Group(stamina)), ("claw", Group(claw)), ("trap", Group(trap)), ("watch", Group(watch)),
                ("danger", Group(danger)), ("cover", Group(cover)), ("flash", Group(flash)), ("role", Group(role)), ("exitIcon", exit), ("staminaFill", fill), ("useIcon", useIcon), ("useRing", useRing), ("useKey", useKey.gameObject), ("trapFill", trapFill), ("trapWait", trapWait), ("helpSprite", Icon("Help")), ("trapSprite", Icon("Trap")), ("downSprite", Icon("Down")), ("clawFill", clawFill), ("roleIcon", roleIcon),
                ("fuses", fuses), ("ripples", ripples), ("hideSprite", Icon("Hide")), ("leaveSprite", Icon("Watch")), ("searchSprite", Icon("Locker")), ("monsterSprite", Icon("Monster")), ("personSprite", Icon("Person")),
                ("exitSprite", Icon("Exit")), ("timer", timer), ("watchName", watchName), ("roleName", roleName), ("countdown", countdown), ("roleMonster", roleMonster.gameObject), ("retry", retry.gameObject),
                ("rows", rows), ("faces", faces), ("helpRings", helpRings), ("rewards", rewards), ("moneyLabels", money), ("healthLabels", health));
            return hud;
        }

        private static void KeyLine(Transform parent, string key, string icon, int index)
        {
            Key(parent, key, new Vector2(0f, index * 82f), 64f);
            Picture("Icon", parent, Icon(icon), Middle, new Vector2(118f, index * 82f), Vector2.one * 58f);
        }

        // 둘레를 따라 차오르는 고리
        private static Image Radial(string name, Transform parent, Vector2 position, float size)
        {
            Image ring = Picture(name, parent, Icon("Halo"), Middle, position, Vector2.one * size, new Color(0.36f, 1f, 0.6f));
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ring.fillAmount = 0f;
            return ring;
        }

        private static Image Key(Transform parent, string label, Vector2 position, float size)
        {
            float width = label.Length > 1 ? size * 2f : size;
            Image cap = Pill("Key", parent, position, new Vector2(width, size), new Color(0.95f, 0.95f, 0.92f));
            TextMeshProUGUI text = Text("Label", cap.transform, Middle, Vector2.zero, size * 0.5f);
            text.fontSharedMaterial = font.material;
            text.color = new Color(0.08f, 0.09f, 0.1f);
            text.text = label;
            return cap;
        }

        private static TextMeshProUGUI Chip(Transform parent, string name, string icon, Color color)
        {
            Image chip = Pill(name, parent, Vector2.zero, new Vector2(210f, 74f), Dark);
            Picture("Icon", chip.transform, Icon(icon), Middle, new Vector2(-62f, 0f), Vector2.one * 50f, color);
            return Text("Amount", chip.transform, Middle, new Vector2(30f, 0f), 50f);
        }

        // ---------- 보드 연결 ----------

        /// <summary>건강걷기의 입장 팝업을 본떠 만든다. 그림은 미리 UI/Entry.png에 저장해 둔다.</summary>
        public static void BuildEntry()
        {
            CheckNotPlaying();
            // 이미 있으면 덮어써서 보드 씬의 연결(guid)을 지킨다.
            GameObject root = PrefabUtility.LoadPrefabContents(Walk + "HealthWalkEntry.prefab");
            try
            {
                Transform paper = root.transform.Find("Popup/Card/Paper");
                paper.Find("Art").GetComponent<RawImage>().texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Base + "UI/Entry.png");
                paper.Find("Question").GetComponent<TextMeshProUGUI>().text = "폐병원 탈출";
                var panel = new SerializedObject(root.GetComponent<HealthWalkEntryPanel>());
                panel.FindProperty("waitingPrompt").stringValue = "폐병원 탈출?";
                panel.ApplyModifiedPropertiesWithoutUndo();
                root.name = "HospitalEntry";
                PrefabUtility.SaveAsPrefabAsset(root, EntryPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>열려 있는 보드 씬에 BoardHospital을 더하고 Hospital 씬을 빌드 목록에 넣는다. 보드 씬은 저장하지 않는다.</summary>
        public static void ConnectBoard()
        {
            CheckNotPlaying();
            var race = Object.FindAnyObjectByType<BoardHorseRace>(FindObjectsInactive.Include);
            if (race == null) throw new InvalidOperationException("Test_BoardMap을 연 뒤에 실행합니다.");
            if (Object.FindAnyObjectByType<BoardHospital>(FindObjectsInactive.Include) != null) throw new InvalidOperationException("이미 연결되어 있습니다.");

            var bridge = new GameObject("BoardHospital", typeof(Unity.Netcode.NetworkObject), typeof(BoardHospital));
            SceneManager.MoveGameObjectToScene(bridge, race.gameObject.scene);
            var entry = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(EntryPath), bridge.transform);
            var source = new SerializedObject(race);
            SerializedProperty paused = source.FindProperty("pausedOnBoard");
            Set(bridge.GetComponent<BoardHospital>(), ("board", source.FindProperty("board").objectReferenceValue), ("status", source.FindProperty("status").objectReferenceValue),
                ("panel", entry.GetComponent<HealthWalkEntryPanel>()), ("planFile", AssetDatabase.LoadAssetAtPath<TextAsset>(Base + "HospitalPlan.txt")),
                ("pausedOnBoard", Enumerable.Range(0, paused.arraySize).Select(i => paused.GetArrayElementAtIndex(i).objectReferenceValue).ToArray()));
            EditorSceneManager.MarkSceneDirty(bridge.scene);

            if (EditorBuildSettings.scenes.All(scene => scene.path != ScenePath))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(ScenePath, true)).ToArray();
        }

        // ---------- 부품 ----------

        private static void LoadFont() =>
            font = AssetDatabase.FindAssets("Recipekorea t:TMP_FontAsset", new[] { Race + "Fonts" }).Select(id => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(id))).First();

        private static Sprite Icon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Base}UI/{name}.png") ?? throw new ArgumentException(name);
        private static Sprite WalkIcon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Walk}UI/{name}.png");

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
            image.pixelsPerUnitMultiplier = image.sprite.border.x * 100f / image.sprite.pixelsPerUnit / Mathf.Min(size.y * 0.5f, 18f);
            return image;
        }

        private static TextMeshProUGUI Text(string name, Transform parent, Vector2 anchor, Vector2 position, float size)
        {
            var label = Rect(name, parent, anchor, position, new Vector2(600f, size * 1.4f)).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Walk + "UI/Text_Outline.mat");
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private static void Fit(TextMeshProUGUI label, Vector2 size)
        {
            label.rectTransform.sizeDelta = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = 20f;
            label.fontSizeMax = label.fontSize;
        }
    }
}
