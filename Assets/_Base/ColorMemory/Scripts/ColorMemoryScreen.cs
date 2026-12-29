using System.Collections;
using UnityEngine;

namespace HaemulBibim.ColorMemory
{
    /// <summary>검은 화면 전체를 한 색으로 켜고 끈다. 색 번호는 발판 순서(빨강, 노랑, 초록, 파랑, 보라, 하양)와 같다.</summary>
    public class ColorMemoryScreen : MonoBehaviour
    {
        [SerializeField] private Renderer screen;
        [SerializeField] private Light glow;
        [SerializeField] private Material off;
        [SerializeField] private Material[] colors;

        [Header("미리 보기: 게임이 화면을 직접 켜게 되면 끈다")]
        [SerializeField] private bool preview = true;
        [SerializeField] private int[] sample = { 0, 3, 1, 5, 2, 4 };
        [SerializeField] private float onSeconds = 0.8f;
        [SerializeField] private float offSeconds = 0.25f;

        public void Show(int color)
        {
            screen.sharedMaterial = colors[color];
            glow.color = colors[color].GetColor("_BaseColor");
            glow.enabled = true;
        }

        public void Clear()
        {
            screen.sharedMaterial = off;
            glow.enabled = false;
        }

        private IEnumerator Start()
        {
            Clear();
            while (preview)
            {
                yield return new WaitForSeconds(1.2f);
                foreach (int color in sample)
                {
                    Show(color);
                    yield return new WaitForSeconds(onSeconds);
                    Clear();
                    // 같은 색이 이어져도 두 번으로 보이게 사이에 검은 화면을 둔다.
                    yield return new WaitForSeconds(offSeconds);
                }
            }
        }
    }
}
