using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>뒤집히며 나오는 보상 카드 한 장</summary>
    public sealed class RewardCard : MonoBehaviour
    {
        private static readonly Color Edge = new Color(0.07f, 0.1f, 0.16f), Picked = new Color(1f, 0.76f, 0.16f);

        public Button button;
        [SerializeField] private RectTransform body;
        [SerializeField] private Image edge, icon;
        [SerializeField] private GameObject front, back;
        [SerializeField] private TextMeshProUGUI nameLabel, effectLabel;
        [SerializeField] private CanvasGroup group;

        private Vector2 home;

        public void Place(Vector2 position)
        {
            home = position;
            ((RectTransform)transform).anchoredPosition = position;
        }

        public void Deal(ItemCatalog.Entry entry, float delay)
        {
            Tween.StopAll(body);
            Tween.StopAll(group);
            icon.sprite = entry.icon;
            nameLabel.text = entry.name;
            effectLabel.text = entry.Wrapped;
            edge.color = Edge;
            group.alpha = 1f;
            button.interactable = false;
            front.SetActive(false);
            back.SetActive(true);
            body.localRotation = Quaternion.identity;
            body.localScale = Vector3.one;
            body.anchoredPosition = new Vector2(0f, -900f);

            Sequence.Create(useUnscaledTime: true)
                .ChainDelay(delay)
                .Chain(Tween.UIAnchoredPosition(body, Vector2.zero, 0.32f, Ease.OutBack))
                .Chain(Tween.ScaleX(body, 0f, 0.12f, Ease.InSine))
                .ChainCallback(this, card => 
                {
                    card.front.SetActive(true);
                    card.back.SetActive(false);
                    HaemulAudio.OneShot(HaemulAudio.Clips.cardFlip, 0.45f);
                })
                .Chain(Tween.ScaleX(body, 1f, 0.2f, Ease.OutBack))
                .Group(Tween.PunchScale(icon.transform, Vector3.one * 0.35f, 0.4f, 7f))
                .ChainCallback(this, card => card.button.interactable = true);
        }

        public void SetPicked(bool picked)
        {
            edge.color = picked ? Picked : Edge;
            group.alpha = picked ? 1f : 0.55f;
            Tween.Scale(body, picked ? 1.1f : 0.94f, 0.18f, Ease.OutBack);
        }

        /// <summary>고른 카드는 왼쪽 가방으로 빨려 들어간다.</summary>
        public void Take()
        {
            button.interactable = false;
            Tween.UIAnchoredPosition(body, new Vector2(-790f, 0f) - home, 0.45f, Ease.InBack, startDelay: 0.15f);
            Tween.Scale(body, 0.15f, 0.45f, Ease.InCubic, startDelay: 0.15f);
        }

        public void Drop()
        {
            button.interactable = false;
            Tween.UIAnchoredPosition(body, new Vector2(0f, -900f), 0.4f, Ease.InBack);
            Tween.Alpha(group, 0f, 0.4f);
        }
    }
}
