using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 내 모서리 옆의 작은 버튼 두 개(말풍선, 이모트)와 말풍선 문구 목록, 말한 사람의 모서리 옆에 뜨는 말풍선.
    /// 단축키 V(말풍선)와 B(이모트)도 그대로 쓴다.
    /// PlayerCorners가 실행 중에 붙이므로 씬에서 연결할 것이 없다. 이모트 목록(B키)과는 한 번에 하나만 열린다.
    /// </summary>
    public sealed class BoardSpeechPanel : MonoBehaviour
    {
        private const float RowHeight = 62f, RowGap = 6f, Width = 330f, Padding = 12f, Header = 44f;
        private const float ButtonSize = 54f, ButtonGap = 8f, ButtonInset = 14f;

        private static BoardSpeechPanel current;
        public static bool IsOpen => current && current.open;

        private readonly SpeechBubble[] bubbles = new SpeechBubble[4];
        private readonly Vector3[] edge = new Vector3[4];
        private BoardTurnManager manager;
        private PlayerCorner[] corners;
        private EmotePanel emotes;
        private Canvas canvas;
        private RectTransform list, speechButton, emoteButton;
        private bool open;
        private float shown;

        public void Bind(BoardTurnManager board, PlayerCorner[] playerCorners)
        {
            manager = board;
            corners = playerCorners;
            canvas = corners[0].GetComponentInParent<Canvas>(true);
            emotes = FindAnyObjectByType<EmotePanel>(FindObjectsInactive.Include);
            Transform parent = corners[0].transform.parent;
            for (int slot = 0; slot < bubbles.Length; slot++)
                bubbles[slot] = SpeechBubble.Create(parent, corners[slot].RoundSprite, corners[slot].Font, slot % 2 == 0);
            speechButton = AddButton(parent, "SpeechButton", CornerIcon.Shape.Message, Toggle);
            if (emotes != null) emoteButton = AddButton(parent, "EmoteButton", CornerIcon.Shape.Note, ToggleEmotes);
            BuildList(parent);
            manager.SpeechSaid += OnSaid;
            current = this;
        }

        private void OnDestroy()
        {
            if (manager != null) manager.SpeechSaid -= OnSaid;
            if (current == this) current = null;
        }

        private void OnSaid(int slot, int line)
        {
            if (slot >= bubbles.Length || line >= BoardTurnManager.SpeechLines.Length) return;
            bubbles[slot].transform.SetAsLastSibling();
            bubbles[slot].Say(BoardTurnManager.SpeechLines[line]);
            // 미니게임을 하느라 보드가 가려진 동안에는 소리를 내지 않는다.
            if (canvas.isActiveAndEnabled) HaemulAudio.OneShot(HaemulAudio.Clips.uiClick, 0.35f);
        }

        private int MySlot
        {
            get
            {
                if (manager.IsSpawned)
                    foreach (BoardTurnPlayer player in manager.Players)
                        if (player.ClientId == manager.NetworkManager.LocalClientId) return player.Slot;
                return -1;
            }
        }

        private void Update()
        {
            if (manager == null) return;
            bool ready = manager.CanSpeak && canvas.isActiveAndEnabled && MySlot >= 0;
            Keyboard keyboard = Keyboard.current;
            if (!ready) open = false;
            else if (!BoardSettingsMenu.IsOpen && keyboard != null)
            {
                if (keyboard.vKey.wasPressedThisFrame) Toggle();
                else if (keyboard.bKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) open = false;
            }

            if (speechButton.gameObject.activeSelf != ready) speechButton.gameObject.SetActive(ready);
            if (emoteButton != null && emoteButton.gameObject.activeSelf != ready) emoteButton.gameObject.SetActive(ready);

            shown = Mathf.MoveTowards(shown, open ? 1f : 0f, Time.unscaledDeltaTime / (open ? 0.2f : 0.1f));
            if (list.gameObject.activeSelf != shown > 0f) list.gameObject.SetActive(shown > 0f);
            float t = shown - 1f;
            list.localScale = Vector3.one * Mathf.Max(0.001f, 1f + 2.7f * t * t * t + 1.7f * t * t);
        }

        /// <summary>차례가 된 모서리는 커지므로 매 프레임 얼굴 테두리 옆에 다시 붙인다.</summary>
        private void LateUpdate()
        {
            if (manager == null) return;
            for (int slot = 0; slot < bubbles.Length; slot++)
                if (bubbles[slot].gameObject.activeSelf) bubbles[slot].transform.position = Beside(slot, 0.5f, 30f);

            int mine = MySlot;
            if (mine < 0) return;
            bool left = mine % 2 == 0, top = mine < 2;
            var pivot = new Vector2(left ? 0f : 1f, top ? 1f : 0f);
            float unit = canvas.transform.lossyScale.x, down = top ? -unit : unit;

            // 버튼은 화면 끝 줄에 나란히, 목록은 버튼 바로 안쪽에 놓는다.
            Vector3 corner = Beside(mine, top ? 1f : 0f, 14f);
            corner.y = (top ? Screen.height : 0f) + ButtonInset * down;
            Vector3 next = Vector3.right * ((left ? 1f : -1f) * (ButtonSize + ButtonGap) * unit);
            speechButton.pivot = pivot;
            speechButton.position = corner;
            if (emoteButton != null)
            {
                emoteButton.pivot = pivot;
                emoteButton.position = corner + next;
            }
            list.pivot = pivot;
            Vector3 place = corner + Vector3.up * ((ButtonSize + ButtonGap) * down);
            // 아래쪽 자리에서는 특수 주사위 창과 겹치므로 그 위로 올린다.
            bool picking = manager.IsMyTurn && manager.IsSpecialDice.Value && manager.Phase.Value == BoardTurnPhase.WaitForRoll;
            if (!top && picking) place.y = SpecialDicePanel.Top * unit + ButtonGap * unit;
            list.position = place;
        }

        private Vector3 Beside(int slot, float height, float gap)
        {
            corners[slot].Frame.GetWorldCorners(edge);
            bool left = slot % 2 == 0;
            // 오른쪽 모서리의 테두리는 좌우로 뒤집혀 있어 꼭짓점 순서를 믿을 수 없다.
            float x = left ? Mathf.Max(edge[0].x, edge[2].x) + gap * canvas.transform.lossyScale.x
                : Mathf.Min(edge[0].x, edge[2].x) - gap * canvas.transform.lossyScale.x;
            float low = Mathf.Min(edge[0].y, edge[2].y), high = Mathf.Max(edge[0].y, edge[2].y);
            return new Vector3(x, Mathf.Lerp(low, high, height), edge[0].z);
        }

        private void Toggle()
        {
            Deselect();
            open = !open;
            if (open && emotes != null) emotes.Close();
        }

        private void ToggleEmotes()
        {
            open = false;
            emotes.Toggle();
        }

        /// <summary>버튼이 선택된 채로 남으면 Space가 주사위와 버튼을 같이 누른다.</summary>
        private static void Deselect()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private void Choose(byte line)
        {
            Deselect();
            open = false;
            if (manager.CanSpeak) manager.SpeakRpc(line);
        }

        // ---------- 버튼과 목록 만들기 ----------

        private RectTransform AddButton(Transform parent, string name, CornerIcon.Shape shape, UnityEngine.Events.UnityAction click)
        {
            var navy = new Color(0.2f, 0.24f, 0.37f);
            Image back = Box(name, parent, navy, Vector2.one * ButtonSize);
            back.pixelsPerUnitMultiplier = 1.6f;
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<CornerIcon>();
            icon.rectTransform.SetParent(back.rectTransform, false);
            icon.rectTransform.sizeDelta = Vector2.one * (ButtonSize * 0.6f);
            icon.raycastTarget = false;
            icon.Show(shape, navy);

            // 마우스를 올리면 그림이 노랗게 바뀐다.
            var button = back.gameObject.AddComponent<Button>();
            button.targetGraphic = icon;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1f, 0.8f, 0.3f);
            button.colors = colors;
            button.onClick.AddListener(click);
            back.gameObject.SetActive(false);
            return back.rectTransform;
        }

        private void BuildList(Transform parent)
        {
            int count = BoardTurnManager.SpeechLines.Length;
            float height = Padding * 2f + Header + count * RowHeight + (count - 1) * RowGap;
            Image back = Box("SpeechList", parent, new Color(0.13f, 0.16f, 0.24f, 0.96f), new Vector2(Width, height));
            list = back.rectTransform;
            Write(Row(back.rectTransform, "Header", Color.clear, Padding, Header, false), "말풍선  [V]", 26, new Color(1f, 0.84f, 0.33f));
            for (int i = 0; i < count; i++)
            {
                byte line = (byte)i;
                Image row = Row(back.rectTransform, $"Line_{i + 1}", Color.white, Padding + Header + i * (RowHeight + RowGap), RowHeight, true);
                Write(row, BoardTurnManager.SpeechLines[i], 32, new Color(0.13f, 0.16f, 0.24f));
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = row;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                ColorBlock colors = button.colors;
                colors.highlightedColor = new Color(1f, 0.87f, 0.5f);
                button.colors = colors;
                button.onClick.AddListener(() => Choose(line));
            }
            list.gameObject.SetActive(false);
        }

        private Image Row(RectTransform parent, string name, Color color, float y, float height, bool clickable)
        {
            Image row = Box(name, parent, color, new Vector2(Width - Padding * 2f, height));
            row.rectTransform.anchorMin = row.rectTransform.anchorMax = row.rectTransform.pivot = new Vector2(0.5f, 1f);
            row.rectTransform.anchoredPosition = new Vector2(0f, -y);
            row.raycastTarget = clickable;
            return row;
        }

        private Image Box(string name, Transform parent, Color color, Vector2 size)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.sizeDelta = size;
            image.sprite = corners[0].RoundSprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            return image;
        }

        private void Write(Image row, string message, int size, Color color)
        {
            var label = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<Text>();
            label.rectTransform.SetParent(row.rectTransform, false);
            label.rectTransform.sizeDelta = row.rectTransform.sizeDelta;
            label.font = corners[0].Font;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.raycastTarget = false;
            label.text = message;
        }
    }
}
