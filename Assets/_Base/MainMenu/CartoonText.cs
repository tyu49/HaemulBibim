using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Menu
{
    /// <summary>Text에 위아래 그라데이션, 두꺼운 외곽선, 아래로 떨어진 두께를 더한다.</summary>
    [RequireComponent(typeof(Text))]
    public sealed class CartoonText : BaseMeshEffect
    {
        [SerializeField] private Color top = Color.white;
        [SerializeField] private Color bottom = Color.white;
        [SerializeField] private Color outline = Color.black;
        [SerializeField] private float outlineSize = 6f;
        [SerializeField] private float drop = 8f;

        private const int Directions = 16;
        private static readonly List<UIVertex> Source = new();
        private static readonly List<UIVertex> Result = new();

        public override void ModifyMesh(VertexHelper helper)
        {
            if (!IsActive() || helper.currentVertCount == 0) return;

            Source.Clear();
            Result.Clear();
            helper.GetUIVertexStream(Source);

            float min = float.MaxValue, max = float.MinValue;
            foreach (UIVertex v in Source)
            {
                min = Mathf.Min(min, v.position.y);
                max = Mathf.Max(max, v.position.y);
            }

            if (drop > 0f) AddRing(-drop);
            AddRing(0f);
            foreach (UIVertex v in Source)
            {
                UIVertex copy = v;
                copy.color = (Color)v.color * Color.Lerp(bottom, top, Mathf.InverseLerp(min, max, v.position.y));
                Result.Add(copy);
            }

            helper.Clear();
            helper.AddUIVertexTriangleStream(Result);
        }

        private void AddRing(float offsetY)
        {
            for (int i = 0; i < Directions; i++)
            {
                float angle = i * Mathf.PI * 2f / Directions;
                Vector3 offset = new(Mathf.Cos(angle) * outlineSize, Mathf.Sin(angle) * outlineSize + offsetY, 0f);
                foreach (UIVertex v in Source)
                {
                    UIVertex copy = v;
                    copy.position += offset;
                    copy.color = outline;
                    Result.Add(copy);
                }
            }
        }
    }
}
