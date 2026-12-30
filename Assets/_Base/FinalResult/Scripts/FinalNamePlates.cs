using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>스포트라이트를 받은 사람 등수와 이름, 총재산을 띄운다. 뒤에 선 1등을 가리지 않게 1등은 머리 위, 나머지는 발밑에 둔다. 재산은 0에서 올라간다.</summary>
    public sealed class FinalNamePlates : MonoBehaviour
    {
        private sealed class Plate
        {
            public Transform Slot;
            public Renderer Body;
            public RectTransform Root;
            public Text Money;
            public float Height;
            public int Assets, Shown;
            public float Age = -1f;
        }

        private static readonly Color Gold = new Color(1f, 0.84f, 0.25f);

        [SerializeField] private Camera stageCamera;
        [SerializeField] private Font font;
        [Tooltip("발에서 1등의 이름까지, 나머지의 이름까지의 높이(m)")]
        [SerializeField] private float winnerHeight = 1.4f;
        [SerializeField] private float loserHeight = -0.12f;
        [SerializeField] private float popSeconds = 0.32f;
        [SerializeField] private float countSeconds = 0.8f;

        private Plate[] plates = System.Array.Empty<Plate>();

        /// <summary>컷신이 모두를 숨긴 뒤에 부른다. 숨긴 캐릭터가 나타나는 순간 이름도 뜬다.</summary>
        public void Show(Transform[] slots, FinalStanding[] ranked)
        {
            var root = new GameObject("NamePlateCanvas", typeof(Canvas), typeof(CanvasScaler));
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110; // 춤 목록과 버튼 아래
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            plates = new Plate[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                bool winner = i == 0;
                var plate = new GameObject($"Plate_{i + 1}", typeof(RectTransform)).GetComponent<RectTransform>();
                plate.SetParent(root.transform, false);
                plate.pivot = new Vector2(0.5f, 0f);
                plate.sizeDelta = Vector2.zero;
                int size = winner ? 46 : 34;
                float bottom = winner ? 0f : -size * 2.45f;
                AddText(plate, $"{i + 1}위  {ranked[i].Name}", size, bottom + size * 1.15f, winner ? Gold : Color.white);
                plates[i] = new Plate
                {
                    Slot = slots[i],
                    Body = slots[i].GetComponentInChildren<SkinnedMeshRenderer>(),
                    Root = plate,
                    Money = AddText(plate, "0", size, bottom, winner ? Gold : Color.white),
                    Assets = ranked[i].Assets,
                    Height = winner ? winnerHeight : loserHeight
                };
                plate.gameObject.SetActive(false);
            }
        }

        private Text AddText(RectTransform parent, string value, int size, float y, Color color)
        {
            var text = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            text.rectTransform.SetParent(parent, false);
            text.rectTransform.pivot = new Vector2(0.5f, 0f);
            text.rectTransform.anchoredPosition = new Vector2(0f, y);
            text.rectTransform.sizeDelta = new Vector2(700f, size * 1.3f);
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.supportRichText = false; // 닉네임에 태그를 넣어도 글자 그대로 보인다.
            text.color = color;
            text.text = value;
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(3f, -3f);
            return text;
        }

        private void LateUpdate()
        {
            foreach (Plate plate in plates)
            {
                if (plate.Age < 0f)
                {
                    if (plate.Body == null || !plate.Body.enabled) continue;
                    plate.Age = 0f;
                    plate.Root.gameObject.SetActive(true);
                }
                else plate.Age += Time.deltaTime;

                plate.Root.position = (Vector2)stageCamera.WorldToScreenPoint(plate.Slot.position + Vector3.up * plate.Height);
                plate.Root.localScale = Vector3.one * Pop(plate.Age / popSeconds);

                float t = Mathf.Clamp01(plate.Age / countSeconds);
                int shown = Mathf.RoundToInt(plate.Assets * (1f - Mathf.Pow(1f - t, 3f)));
                if (shown == plate.Shown) continue;
                plate.Shown = shown;
                plate.Money.text = MoneyFormatter.Format(shown);
            }
        }

        // 살짝 크게 튀었다가 제자리로 온다.
        private static float Pop(float t)
        {
            t = Mathf.Clamp01(t) - 1f;
            return Mathf.Max(0.001f, 1f + 2.7f * t * t * t + 1.7f * t * t);
        }
    }
}
