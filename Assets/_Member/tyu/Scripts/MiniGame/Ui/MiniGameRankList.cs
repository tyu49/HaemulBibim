using System;
using System.Collections.Generic;
using System.Linq;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Tyu.MiniGame.Ui
{
    /// <summary>끝난 뒤의 순위. 꼴찌부터 한 줄씩 튀어나오고 1등이 마지막에 크게 꽂힌다.</summary>
    public sealed class MiniGameRankList : MonoBehaviour
    {
        [Serializable]
        private struct Row
        {
            public RectTransform root;
            public Image body;
            public TextMeshProUGUI rank, playerName;
        }

        public readonly struct Place
        {
            public readonly int Rank;
            public readonly string Name;
            public readonly Color Color;

            public Place(int rank, string name, Color color)
            {
                Rank = rank;
                Name = name;
                Color = color;
            }
        }

        [SerializeField] private Row[] rows;
        [SerializeField] private CanvasGroup flash;
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip rowSound, winSound;

        private void Awake() => Hide();

        public void Hide()
        {
            foreach (Row row in rows)
            {
                Tween.StopAll(row.root);
                row.root.gameObject.SetActive(false);
            }
        }

        public void Show(IEnumerable<Place> places)
        {
            Hide();
            Place[] sorted = places.OrderBy(place => place.Rank).Take(rows.Length).ToArray();
            for (int i = 0; i < sorted.Length; i++)
            {
                Row row = rows[i];
                row.root.gameObject.SetActive(true);
                row.body.color = sorted[i].Color;
                row.rank.text = $"{sorted[i].Rank}등";
                row.playerName.text = sorted[i].Name;
                row.root.localScale = Vector3.zero;
                float delay = 0.2f + (sorted.Length - 1 - i) * 0.3f;
                if (i > 0) Tween.Scale(row.root, 0f, 1f, 0.28f, Ease.OutBack, startDelay: delay);
                else Tween.Delay(this, delay + 0.25f, target => target.SlamWinner());
                if (i > 0) Tween.Delay(this, delay, target => target.source.PlayOneShot(target.rowSound));
            }
        }

        private void SlamWinner()
        {
            RectTransform winner = rows[0].root;
            source.PlayOneShot(winSound);
            Tween.Scale(winner, 3f, 1f, 0.16f, Ease.InQuad).OnComplete(this, target =>
            {
                Tween.PunchScale(target.rows[0].root, new Vector3(0.2f, -0.2f, 0f), 0.4f, 8f);
                Tween.Alpha(target.flash, 0.55f, 0f, 0.35f);
            });
        }
    }
}
