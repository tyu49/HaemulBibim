using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.ArmWrestle
{
    /// <summary>아치형 게이지의 한 구간. 0이 왼쪽 끝, 100이 오른쪽 끝이다.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ArcBand : MaskableGraphic
    {
        /// <summary>가운데에서 한쪽 끝까지의 각도</summary>
        public const float HalfAngle = 72f;

        [SerializeField] private float from, to = 100f, inner = 200f, outer = 260f;

        public static float AngleOf(float value) => Mathf.LerpUnclamped(HalfAngle, -HalfAngle, value / 100f);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            int steps = Mathf.Max(2, Mathf.CeilToInt((to - from) / 2f));
            for (int i = 0; i <= steps; i++)
            {
                float angle = (90f + AngleOf(Mathf.Lerp(from, to, (float)i / steps))) * Mathf.Deg2Rad;
                var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(way * inner, color, Vector2.zero);
                mesh.AddVert(way * outer, color, Vector2.zero);
                if (i == 0) continue;
                int v = i * 2;
                mesh.AddTriangle(v - 2, v - 1, v + 1);
                mesh.AddTriangle(v - 2, v + 1, v);
            }
        }
    }
}
