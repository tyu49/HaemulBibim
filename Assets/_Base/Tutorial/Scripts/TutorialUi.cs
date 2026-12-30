using System;
using PrimeTween;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HaemulBibim.Tutorial
{
    /// <summary>튜토리얼 화면의 조각(두꺼운 테두리 카드, 말랑한 버튼, 글자)을 만든다.</summary>
    internal sealed class TutorialUi
    {
        public static readonly Color Ink = new Color32(38, 32, 66, 255), Paper = new Color32(255, 247, 224, 255), Gold = new Color32(255, 205, 58, 255),
            Mint = new Color32(76, 217, 178, 255), Coral = new Color32(255, 104, 94, 255), Soft = new Color32(226, 210, 178, 255), Sky = new Color32(196, 232, 250, 255);

        public readonly TutorialAssets Assets;
        public TutorialUi(TutorialAssets assets) => Assets = assets;

        public static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static RectTransform Canvas(GameObject owner, int order)
        {
            var canvas = owner.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = owner.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            owner.AddComponent<GraphicRaycaster>();
            return (RectTransform)owner.transform;
        }

        public CanvasGroup Dim(Transform parent)
        {
            RectTransform rect = Rect("Dim", parent, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.gameObject.AddComponent<Image>().color = new Color(0.09f, 0.06f, 0.2f, 0.66f);
            return rect.gameObject.AddComponent<CanvasGroup>();
        }

        public Image Box(string name, Transform parent, Vector2 position, Vector2 size, Color color, float corner = 1f)
        {
            var image = Rect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.sprite = Assets.rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = corner;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>아래로 두께가 있는 두꺼운 테두리 카드. 안쪽 면을 돌려준다.</summary>
        public RectTransform Card(string name, Transform parent, Vector2 position, Vector2 size, Color face, float corner = 1f, float edge = 9f, float drop = 12f)
        {
            RectTransform root = Rect(name, parent, position, size);
            Box("Drop", root, new Vector2(0f, -drop), size, new Color(Ink.r, Ink.g, Ink.b, 1f), corner);
            Box("Edge", root, Vector2.zero, size, Ink, corner);
            Box("Face", root, Vector2.zero, size - Vector2.one * edge * 2f, face, corner * 1.12f);
            return root;
        }

        public Image Picture(string name, Transform parent, Sprite sprite, Vector2 position, Vector2 size)
        {
            var image = Rect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>둥근 테두리 안에 사진을 넣는다.</summary>
        public RectTransform Photo(Transform parent, Sprite sprite, Vector2 position, Vector2 size)
        {
            Image frame = Box("Photo", parent, position, size + Vector2.one * 14f, Ink, 2f);
            Image mask = Box("Mask", frame.transform, Vector2.zero, size, Color.white, 2.3f);
            mask.gameObject.AddComponent<Mask>();
            var image = Rect("Image", mask.transform, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            // 비율이 달라도 빈틈 없이 채운다.
            float aspect = sprite.rect.width / sprite.rect.height;
            image.rectTransform.sizeDelta = aspect > size.x / size.y ? new Vector2(size.y * aspect, size.y) : new Vector2(size.x, size.x / aspect);
            return frame.rectTransform;
        }

        public Text Label(string name, Transform parent, string value, Vector2 position, Vector2 size, int fontSize, Color color,
            bool title = false, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var text = Rect(name, parent, position, size).gameObject.AddComponent<Text>();
            text.font = title ? Assets.titleFont : Assets.bodyFont;
            text.fontSize = fontSize;
            text.alignment = anchor;
            text.color = color;
            text.text = value;
            text.lineSpacing = 1.12f;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>올리면 부풀고 누르면 납작해지는 버튼. 안의 글자를 돌려준다.</summary>
        public Text Button(string name, Transform parent, string label, Vector2 position, Vector2 size, Color face, int fontSize, Action clicked, out Button button, float corner = 1.4f)
        {
            RectTransform card = Card(name, parent, position, size, face, corner, 7f, 9f);
            var hit = card.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            button = card.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                clicked();
            });
            card.gameObject.AddComponent<JellyButton>();
            return Label("Label", card, label, new Vector2(0f, 2f), size, fontSize, Ink, true);
        }

        /// <summary>납작했다가 출렁이며 자리를 잡는다.</summary>
        public static void Pop(Transform target, float delay = 0f, float seconds = 0.55f)
        {
            Tween.StopAll(target);
            target.localScale = new Vector3(0.55f, 0.2f, 1f);
            Tween.Scale(target, Vector3.one, seconds, Ease.OutElastic, startDelay: delay, useUnscaledTime: true);
        }

        public static void Squash(Transform target)
        {
            Tween.StopAll(target);
            target.localScale = new Vector3(1.06f, 0.92f, 1f);
            Tween.Scale(target, Vector3.one, 0.5f, Ease.OutElastic, useUnscaledTime: true);
        }
    }
}
