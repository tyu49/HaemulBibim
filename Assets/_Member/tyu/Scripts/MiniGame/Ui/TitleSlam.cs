using PrimeTween;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.Ui
{
    /// <summary>켜질 때마다 게임 제목이 화면에 쿵 하고 꽂히고, 조작 아이콘이 뒤따라 튀어나온다.</summary>
    public sealed class TitleSlam : MonoBehaviour
    {
        [SerializeField] private RectTransform title;
        [SerializeField] private CanvasGroup titleGroup, flash;
        [SerializeField] private RectTransform[] icons;
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip hit;

        private void OnEnable()
        {
            titleGroup.alpha = 1f;
            Tween.Scale(title, 3.2f, 1f, 0.16f, Ease.InQuad).OnComplete(this, target => target.Land());
            for (int i = 0; i < icons.Length; i++)
            {
                icons[i].localScale = Vector3.zero;
                Tween.Scale(icons[i], 0f, 1f, 0.3f, Ease.OutBack, startDelay: 0.35f + i * 0.12f);
            }
        }

        private void Land()
        {
            source.PlayOneShot(hit);
            Tween.Alpha(flash, 0.5f, 0f, 0.3f);
            Tween.PunchScale(title, new Vector3(0.18f, -0.18f, 0f), 0.35f, 9f);
        }

        private void OnDisable()
        {
            Tween.StopAll(title);
            Tween.StopAll(flash);
            foreach (RectTransform icon in icons) Tween.StopAll(icon);
            flash.alpha = 0f;
        }
    }
}
