using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>말풍선 꼬리. 테두리 색 삼각형 위에 흰 삼각형을 겹쳐 풍선과 이어 보이게 한다. 왼쪽을 가리킨다.</summary>
    public sealed class SpeechTail : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect area = rectTransform.rect;
            float inset = 6f;
            Triangle(mesh, new Vector2(area.xMin, area.center.y), area.center.x, area.height * 0.5f, color);
            Triangle(mesh, new Vector2(area.xMin + inset * 1.7f, area.center.y), area.center.x + inset + 1f, area.height * 0.5f - inset * 0.4f, Color.white);
        }

        private static void Triangle(VertexHelper mesh, Vector2 tip, float right, float half, Color32 ink)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(tip, ink, Vector4.zero);
            mesh.AddVert(new Vector2(right, tip.y + half), ink, Vector4.zero);
            mesh.AddVert(new Vector2(right, tip.y - half), ink, Vector4.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
        }
    }
}
