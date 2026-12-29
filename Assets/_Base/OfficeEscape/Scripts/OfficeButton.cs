using UnityEngine;

namespace HaemulBibim.OfficeEscape
{
    /// <summary>책상 위의 빨간 버튼. 눌리면 OfficePatrolMap에 알리고, 부장님이 그 소식을 듣고 달려온다. 다시 켜질 때까지는 들어간 채 꺼져 있다.</summary>
    [DisallowMultipleComponent]
    public sealed class OfficeButton : MonoBehaviour
    {
        private const float PressDepth = 0.045f;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private OfficePatrolMap map;
        [SerializeField, Tooltip("OfficePatrolMap.stations의 순서 번호")] private int station;
        [SerializeField, Tooltip("가까이 가면 켜지는 안내")] private Transform prompt;
        [SerializeField, Tooltip("꺼져 있는 동안 원래 색에 곱하는 색")] private Color offColor = new(0.3f, 0.28f, 0.38f);

        private Vector3 restPosition;
        private Vector3 restScale;
        private Renderer cap;
        private MaterialPropertyBlock block;
        private float readyAt = -1f;
        private bool isNear;

        /// <summary>버튼을 누를 때 서는 자리. 앞(+Z)이 버튼 쪽이다.</summary>
        public Transform Spot => map.stations[station];
        public int Station => station;
        public bool IsReady => readyAt < 0f;

        private void Awake()
        {
            restPosition = transform.localPosition;
            restScale = transform.localScale;
            cap = GetComponentInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            prompt.gameObject.SetActive(false);
        }

        /// <summary>누른 것이 인정된 뒤 모든 화면에서 부른다. cooldown초 동안 꺼진다.</summary>
        public void Press(float cooldown)
        {
            readyAt = Time.time + cooldown;
            transform.localPosition = restPosition + transform.parent.InverseTransformVector(Vector3.down * PressDepth);
            transform.localScale = restScale;
            Tint(offColor);
            Refresh();
            map.ReportButtonPressed(station);
        }

        /// <summary>내 캐릭터가 누를 수 있는 거리에 있는지</summary>
        public void SetNear(bool near)
        {
            isNear = near;
            Refresh();
        }

        private void Refresh()
        {
            prompt.gameObject.SetActive(isNear && IsReady);
            if (!isNear) transform.localScale = restScale;
        }

        private void LateUpdate()
        {
            if (!IsReady && Time.time >= readyAt)
            {
                readyAt = -1f;
                transform.localPosition = restPosition;
                Tint(Color.white);
                Refresh();
            }
            if (!prompt.gameObject.activeSelf) return;
            transform.localScale = restScale * (1.08f + 0.08f * Mathf.Sin(Time.time * 12f));
            if (Camera.main) prompt.rotation = Camera.main.transform.rotation;
        }

        private void Tint(Color color)
        {
            block.SetColor(BaseColor, color);
            cap.SetPropertyBlock(block);
        }
    }
}
