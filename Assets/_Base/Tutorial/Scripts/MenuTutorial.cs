using System.Collections;
using HaemulBibim.Board;
using HaemulBibim.Menu;
using PrimeTween;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HaemulBibim.Tutorial
{
    /// <summary>
    /// 메인 메뉴의 ? 버튼과 스티브의 튜토리얼. 이 컴퓨터에서 처음 켰으면 스스로 묻는다.
    /// 씬에 두지 않아도 MainMenu가 열릴 때 저절로 만들어진다.
    /// </summary>
    public sealed class MenuTutorial : MonoBehaviour
    {
        private const string SceneName = "MainMenu", SeenKey = "HaemulBibim.TutorialSeen";
        private const float LettersPerSecond = 45f;

        private TutorialUi ui;
        private TutorialAssets assets;
        private MainMenuScreen menu;
        private GameObject opener;
        private CanvasGroup window;
        private RectTransform content, steveBody;
        private Image steve;
        private Text line, next;
        private string sentence;
        private float letters;
        private int page = -1;
        private bool asking;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Watch()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        private static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != SceneName || TutorialAssets.Load() == null) return;
            var root = new GameObject("MenuTutorial");
            SceneManager.MoveGameObjectToScene(root, scene);
            root.AddComponent<MenuTutorial>();
        }

        private IEnumerator Start()
        {
            assets = TutorialAssets.Load();
            ui = new TutorialUi(assets);
            menu = FindAnyObjectByType<MainMenuScreen>(FindObjectsInactive.Include);
            // 로딩 화면(5000)보다 아래
            RectTransform canvas = TutorialUi.Canvas(gameObject, 4000);
            BuildOpener(canvas);
            BuildWindow(canvas);

            yield return null;
            while (LoadingScreen.Current != null) yield return null;
            if (PlayerPrefs.GetInt(SeenKey, 0) != 0) yield break;
            while (!IsHome) yield return null;
            yield return new WaitForSecondsRealtime(0.4f);
            if (!window.gameObject.activeSelf) Ask();
        }

        private bool IsHome => menu == null || menu.IsHome;

        private void BuildOpener(Transform canvas)
        {
            ui.Button("Help", canvas, "?", new Vector2(-92f, 96f), Vector2.one * 116f, TutorialUi.Gold, 72, () => Open(0), out Button button, 1f);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            foreach (Image part in rect.GetComponentsInChildren<Image>())
                if (part.sprite != null)
                {
                    part.sprite = assets.circle;
                    part.type = Image.Type.Simple;
                }
            opener = rect.gameObject;
        }

        private void BuildWindow(Transform canvas)
        {
            window = ui.Dim(canvas);
            steveBody = TutorialUi.Rect("Steve", window.transform, new Vector2(-655f, -450f), new Vector2(660f, 860f));
            steveBody.pivot = new Vector2(0.5f, 0f);
            steve = ui.Picture("Body", steveBody, assets.steveThink, Vector2.zero, steveBody.sizeDelta);
            content = TutorialUi.Rect("Content", window.transform, Vector2.zero, Vector2.zero);
            window.gameObject.SetActive(false);
        }

        private void Show()
        {
            if (!window.gameObject.activeSelf)
            {
                window.gameObject.SetActive(true);
                Tween.StopAll(window);
                window.alpha = 0f;
                Tween.Alpha(window, 1f, 0.18f, useUnscaledTime: true);
                TutorialUi.Pop(steveBody, 0.05f, 0.75f);
            }
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private void Clear()
        {
            for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
            line = next = null;
        }

        private void SetPose(StevePose pose)
        {
            if (steve.sprite == assets.Steve(pose)) return;
            steve.sprite = assets.Steve(pose);
            TutorialUi.Squash(steveBody);
        }

        // ---------- 처음 온 사람에게 묻기 ----------

        private void Ask()
        {
            asking = true;
            page = -1;
            Clear();
            Show();
            steve.sprite = assets.steveThink;

            Image mark = ui.Picture("Question", content, assets.question, new Vector2(-370f, 330f), new Vector2(190f, 236f));
            TutorialUi.Pop(mark.transform, 0.3f, 0.8f);

            RectTransform card = ui.Card("Ask", content, new Vector2(265f, 30f), new Vector2(1060f, 520f), TutorialUi.Paper);
            Tail(card, new Vector2(-532f, 60f));
            ui.Label("Title", card, assets.askTitle, new Vector2(0f, 165f), new Vector2(960f, 90f), 60, TutorialUi.Coral, true);
            Speech(card, assets.askLine, new Vector2(0f, 38f), new Vector2(920f, 150f), 44, TextAnchor.MiddleCenter);
            ui.Button("Yes", card, assets.askYes, new Vector2(-225f, -145f), new Vector2(410f, 120f), TutorialUi.Gold, 42, () => Open(0), out _);
            ui.Button("No", card, assets.askNo, new Vector2(225f, -145f), new Vector2(410f, 120f), TutorialUi.Soft, 42, Close, out _);
            NameTag(card, new Vector2(-370f, 262f));
            TutorialUi.Pop(card, 0.15f, 0.7f);
        }

        // ---------- 설명 ----------

        private void Open(int index)
        {
            asking = false;
            bool first = page < 0;
            page = index;
            TutorialAssets.Page data = assets.pages[index];
            Clear();
            Show();
            SetPose(data.pose);

            RectTransform board = ui.Card("Board", content, new Vector2(275f, 136f), new Vector2(1130f, 670f), TutorialUi.Paper);
            Pictures(board, data.pictures);
            RectTransform ribbon = ui.Card("Title", board, new Vector2(0f, 336f), new Vector2(Mathf.Max(420f, data.title.Length * 58f + 120f), 104f), TutorialUi.Gold, 1.3f, 8f, 8f);
            ui.Label("Label", ribbon, data.title, new Vector2(0f, 2f), ribbon.sizeDelta, 54, TutorialUi.Ink, true);

            RectTransform bubble = ui.Card("Bubble", content, new Vector2(275f, -352f), new Vector2(1130f, 232f), Color.white);
            Tail(bubble, new Vector2(-566f, 20f));
            NameTag(bubble, new Vector2(-440f, 116f));
            Speech(bubble, data.line, new Vector2(-110f, -8f), new Vector2(800f, 180f), 38, TextAnchor.MiddleLeft);

            bool last = index == assets.pages.Length - 1;
            next = ui.Button("Next", bubble, last ? "끝!" : "▶", new Vector2(462f, -14f), new Vector2(150f, 130f), TutorialUi.Mint, last ? 48 : 60, Next, out _);
            if (index > 0) ui.Button("Back", bubble, "◀", new Vector2(338f, -14f), new Vector2(78f, 90f), TutorialUi.Soft, 34, () => Open(page - 1), out _, 1.8f);
            Dots(index);
            ui.Button("Close", board, "×", new Vector2(545f, 322f), Vector2.one * 92f, TutorialUi.Coral, 62, Close, out _);

            if (first)
            {
                TutorialUi.Pop(board, 0.1f, 0.7f);
                TutorialUi.Pop(bubble, 0.2f, 0.7f);
            }
            else
            {
                TutorialUi.Squash(board);
                TutorialUi.Squash(steveBody);
            }
        }

        private void Pictures(RectTransform board, TutorialAssets.Picture[] pictures)
        {
            int count = pictures.Length;
            if (count == 0) return;
            Sprite sample = pictures[0].sprite;
            bool wide = sample.rect.width > sample.rect.height * 1.3f;
            for (int i = 0; i < count; i++)
            {
                TutorialAssets.Picture picture = pictures[i];
                bool named = !string.IsNullOrEmpty(picture.caption);
                RectTransform item;
                if (wide)
                {
                    bool grid = count > 1;
                    Vector2 size = grid ? new Vector2(462f, 260f) : new Vector2(996f, 540f);
                    Vector2 at = grid ? new Vector2(i % 2 == 0 ? -250f : 250f, i < 2 ? 118f : -178f) : new Vector2(0f, -22f);
                    item = ui.Photo(board, picture.sprite, at, size);
                    if (named)
                    {
                        Image tag = ui.Box("Tag", item, new Vector2(0f, -size.y / 2f + 26f), new Vector2(picture.caption.Length * 30f + 60f, 50f), TutorialUi.Ink, 2.4f);
                        ui.Label("Name", tag.transform, picture.caption, Vector2.zero, tag.rectTransform.sizeDelta, 28, Color.white, true);
                    }
                }
                else
                {
                    float step = 1040f / count, width = Mathf.Min(step - 24f, 300f);
                    item = ui.Card("Item", board, new Vector2((i - (count - 1) / 2f) * step, -20f), new Vector2(width, 420f), TutorialUi.Sky, 1.5f, 7f, 8f);
                    ui.Picture("Icon", item, picture.sprite, new Vector2(0f, 42f), new Vector2(width - 40f, 270f));
                    ui.Label("Name", item, picture.caption, new Vector2(0f, -146f), new Vector2(width - 24f, 100f), 32, TutorialUi.Ink, true);
                }
                TutorialUi.Pop(item, 0.06f + i * 0.07f, 0.6f);
            }
        }

        private void Dots(int index)
        {
            for (int i = 0; i < assets.pages.Length; i++)
            {
                var dot = ui.Picture("Dot", content, assets.circle, new Vector2(275f + (i - (assets.pages.Length - 1) / 2f) * 34f, -503f), Vector2.one * (i == index ? 26f : 16f));
                dot.color = i == index ? TutorialUi.Gold : new Color(1f, 1f, 1f, 0.55f);
            }
        }

        private void NameTag(Transform card, Vector2 position)
        {
            RectTransform tag = ui.Card("Name", card, position, new Vector2(190f, 68f), TutorialUi.Mint, 1.8f, 6f, 6f);
            ui.Label("Label", tag, "스티브", new Vector2(0f, 1f), tag.sizeDelta, 34, TutorialUi.Ink, true);
        }

        // 카드 왼쪽에서 스티브 쪽으로 나온 말풍선 꼬리
        private void Tail(Transform card, Vector2 position)
        {
            Image tail = ui.Box("Tail", card, position, Vector2.one * 58f, TutorialUi.Ink, 3f);
            tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            tail.rectTransform.SetAsFirstSibling();
        }

        private void Speech(Transform card, string value, Vector2 position, Vector2 size, int fontSize, TextAnchor anchor)
        {
            sentence = value;
            letters = 0f;
            line = ui.Label("Line", card, string.Empty, position, size, fontSize, TutorialUi.Ink, false, anchor);
        }

        private void Next()
        {
            // 말이 끝나기 전에 누르면 먼저 끝까지 보여 준다.
            if (letters < sentence.Length) letters = sentence.Length;
            else if (page + 1 < assets.pages.Length) Open(page + 1);
            else Close();
        }

        private void Close()
        {
            PlayerPrefs.SetInt(SeenKey, 1);
            PlayerPrefs.Save();
            page = -1;
            asking = false;
            Tween.StopAll(window);
            window.gameObject.SetActive(false);
            Clear();
        }

        private void Update()
        {
            if (window == null) return;
            bool open = window.gameObject.activeSelf;
            if (opener.activeSelf != (IsHome && !open)) opener.SetActive(!opener.activeSelf);
            if (!open) return;

            if (line != null)
            {
                letters = Mathf.Min(sentence.Length, letters + LettersPerSecond * Time.unscaledDeltaTime);
                int count = (int)letters;
                // 아직 안 나온 글자도 자리를 차지해야 줄이 흔들리지 않는다.
                line.text = count >= sentence.Length ? sentence : $"{sentence.Substring(0, count)}<color=#00000000>{sentence.Substring(count)}</color>";
            }

            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            if (keys.escapeKey.wasPressedThisFrame) Close();
            else if (asking) return;
            else if (keys.rightArrowKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame) Next();
            else if (keys.leftArrowKey.wasPressedThisFrame && page > 0) Open(page - 1);
        }

        /// <summary>에디터와 테스트에서 화면을 바로 연다. -1이면 처음 묻는 화면이다.</summary>
        public void Preview(int index)
        {
            if (index < 0) Ask();
            else Open(index);
            letters = sentence.Length;
        }

        /// <summary>다음에 메인 메뉴에 오면 다시 처음처럼 묻게 한다.</summary>
        public static void Forget() => PlayerPrefs.DeleteKey(SeenKey);
    }
}
