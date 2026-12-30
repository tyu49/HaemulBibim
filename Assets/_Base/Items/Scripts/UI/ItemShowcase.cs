using System.Collections;
using System.Collections.Generic;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 누가 무엇을 써서 어떻게 됐는지 모두에게 보여 준다.
    /// 아이템이 쓴 사람 얼굴에서 튀어나와 상대 얼굴로 날아가 부딪히고, 방패가 있으면 튕겨 나간다.
    /// </summary>
    public sealed class ItemShowcase : MonoBehaviour
    {
        private static readonly Color Gain = new Color(0.45f, 1f, 0.5f), Loss = new Color(1f, 0.45f, 0.4f);
        private const float Side = 330f;

        [SerializeField] private BoardItems items;
        [SerializeField] private Canvas canvas;
        [SerializeField] private RectTransform band;
        [SerializeField] private PlayerFace from, to;
        [SerializeField] private Image item, guard;
        [SerializeField] private RectTransform burst;
        [SerializeField] private TextMeshProUGUI amount;
        [SerializeField] private Sprite savings, loan;

        private readonly Queue<ItemShow> queue = new Queue<ItemShow>();

        private void Awake() => band.gameObject.SetActive(false);

        private void OnEnable()
        {
            items.Shown += queue.Enqueue;
            StartCoroutine(Loop());
        }

        private void OnDisable()
        {
            items.Shown -= queue.Enqueue;
            queue.Clear();
            band.gameObject.SetActive(false);
        }

        private IEnumerator Loop()
        {
            while (true)
            {
                // 미니게임을 하느라 보드가 가려진 동안에는 돌아올 때까지 미뤄 둔다.
                while (queue.Count == 0 || !canvas.enabled) yield return null;
                yield return Play(queue.Dequeue());
            }
        }

        private IEnumerator Play(ItemShow show)
        {
            bool pair = show.From != show.To;
            if (!from.Show(items, show.From) || (pair && !to.Show(items, show.To))) yield break;
            if (!pair) to.gameObject.SetActive(false);

            bool blocked = show.Moment == ItemMoment.Shielded || (show.Moment == ItemMoment.Insured && pair);
            RectTransform a = (RectTransform)from.transform, b = (RectTransform)to.transform, icon = item.rectTransform;
            float left = pair ? -Side : -290f;
            a.anchoredPosition = new Vector2(left, 0f);
            b.anchoredPosition = new Vector2(Side, 0f);
            item.sprite = SpriteOf(show);
            icon.localRotation = Quaternion.identity;
            icon.localScale = Vector3.zero;
            icon.anchoredPosition = new Vector2(left, 0f);
            guard.gameObject.SetActive(false);
            burst.gameObject.SetActive(false);
            amount.gameObject.SetActive(false);

            band.gameObject.SetActive(true);
            Tween.ScaleY(band, 0f, 1f, 0.16f, Ease.OutBack);
            Tween.Scale(a, 0.4f, 1f, 0.24f, Ease.OutBack);
            if (pair) Tween.Scale(b, 0.4f, 1f, 0.24f, Ease.OutBack, startDelay: 0.06f);
            yield return Wait(0.18f);

            // 얼굴에서 크게 튀어나온다.
            float middle = pair ? 0f : -40f;
            Tween.UIAnchoredPositionX(icon, middle, 0.3f, Ease.OutCubic);
            Tween.Scale(icon, 0f, 1.35f, 0.3f, Ease.OutBack);
            yield return Wait(0.55f);

            if (pair)
            {
                HaemulAudio.OneShot(HaemulAudio.Clips.itemThrow, 0.5f);
                Tween.UIAnchoredPositionX(icon, Side - 30f, 0.2f, Ease.InCubic);
                Tween.LocalRotation(icon, new Vector3(0f, 0f, -360f), 0.2f);
                yield return Wait(0.2f);
                if (blocked)
                {
                    guard.sprite = items.Catalog[show.Moment == ItemMoment.Shielded ? BoardItemType.Shield : BoardItemType.Insurance].icon;
                    guard.gameObject.SetActive(true);
                    Tween.Scale(guard.rectTransform, 1.7f, 1.15f, 0.25f, Ease.OutBack);
                    Tween.UIAnchoredPosition(icon, new Vector2(60f, 420f), 0.45f, Ease.OutQuad);
                    Tween.LocalRotation(icon, new Vector3(0f, 0f, 540f), 0.45f);
                    Tween.Scale(icon, 1.35f, 0.3f, 0.45f);
                }
                else Tween.Scale(icon, 1.35f, 0.85f, 0.15f);
                HaemulAudio.OneShot(blocked ? HaemulAudio.Clips.itemBlock : HaemulAudio.Clips.itemHit, 0.6f);
                Hit(Side);
                Tween.PunchLocalPosition(b, new Vector3(34f, 10f, 0f), 0.4f, 12f);
            }
            else
            {
                HaemulAudio.OneShot(show.Amount < 0 || show.Moment == ItemMoment.Halved ? HaemulAudio.Clips.itemHit : HaemulAudio.Clips.itemBoost, 0.55f);
                Hit(middle);
            }

            string text = TextOf(show, blocked);
            if (text != null)
            {
                amount.text = text;
                amount.color = show.Moment == ItemMoment.Halved || show.Amount < 0 || show.Moment == ItemMoment.Cut ? Loss : Gain;
                amount.rectTransform.anchoredPosition = new Vector2(pair ? 0f : 230f, 0f);
                amount.gameObject.SetActive(true);
                Tween.Scale(amount.rectTransform, 0.3f, 1f, 0.3f, Ease.OutBack);
            }

            yield return Wait(queue.Count > 0 ? 0.75f : 1.15f);
            Tween.ScaleY(band, 1f, 0f, 0.14f, Ease.InCubic);
            yield return Wait(0.16f);
            band.gameObject.SetActive(false);
        }

        private void Hit(float x)
        {
            burst.anchoredPosition = new Vector2(x, 0f);
            burst.gameObject.SetActive(true);
            Tween.Scale(burst, 0.3f, 1.25f, 0.28f, Ease.OutCubic);
            Tween.Alpha(burst.GetComponent<Graphic>(), 1f, 0f, 0.45f);
        }

        private Sprite SpriteOf(ItemShow show) =>
            show.Moment == ItemMoment.Savings ? savings : show.Moment == ItemMoment.Debt ? loan : items.Catalog[show.Item].icon;

        private static string TextOf(ItemShow show, bool blocked)
        {
            if (blocked || show.Amount == 0) return null;
            if (show.Moment == ItemMoment.Halved) return $"{show.Amount}칸";
            string money = MoneyFormatter.Format(show.Amount);
            return show.Amount > 0 ? "+" + money : money;
        }

        private static WaitForSecondsRealtime Wait(float seconds) => new WaitForSecondsRealtime(seconds);
    }
}
