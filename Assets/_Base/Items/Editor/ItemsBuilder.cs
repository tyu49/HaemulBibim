using System;
using System.Linq;
using HaemulBibim.ArmWrestle;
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
    /// <summary>
    /// 아이템 목록, 화면 프리팹, 철창을 만들고 보드 씬에 연결한다.
    /// 프리팹을 손으로 고친 뒤에는 BuildAssets를 다시 실행하지 않는다(덮어쓴다).
    /// </summary>
    public static class ItemsBuilder
    {
        private const string Base = "Assets/_Base/Items/", UiPath = Base + "ItemsUI.prefab", CagePath = Base + "Cage.prefab", CatalogPath = Base + "ItemCatalog.asset";
        private static readonly Color Ink = new(0.07f, 0.1f, 0.16f), Paper = new(1f, 0.95f, 0.84f), Navy = new(0.1f, 0.13f, 0.22f, 0.95f), Yellow = new(1f, 0.76f, 0.16f),
            Gray = new(0.45f, 0.48f, 0.55f), Cream = new(0.93f, 0.85f, 0.7f), Slate = new(0.17f, 0.22f, 0.36f);
        private static readonly Vector2 Middle = new(0.5f, 0.5f), Top = new(0.5f, 1f), Bottom = new(0.5f, 0f);
        private static TMP_FontAsset font;

        public static void BuildAssets()
        {
            CheckNotPlaying();
            foreach (string id in AssetDatabase.FindAssets("t:Texture2D", new[] { Base + "UI" }))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(id));
                if (importer.textureType == TextureImporterType.Sprite && importer.mipmapEnabled) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
            font = AssetDatabase.FindAssets("Recipekorea t:TMP_FontAsset", new[] { "Assets/_Base/HorseRace/Fonts" }).Select(id => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(id))).First();
            BuildCatalog();
            BuildCage();
            BuildUi();
            AssetDatabase.SaveAssets();
        }

        // ---------- 아이템 목록 ----------

        private static void BuildCatalog()
        {
            if (AssetDatabase.LoadAssetAtPath<ItemCatalog>(CatalogPath)) return;
            var catalog = ScriptableObject.CreateInstance<ItemCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
            var rows = new (string name, string effect, int price, bool targeted, bool automatic)[]
            {
                ("소매치기 장갑", "상대가 가진 돈의 20%를 뺏는다", 20, true, false),
                ("감봉 통지서", "상대의 다음 수입이 25% 줄어든다", 12, true, false),
                ("한 번 더", "주사위를 굴린 뒤 다시 굴린다", 12, false, false),
                ("복권", "5만~30만을 받는다", 10, false, false),
                ("보험증", "돈을 잃을 때 한 번 막아 준다", 15, false, true),
                ("황금 돼지", "다음 수입이 2배가 된다", 10, false, false),
                ("단백질 보충제", "근력 +3", 5, false, false),
                ("영양제", "건강 +3", 5, false, false),
                ("전공 서적", "지능 +3", 5, false, false),
                ("바나나 껍질", "상대의 다음 이동이 절반이 된다", 20, true, false),
                ("방패", "상대의 아이템을 한 번 막아 준다", 15, false, true),
                ("도전장", "상대와 1대1! 이기면 +30만, 지면 -20만", 10, true, false),
                ("콜택시", "원하는 특수 건물로 바로 간다", 25, false, false),
                ("황금 주사위", "이번 주사위의 두 눈을 마음대로 정한다", 20, false, false)
            };
            var serialized = new SerializedObject(catalog);
            SerializedProperty items = serialized.FindProperty("items");
            items.arraySize = rows.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                SerializedProperty item = items.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("name").stringValue = rows[i].name;
                item.FindPropertyRelative("effect").stringValue = rows[i].effect;
                item.FindPropertyRelative("price").intValue = rows[i].price;
                item.FindPropertyRelative("targeted").boolValue = rows[i].targeted;
                item.FindPropertyRelative("automatic").boolValue = rows[i].automatic;
                item.FindPropertyRelative("icon").objectReferenceValue = Icon(((BoardItemType)i).ToString());
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- 철창 ----------

        private static void BuildCage()
        {
            var root = new GameObject("Cage");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Base + "Models/Cage.fbx"), root.transform);
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
                part.sharedMaterials = part.sharedMaterials.Select(m => m.name.Contains("Iron") ? Lit("Cage_Iron", new Color(0.62f, 0.68f, 0.8f)) : Lit("Cage_Dark", new Color(0.16f, 0.18f, 0.3f))).ToArray();
            PrefabUtility.SaveAsPrefabAsset(root, CagePath);
            Object.DestroyImmediate(root);
        }

        private static Material Lit(string name, Color color)
        {
            string path = $"{Base}Models/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.25f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // ---------- 화면 ----------

        private static void BuildUi()
        {
            var root = new GameObject("ItemsUI", typeof(RectTransform));
            // 차례 띠(10)가 가방은 덮고, 아이템 연출은 덮지 않는다.
            Transform low = Canvas("Hud", root.transform, 9), show = Canvas("Show", root.transform, 12), high = Canvas("Windows", root.transform, 150);
            BuildHud(low);
            BuildShowcase(show);
            BuildJail(high);
            BuildShop(high);
            BuildBank(high);
            BuildReward(high);
            PrefabUtility.SaveAsPrefabAsset(root, UiPath);
            Object.DestroyImmediate(root);
        }

        private static void BuildHud(Transform canvas)
        {
            var hud = canvas.gameObject.AddComponent<ItemHud>();
            RectTransform bar = Rect("Bag", canvas, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(344f, 116f));
            bar.pivot = new Vector2(0f, 0.5f);
            Box("Back", bar, Middle, Vector2.zero, bar.sizeDelta, Navy);
            ItemSlotView[] slots = Enumerable.Range(0, 3).Select(i => Slot($"Slot_{i + 1}", bar, Middle, new Vector2((i - 1) * 108f, 0f), 96f, false)).ToArray();

            RectTransform detail = Rect("Detail", canvas, new Vector2(0f, 0.5f), new Vector2(388f, 0f), new Vector2(500f, 176f));
            detail.pivot = new Vector2(0f, 0.5f);
            Stretch(Box("Edge", detail, Middle, Vector2.zero, Vector2.zero, Ink).rectTransform, 0f);
            Stretch(Box("Paper", detail, Middle, Vector2.zero, Vector2.zero, Paper).rectTransform, 9f);
            TextMeshProUGUI title = Label("Name", detail, Top, new Vector2(0f, -60f), new Vector2(460f, 60f), 44f, Ink);
            TextMeshProUGUI effect = Label("Effect", detail, Top, new Vector2(0f, -120f), new Vector2(460f, 60f), 31f, Ink);
            effect.enableAutoSizing = true;
            effect.fontSizeMin = 20f;
            effect.fontSizeMax = 31f;
            Button use = IconButton("Use", detail, Bottom, new Vector2(0f, 76f), new Vector2(230f, 104f), Yellow, "Check", 74f);
            RectTransform row = Rect("Faces", detail, Bottom, new Vector2(0f, 80f), new Vector2(460f, 130f));
            PlayerFace[] faces = Row(row, 3, 116f, 148f, false);

            RectTransform reroll = Rect("Reroll", canvas, Bottom, new Vector2(0f, 230f), new Vector2(620f, 190f));
            Stretch(Box("Edge", reroll, Middle, Vector2.zero, Vector2.zero, Ink).rectTransform, 0f);
            Stretch(Box("Paper", reroll, Middle, Vector2.zero, Vector2.zero, Paper).rectTransform, 9f);
            TextMeshProUGUI sum = Label("Sum", reroll, Middle, new Vector2(-205f, 10f), new Vector2(170f, 130f), 104f, Ink);
            Button again = IconButton("Again", reroll, Middle, new Vector2(-15f, 12f), new Vector2(160f, 124f), Yellow, "Reroll", 104f);
            Button keep = IconButton("Keep", reroll, Middle, new Vector2(185f, 12f), new Vector2(160f, 124f), Gray, "Check", 84f);
            Image time = Picture("Time", reroll, null, Bottom, new Vector2(-280f, 26f), new Vector2(560f, 12f));
            time.color = Yellow;
            time.rectTransform.pivot = new Vector2(0f, 0.5f);

            EffectBadges[] badges = Enumerable.Range(0, 4).Select(slot => Badges(slot, canvas)).ToArray();
            Set(hud, ("bar", bar), ("slots", slots), ("detail", detail), ("detailName", title), ("detailEffect", effect), ("useButton", use), ("faceRow", row), ("faces", faces),
                ("reroll", reroll), ("rerollSum", sum), ("rerollButton", again), ("keepButton", keep), ("rerollTime", time), ("badges", badges));
        }

        /// <summary>모서리의 돈 표시 바로 옆에 붙는다. 자리는 ItemHud가 맞춘다.</summary>
        private static EffectBadges Badges(int slot, Transform canvas)
        {
            bool left = slot % 2 == 0, top = slot < 2;
            var corner = new Vector2(left ? 0f : 1f, top ? 1f : 0f);
            RectTransform row = Rect($"Effects_{slot + 1}", canvas, corner, new Vector2(left ? 292f : -292f, top ? -408f : 408f), new Vector2(300f, 72f));
            row.pivot = new Vector2(left ? 0f : 1f, 0.5f);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f;
            layout.childAlignment = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            layout.reverseArrangement = !left;
            GameObject Badge(string icon)
            {
                Image back = Box(icon, row, Middle, Vector2.zero, Vector2.one * 70f, Navy);
                Picture("Icon", back.transform, Icon(icon), Middle, Vector2.zero, Vector2.one * 56f);
                return back.gameObject;
            }
            GameObject jail = Badge("Bars");
            TextMeshProUGUI turns = Label("Turns", jail.transform, new Vector2(1f, 0f), new Vector2(-8f, 12f), new Vector2(50f, 50f), 44f, Color.white, true);
            var badges = row.gameObject.AddComponent<EffectBadges>();
            Set(badges, ("jail", jail), ("jailTurns", turns), ("payCut", Badge("PayCut")), ("goldenPig", Badge("GoldenPig")), ("banana", Badge("Banana")));
            return badges;
        }

        private static void BuildShowcase(Transform canvas)
        {
            RectTransform band = Rect("Showcase", canvas, Middle, new Vector2(0f, 235f), new Vector2(1060f, 230f));
            Box("Back", band, Middle, Vector2.zero, band.sizeDelta, Navy);
            PlayerFace from = Face("From", band, Middle, Vector2.zero, 168f), to = Face("To", band, Middle, Vector2.zero, 168f);
            Image burst = Picture("Burst", band, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Base/HealthWalk/UI/Medal.png"), Middle, Vector2.zero, Vector2.one * 300f);
            burst.color = Yellow;
            Image guard = Picture("Guard", band, Icon("Shield"), Middle, new Vector2(330f, 0f), Vector2.one * 190f);
            Image item = Picture("Item", band, Icon("Banana"), Middle, Vector2.zero, Vector2.one * 150f);
            TextMeshProUGUI amount = Label("Amount", band, Middle, Vector2.zero, new Vector2(420f, 120f), 84f, Color.white, true);
            var show = canvas.gameObject.AddComponent<ItemShowcase>();
            Set(show, ("canvas", canvas.GetComponent<Canvas>()), ("band", band), ("from", from), ("to", to), ("item", item), ("guard", guard), ("burst", burst.rectTransform), ("amount", amount),
                ("savings", Icon("Savings")), ("loan", Icon("Loan")));
            Notice(canvas, "ShopNotice", "Bag");
            Notice(canvas, "BankNotice", "Bank");
        }

        private static void Notice(Transform canvas, string name, string icon)
        {
            RectTransform holder = Rect(name, canvas, Bottom, new Vector2(0f, 150f), new Vector2(430f, 170f));
            RectTransform root = Rect("Root", holder, Middle, Vector2.zero, holder.sizeDelta);
            Box("Back", root, Middle, Vector2.zero, root.sizeDelta, Navy);
            PlayerFace face = Face("Face", root, Middle, new Vector2(-125f, 0f), 124f);
            Picture("Icon", root, Icon(icon), Middle, new Vector2(20f, 0f), Vector2.one * 118f);
            TextMeshProUGUI timer = Label("Timer", root, Middle, new Vector2(145f, 0f), new Vector2(120f, 80f), 60f, Color.white);
            Set(holder.gameObject.AddComponent<FacilityNotice>(), ("root", root), ("face", face), ("timer", timer));
        }

        private static void BuildJail(Transform canvas)
        {
            CanvasGroup dim = Dim("Jail", canvas);
            RectTransform wheel = Rect("Wheel", dim.transform, Middle, Vector2.zero, new Vector2(1000f, 460f));
            Image me = Box("Me", wheel, Middle, new Vector2(-240f, 0f), Vector2.one * 380f, Slate), other = Box("Other", wheel, Middle, new Vector2(240f, 0f), Vector2.one * 380f, Slate);
            Box("Inner", me.transform, Middle, Vector2.zero, Vector2.one * 340f, Paper).gameObject.AddComponent<Mask>();
            Box("Inner", other.transform, Middle, Vector2.zero, Vector2.one * 340f, Paper);
            Transform inside = me.transform.Find("Inner");
            PlayerFace face = Face("Face", inside, Middle, new Vector2(0f, 6f), 250f);
            Image bars = Bars(inside, 340f);
            Picture("Icon", other.transform, Icon("Point"), Middle, Vector2.zero, Vector2.one * 280f);

            RectTransform row = Rect("Faces", dim.transform, Middle, Vector2.zero, new Vector2(1000f, 330f));
            PlayerFace[] faces = Row(row, 3, 250f, 320f);
            // 얼굴의 둥근 마스크 안에서 떨어진다.
            RectTransform[] faceBars = faces.Select(f => Bars(f.transform.Find("Mask"), 215f).rectTransform).ToArray();
            RectTransform waiting = Rect("Waiting", row, Middle, new Vector2(0f, 250f), Vector2.one * 170f);
            Picture("Icon", waiting, Icon("Clock"), Middle, Vector2.zero, Vector2.one * 130f);
            TextMeshProUGUI timer = Label("Timer", row, Middle, new Vector2(0f, -215f), new Vector2(200f, 90f), 66f, Color.white, true);
            waiting.gameObject.AddComponent<LayoutElement>().ignoreLayout = timer.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Set(canvas.gameObject.AddComponent<JailPanel>(), ("dim", dim), ("wheel", wheel), ("sides", new Object[] { me.rectTransform, other.rectTransform }), ("frames", new Object[] { me, other }),
                ("actorFace", face), ("bars", bars), ("row", row), ("faces", faces), ("faceBars", faceBars), ("waiting", waiting), ("timer", timer));
        }

        private static Image Bars(Transform parent, float size)
        {
            Image bars = Picture("Bars", parent, null, Middle, Vector2.zero, Vector2.one * size);
            bars.color = Color.clear;
            for (int i = 0; i < 5; i++)
            {
                float x = (i - 2) * size * 0.206f;
                Picture("Bar", bars.transform, null, Middle, new Vector2(x, 0f), new Vector2(size * 0.076f, size * 1.06f)).color = Ink;
                Picture("Shine", bars.transform, null, Middle, new Vector2(x - size * 0.009f, 0f), new Vector2(size * 0.03f, size * 1.06f)).color = new Color(0.75f, 0.81f, 0.93f);
            }
            return bars;
        }

        private static (CanvasGroup dim, RectTransform card, TextMeshProUGUI timer, Button leave) Window(string name, Transform canvas, Vector2 size, string icon, string title)
        {
            CanvasGroup dim = Dim(name, canvas);
            RectTransform card = Box("Card", dim.transform, Middle, Vector2.zero, size, Ink).rectTransform;
            card.GetComponent<Image>().raycastTarget = true;
            Stretch(Box("Paper", card, Middle, Vector2.zero, Vector2.zero, Paper).rectTransform, 10f);
            Picture("Icon", card, Icon(icon), new Vector2(0f, 1f), new Vector2(82f, -78f), Vector2.one * 104f);
            TextMeshProUGUI label = Label("Title", card, new Vector2(0f, 1f), new Vector2(330f, -78f), new Vector2(360f, 80f), 60f, Ink);
            label.alignment = TextAlignmentOptions.Left;
            label.text = title;
            TextMeshProUGUI timer = Label("Timer", card, new Vector2(1f, 1f), new Vector2(-186f, -78f), new Vector2(120f, 70f), 46f, Gray);
            Button leave = IconButton("Leave", card, new Vector2(1f, 1f), new Vector2(-78f, -78f), new Vector2(104f, 96f), Gray, "Close", 64f);
            return (dim, card, timer, leave);
        }

        private static void BuildShop(Transform canvas)
        {
            var (dim, card, timer, leave) = Window("Shop", canvas, new Vector2(1340f, 890f), "Bag", "백화점");
            ItemSlotView[] shelf = Enumerable.Range(0, 14).Select(i =>
                Slot($"Shelf_{(BoardItemType)i}", card, new Vector2(0f, 1f), new Vector2(102f + i % 5 * 151f, -226f - i / 5 * 188f), 128f, true)).ToArray();
            Box("BagBack", card, new Vector2(0f, 0f), new Vector2(392f, 96f), new Vector2(712f, 148f), Cream);
            ItemSlotView[] bag = Enumerable.Range(0, 3).Select(i => Slot($"Mine_{i + 1}", card, new Vector2(0f, 0f), new Vector2(208f + i * 184f, 104f), 112f, true)).ToArray();

            RectTransform side = Box("Side", card, new Vector2(1f, 0.5f), new Vector2(-272f, -62f), new Vector2(476f, 700f), Cream).rectTransform;
            Image icon = Picture("Icon", side, Icon("Banana"), Top, new Vector2(0f, -166f), Vector2.one * 250f);
            TextMeshProUGUI title = Label("Name", side, Top, new Vector2(0f, -338f), new Vector2(440f, 70f), 52f, Ink), effect = Label("Effect", side, Top, new Vector2(0f, -426f), new Vector2(420f, 100f), 34f, Ink);
            effect.textWrappingMode = TextWrappingModes.Normal;
            Button deal = IconButton("Deal", side, Bottom, new Vector2(0f, 96f), new Vector2(400f, 130f), Yellow, null, 0f);
            Picture("Coin", deal.transform, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Base/PlayerCorner/Art/Coin.png"), new Vector2(0f, 0.5f), new Vector2(82f, 0f), Vector2.one * 84f);
            TextMeshProUGUI price = Label("Price", deal.transform, Middle, new Vector2(44f, 0f), new Vector2(270f, 90f), 62f, Ink);
            Set(canvas.gameObject.AddComponent<ShopPanel>(), ("dim", dim), ("card", card), ("timer", timer), ("leaveButton", leave), ("shelf", shelf), ("bag", bag), ("icon", icon), ("nameLabel", title), ("effectLabel", effect),
                ("priceLabel", price), ("dealButton", deal), ("dealImage", deal.GetComponent<Image>()));
        }

        private static void BuildBank(Transform canvas)
        {
            var (dim, card, timer, leave) = Window("Bank", canvas, new Vector2(1240f, 800f), "Bank", "은행");
            var bank = canvas.gameObject.AddComponent<BankPanel>();
            Set(bank, ("dim", dim), ("card", card), ("timer", timer), ("leaveButton", leave));
            BankSide(bank, "savings", card, -296f, "Savings", "적금", new Color(0.2f, 0.62f, 0.3f));
            BankSide(bank, "loan", card, 296f, "Loan", "대출", new Color(0.85f, 0.25f, 0.22f));
        }

        private static void BankSide(BankPanel bank, string field, Transform card, float x, string icon, string title, Color resultColor)
        {
            RectTransform side = Box(title, card, Middle, new Vector2(x, -58f), new Vector2(566f, 626f), Cream).rectTransform;
            Picture("Icon", side, Icon(icon), Top, new Vector2(-96f, -92f), Vector2.one * 140f);
            Label("Title", side, Top, new Vector2(80f, -92f), new Vector2(220f, 90f), 62f, Ink).text = title;

            RectTransform stepper = Rect("Stepper", side, Top, new Vector2(0f, -232f), new Vector2(520f, 120f));
            Button minus = IconButton("Minus", stepper, Middle, new Vector2(-198f, 0f), Vector2.one * 104f, Slate, "Minus", 60f), plus = IconButton("Plus", stepper, Middle, new Vector2(198f, 0f), Vector2.one * 104f, Slate, "Plus", 60f);
            TextMeshProUGUI amount = Label("Amount", stepper, Middle, Vector2.zero, new Vector2(270f, 100f), 72f, Ink);

            Picture("Clock", side, Icon("Clock"), Middle, new Vector2(-196f, -44f), Vector2.one * 70f);
            TextMeshProUGUI rounds = Label("Rounds", side, Middle, new Vector2(-62f, -44f), new Vector2(200f, 70f), 36f, Ink), result = Label("Result", side, Middle, new Vector2(146f, -44f), new Vector2(230f, 90f), 60f, resultColor);
            Button confirm = IconButton("Confirm", side, Bottom, new Vector2(0f, 96f), new Vector2(440f, 128f), Yellow, null, 0f);
            TextMeshProUGUI label = Label("Text", confirm.transform, Middle, Vector2.zero, new Vector2(420f, 90f), 54f, Ink);

            var serialized = new SerializedObject(bank);
            SerializedProperty target = serialized.FindProperty(field);
            foreach ((string name, Object value) in new (string, Object)[] { ("minus", minus), ("plus", plus), ("confirm", confirm), ("amount", amount), ("result", result), ("rounds", rounds), ("confirmLabel", label), ("confirmImage", confirm.GetComponent<Image>()), ("stepper", stepper.gameObject) })
                target.FindPropertyRelative(name).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildReward(Transform canvas)
        {
            CanvasGroup dim = Dim("Reward", canvas);
            Image medal = Picture("Medal", dim.transform, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Base/HealthWalk/UI/Medal.png"), Top, new Vector2(0f, -120f), Vector2.one * 180f);
            TextMeshProUGUI rank = Label("Rank", medal.transform, Middle, new Vector2(0f, 2f), new Vector2(150f, 120f), 90f, Ink);
            RewardCard[] cards = Enumerable.Range(0, 3).Select(i => Card($"Card_{i + 1}", dim.transform)).ToArray();
            RectTransform swap = Rect("Swap", dim.transform, Bottom, new Vector2(0f, 126f), new Vector2(740f, 170f));
            Box("Back", swap, Middle, Vector2.zero, swap.sizeDelta, Navy);
            ItemSlotView[] slots = Enumerable.Range(0, 3).Select(i => Slot($"Mine_{i + 1}", swap, Middle, new Vector2(-262f + i * 150f, 0f), 128f, false)).ToArray();
            Button trash = IconButton("GiveUp", swap, Middle, new Vector2(262f, 0f), new Vector2(150f, 128f), Gray, "Trash", 100f);
            TextMeshProUGUI timer = Label("Timer", dim.transform, Top, new Vector2(-180f, -120f), new Vector2(140f, 90f), 60f, Color.white, true);
            Set(canvas.gameObject.AddComponent<RewardPanel>(), ("dim", dim), ("medal", medal.rectTransform), ("medalImage", medal), ("rankLabel", rank), ("timer", timer), ("cards", cards), ("swapRow", swap), ("swapSlots", slots), ("giveUpButton", trash));
        }

        private static RewardCard Card(string name, Transform parent)
        {
            RectTransform root = Rect(name, parent, Middle, Vector2.zero, new Vector2(330f, 450f)), body = Rect("Body", root, Middle, Vector2.zero, new Vector2(330f, 450f));
            Image edge = Box("Edge", body, Middle, Vector2.zero, body.sizeDelta, Ink);
            edge.raycastTarget = true;
            GameObject back = Box("Back", body, Middle, Vector2.zero, new Vector2(306f, 426f), new Color(1f, 0.45f, 0.12f)).gameObject;
            Label("Mark", back.transform, Middle, Vector2.zero, new Vector2(300f, 300f), 220f, Color.white, true).text = "?";
            GameObject front = Box("Front", body, Middle, Vector2.zero, new Vector2(306f, 426f), Paper).gameObject;
            Image icon = Picture("Icon", front.transform, Icon("Banana"), Top, new Vector2(0f, -136f), Vector2.one * 210f);
            TextMeshProUGUI title = Label("Name", front.transform, Top, new Vector2(0f, -280f), new Vector2(290f, 56f), 42f, Ink), effect = Label("Effect", front.transform, Top, new Vector2(0f, -360f), new Vector2(276f, 90f), 28f, Ink);
            effect.textWrappingMode = TextWrappingModes.Normal;
            var button = edge.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var card = root.gameObject.AddComponent<RewardCard>();
            card.button = button;
            Set(card, ("body", body), ("edge", edge), ("icon", icon), ("front", front), ("back", back), ("nameLabel", title), ("effectLabel", effect), ("group", body.gameObject.AddComponent<CanvasGroup>()));
            return card;
        }

        // ---------- 보드 씬 연결 ----------

        /// <summary>열려 있는 보드 씬에 BoardItems를 더한다. 씬은 저장하지 않는다.</summary>
        public static void ConnectBoard()
        {
            CheckNotPlaying();
            var board = Object.FindAnyObjectByType<BoardTurnManager>(FindObjectsInactive.Include);
            if (!board) throw new InvalidOperationException("Test_BoardMap을 연 뒤에 실행합니다.");
            if (Object.FindAnyObjectByType<BoardItems>(FindObjectsInactive.Include)) throw new InvalidOperationException("이미 연결되어 있습니다.");
            var status = Object.FindAnyObjectByType<BoardPlayerStatus>(FindObjectsInactive.Include);
            var corners = Object.FindAnyObjectByType<PlayerCorners>(FindObjectsInactive.Include);

            var root = new GameObject("BoardItems", typeof(NetworkObject), typeof(BoardItems), typeof(BoardShop), typeof(BoardBank), typeof(BoardJail), typeof(JailCages));
            SceneManager.MoveGameObjectToScene(root, board.gameObject.scene);
            var ui = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(UiPath), root.transform);
            var items = root.GetComponent<BoardItems>();
            Set(items, ("board", board), ("status", status), ("corners", corners), ("catalog", AssetDatabase.LoadAssetAtPath<ItemCatalog>(CatalogPath)),
                ("miniGames", Object.FindAnyObjectByType<BoardMiniGames>(FindObjectsInactive.Include)), ("duel", Object.FindAnyObjectByType<BoardArmWrestle>(FindObjectsInactive.Include)));
            foreach ((Type type, string tile, float seconds) in new[] { (typeof(BoardShop), "백화점", 40f), (typeof(BoardBank), "은행", 40f), (typeof(BoardJail), "감옥", 60f) })
            {
                Component facility = root.GetComponent(type);
                Set(facility, ("board", board), ("status", status), ("items", items));
                var serialized = new SerializedObject(facility);
                serialized.FindProperty("tileSuffix").stringValue = tile;
                serialized.FindProperty("visitSeconds").floatValue = seconds;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            var pawns = new SerializedObject(corners).FindProperty("pawns");
            var view = new SerializedObject(Object.FindAnyObjectByType<BoardTurnView>(FindObjectsInactive.Include));
            Set(root.GetComponent<JailCages>(), ("items", items), ("followCamera", view.FindProperty("followCamera").objectReferenceValue), ("dust", view.FindProperty("landingDust").objectReferenceValue),
                ("cagePrefab", AssetDatabase.LoadAssetAtPath<GameObject>(CagePath).transform),
                ("pawns", Enumerable.Range(0, pawns.arraySize).Select(i => (Object)((Component)pawns.GetArrayElementAtIndex(i).objectReferenceValue).transform).ToArray()));

            Set(ui.GetComponentInChildren<ItemHud>(true), ("items", items));
            Set(ui.GetComponentInChildren<ItemShowcase>(true), ("items", items));
            Set(ui.GetComponentInChildren<RewardPanel>(true), ("items", items));
            Set(ui.GetComponentInChildren<ShopPanel>(true), ("shop", root.GetComponent<BoardShop>()));
            Set(ui.GetComponentInChildren<BankPanel>(true), ("bank", root.GetComponent<BoardBank>()));
            Set(ui.GetComponentInChildren<JailPanel>(true), ("jail", root.GetComponent<BoardJail>()));
            foreach (FacilityNotice notice in ui.GetComponentsInChildren<FacilityNotice>(true))
                Set(notice, ("facility", notice.name.StartsWith("Shop") ? root.GetComponent<BoardShop>() : root.GetComponent<BoardBank>()));
            EditorSceneManager.MarkSceneDirty(root.scene);
        }

        // ---------- 부품 ----------

        private static Sprite Icon(string name)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Base}UI/{name}.png");
            return sprite ? sprite : throw new ArgumentException($"그림이 없습니다: {name}");
        }

        private static Transform Canvas(string name, Transform parent, int order)
        {
            var canvas = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.transform.SetParent(parent, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas.transform;
        }

        private static CanvasGroup Dim(string name, Transform canvas)
        {
            Image dim = Picture(name, canvas, null, Middle, Vector2.zero, Vector2.zero);
            dim.color = new Color(0f, 0f, 0f, 0.5f);
            dim.raycastTarget = true;
            Stretch(dim.rectTransform, 0f);
            return dim.gameObject.AddComponent<CanvasGroup>();
        }

        private static PlayerFace[] Row(RectTransform parent, int count, float size, float spacing, bool onDark = true)
        {
            var layout = parent.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing - size;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            return Enumerable.Range(0, count).Select(i => Face($"Face_{i + 1}", parent, Middle, Vector2.zero, size, onDark)).ToArray();
        }

        private static PlayerFace Face(string name, Transform parent, Vector2 anchor, Vector2 position, float size, bool onDark = true)
        {
            RectTransform root = Rect(name, parent, anchor, position, Vector2.one * size);
            Sprite round = Icon("Circle");
            Image rim = Picture("Rim", root, round, Middle, Vector2.zero, Vector2.one * size);
            rim.raycastTarget = true;
            Image mask = Picture("Mask", root, round, Middle, Vector2.zero, Vector2.one * size * 0.86f);
            mask.color = new Color(1f, 0.93f, 0.86f);
            mask.gameObject.AddComponent<Mask>();
            var portrait = Rect("Portrait", mask.transform, Middle, new Vector2(0f, -size * 0.09f), new Vector2(size * 1.07f, size * 0.92f)).gameObject.AddComponent<RawImage>();
            portrait.raycastTarget = false;
            TextMeshProUGUI label = Label("Name", root, Bottom, new Vector2(0f, size * (onDark ? 0.06f : -0.08f)), new Vector2(size * 1.25f, size * 0.24f), size * 0.19f, onDark ? Color.white : Ink, onDark);
            label.enableAutoSizing = true;
            label.fontSizeMin = 8f;
            label.fontSizeMax = size * 0.19f;
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = rim;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var face = root.gameObject.AddComponent<PlayerFace>();
            face.button = button;
            Set(face, ("portrait", portrait), ("rim", rim), ("nameLabel", label), ("group", root.gameObject.AddComponent<CanvasGroup>()));
            return face;
        }

        private static ItemSlotView Slot(string name, Transform parent, Vector2 anchor, Vector2 position, float size, bool priced)
        {
            RectTransform root = Rect(name, parent, anchor, position, Vector2.one * size);
            Image frame = Box("Frame", root, Middle, Vector2.zero, Vector2.one * size, Slate);
            frame.raycastTarget = true;
            Stretch(Box("Inner", frame.transform, Middle, Vector2.zero, Vector2.zero, new Color(0.29f, 0.36f, 0.55f)).rectTransform, size * 0.055f);
            Image icon = Picture("Icon", frame.transform, null, Middle, Vector2.zero, Vector2.one * size * 0.78f);
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var slot = root.gameObject.AddComponent<ItemSlotView>();
            slot.button = button;
            slot.hover = root.gameObject.AddComponent<HoverArea>();
            Set(slot, ("frame", frame), ("icon", icon), ("group", root.gameObject.AddComponent<CanvasGroup>()));
            if (!priced) return slot;
            TextMeshProUGUI price = Label("Price", root, Bottom, new Vector2(0f, 6f), new Vector2(size, 50f), 36f, Color.white, true);
            Set(slot, ("price", price), ("priceRoot", price.gameObject));
            return slot;
        }

        private static Button IconButton(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color, string icon, float iconSize)
        {
            Image back = Box(name, parent, anchor, position, size, color);
            back.raycastTarget = true;
            var button = back.gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (icon != null) Picture("Icon", back.transform, Icon(icon), Middle, Vector2.zero, Vector2.one * iconSize);
            return button;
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

        private static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = -Vector2.one * inset;
        }

        private static Image Picture(string name, Transform parent, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var image = Rect(name, parent, anchor, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = sprite;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>다른 창과 같은 둥근 네모</summary>
        private static Image Box(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            Image image = Picture(name, parent, AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"), anchor, position, size);
            image.preserveAspect = false;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 0.25f;
            image.color = color;
            return image;
        }

        private static TextMeshProUGUI Label(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 box, float size, Color color, bool outlined = false)
        {
            var label = Rect(name, parent, anchor, position, box).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            if (outlined) label.fontSharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Base/HealthWalk/UI/Text_Outline.mat");
            label.fontSize = size;
            label.color = color;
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
