using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>주사위 한 면의 눈. 1만 빨간색으로 크게 그린다.</summary>
    public sealed class DicePips : MaskableGraphic
    {
        private static readonly Color Ink = new Color(0.12f, 0.15f, 0.28f), Red = new Color(0.93f, 0.2f, 0.18f);
        private int value = 1;

        public void Show(int newValue)
        {
            value = newValue;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect area = rectTransform.rect;
            float step = area.width * 0.24f, radius = area.width * (value == 1 ? 0.15f : 0.085f);
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            {
                bool on = x == 0 && y == 0 ? value % 2 == 1
                    : x == 0 ? false
                    : y == 0 ? value == 6
                    : x == y ? value >= 2 : value >= 4;
                if (on) Dot(mesh, area.center + new Vector2(x, y) * step, radius);
            }
        }

        private void Dot(VertexHelper mesh, Vector2 center, float radius)
        {
            const int sides = 20;
            Color32 ink = (value == 1 ? Red : Ink) * color;
            int first = mesh.currentVertCount;
            mesh.AddVert(center, ink, Vector4.zero);
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, ink, Vector4.zero);
                mesh.AddTriangle(first, first + 1 + (i + 1) % sides, first + 1 + i);
            }
        }
    }
}
