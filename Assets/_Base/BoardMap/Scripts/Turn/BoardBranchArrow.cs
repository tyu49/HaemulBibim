using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>갈림길에서 고를 수 있는 화살표 하나. 누르는 처리는 BoardTurnView가 한다.</summary>
    public sealed class BoardBranchArrow : MonoBehaviour
    {
        [SerializeField] private Transform model;
        [SerializeField] private Collider hitArea;

        private float age, hover;
        private bool chosen;

        public int Option { get; private set; }
        public Collider HitArea => hitArea;
        public bool Hovered { get; set; }

        public void Setup(int option, bool clickable)
        {
            Option = option;
            hitArea.enabled = clickable;
            Update();
        }

        public void Choose() => chosen = true;

        private void Update()
        {
            age += Time.deltaTime;
            hover = Mathf.MoveTowards(hover, Hovered || chosen ? 1f : 0f, Time.deltaTime * 8f);

            // 튀어나오듯 등장한 뒤, 가리키는 방향으로 까딱인다.
            float t = Mathf.Clamp01(age / 0.32f) - 1f;
            float pop = 1f + 2.7f * t * t * t + 1.7f * t * t;
            float nudge = Mathf.Abs(Mathf.Sin(age * 4.5f)) * Mathf.Lerp(0.28f, 0.5f, hover);
            model.localScale = Vector3.one * Mathf.Max(0.001f, pop * Mathf.Lerp(1f, 1.28f, hover));
            model.localPosition = new Vector3(0f, hover * 0.25f, nudge);
        }
    }
}
