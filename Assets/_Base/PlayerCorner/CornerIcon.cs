using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>모서리 버튼에 그리는 작은 그림. 점 세 개가 뚫린 말풍선 또는 두 개가 이어진 음표.</summary>
    public sealed class CornerIcon : MaskableGraphic
    {
        public enum Shape { Message, Note }

        private Shape shape;
        private Color hole;

        public void Show(Shape newShape, Color holeColor)
        {
            shape = newShape;
            hole = holeColor;
            SetVerticesDirty();
        }

        /// <summary>좌표는 그림 칸의 절반을 1로 본다.</summary>
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (shape == Shape.Message)
            {
                // 모서리가 둥근 몸통: 가로 막대, 세로 막대, 네 모서리 원
                Quad(mesh, new Vector2(-0.56f, -0.42f), new Vector2(0.56f, -0.42f), new Vector2(0.56f, 0.78f), new Vector2(-0.56f, 0.78f), color);
                Quad(mesh, new Vector2(-0.92f, -0.06f), new Vector2(0.92f, -0.06f), new Vector2(0.92f, 0.42f), new Vector2(-0.92f, 0.42f), color);
                foreach (float x in new[] { -0.56f, 0.56f })
                foreach (float y in new[] { -0.06f, 0.42f })
                    Oval(mesh, new Vector2(x, y), 0.36f, 0.36f, 0f, color);
                Quad(mesh, new Vector2(-0.5f, -0.3f), new Vector2(-0.56f, -0.9f), new Vector2(0.08f, -0.4f), new Vector2(0.08f, -0.3f), color);
                for (int i = -1; i <= 1; i++) Oval(mesh, new Vector2(i * 0.44f, 0.18f), 0.13f, 0.13f, 0f, hole);
                return;
            }

            Oval(mesh, new Vector2(-0.52f, -0.62f), 0.36f, 0.26f, 18f, color);
            Oval(mesh, new Vector2(0.5f, -0.42f), 0.36f, 0.26f, 18f, color);
            Quad(mesh, new Vector2(-0.36f, -0.6f), new Vector2(-0.18f, -0.6f), new Vector2(-0.18f, 0.6f), new Vector2(-0.36f, 0.6f), color);
            Quad(mesh, new Vector2(0.66f, -0.4f), new Vector2(0.84f, -0.4f), new Vector2(0.84f, 0.7f), new Vector2(0.66f, 0.7f), color);
            Quad(mesh, new Vector2(-0.36f, 0.32f), new Vector2(0.84f, 0.52f), new Vector2(0.84f, 0.92f), new Vector2(-0.36f, 0.72f), color);
        }

        private Vector2 Place(Vector2 point) => rectTransform.rect.center + point * rectTransform.rect.width * 0.5f;

        private void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 ink)
        {
            int first = mesh.currentVertCount;
            foreach (Vector2 point in new[] { a, b, c, d }) mesh.AddVert(Place(point), ink, Vector4.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }

        private void Oval(VertexHelper mesh, Vector2 center, float width, float height, float tilt, Color32 ink)
        {
            const int sides = 20;
            int first = mesh.currentVertCount;
            Quaternion turn = Quaternion.Euler(0f, 0f, tilt);
            mesh.AddVert(Place(center), ink, Vector4.zero);
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                Vector2 rim = turn * new Vector3(Mathf.Cos(angle) * width, Mathf.Sin(angle) * height);
                mesh.AddVert(Place(center + rim), ink, Vector4.zero);
                mesh.AddTriangle(first, first + 1 + (i + 1) % sides, first + 1 + i);
            }
        }
    }
}
