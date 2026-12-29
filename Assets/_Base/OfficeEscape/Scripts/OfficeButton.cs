using System.Collections;
using UnityEngine;

namespace HaemulBibim.OfficeEscape
{
    /// <summary>책상 위의 빨간 버튼. 눌리면 OfficePatrolMap에 알리고, 상사가 그 소식을 듣고 달려온다.</summary>
    [DisallowMultipleComponent]
    public sealed class OfficeButton : MonoBehaviour
    {
        private const float PressDepth = 0.04f;
        private const float PressSeconds = 0.35f;

        [SerializeField] private OfficePatrolMap map;
        [SerializeField, Tooltip("OfficePatrolMap.stations의 순서 번호")] private int station;
        [SerializeField, Tooltip("가까이 가면 켜지는 안내")] private Transform prompt;

        private Vector3 restPosition;
        private Vector3 restScale;
        private Coroutine pressing;

        /// <summary>버튼을 누를 때 서는 자리. 앞(+Z)이 버튼 쪽이다.</summary>
        public Transform Spot => map.stations[station];

        private void Awake()
        {
            restPosition = transform.localPosition;
            restScale = transform.localScale;
            SetHighlighted(false);
        }

        /// <summary>멀티에서는 서버가 누른 것을 인정한 뒤 모든 화면에서 부른다.</summary>
        public void Press()
        {
            if (pressing != null) StopCoroutine(pressing);
            pressing = StartCoroutine(Sink());
            map.ReportButtonPressed(station);
        }

        public void SetHighlighted(bool on)
        {
            prompt.gameObject.SetActive(on);
            transform.localScale = restScale;
        }

        private void LateUpdate()
        {
            if (!prompt.gameObject.activeSelf) return;
            transform.localScale = restScale * (1.08f + 0.08f * Mathf.Sin(Time.time * 12f));
            if (Camera.main) prompt.rotation = Camera.main.transform.rotation;
        }

        private IEnumerator Sink()
        {
            Vector3 down = transform.parent.InverseTransformVector(Vector3.down * PressDepth);
            for (float t = 0f; t < PressSeconds; t += Time.deltaTime)
            {
                float k = t / PressSeconds;
                transform.localPosition = restPosition + down * (k < 0.15f ? k / 0.15f : 1f - Mathf.SmoothStep(0f, 1f, (k - 0.15f) / 0.85f));
                yield return null;
            }
            transform.localPosition = restPosition;
            pressing = null;
        }
    }
}
