using UnityEngine;

namespace HaemulBibim.Menu
{
    /// <summary>배경의 비행선이 제자리 근처를 천천히 떠다니게 한다.</summary>
    public sealed class MenuFloat : MonoBehaviour
    {
        [SerializeField] private float drift = 5f;
        [SerializeField] private float bob = 0.6f;
        [SerializeField] private float period = 24f;

        private Vector3 home;

        private void Awake() => home = transform.position;

        private void Update()
        {
            float phase = Time.time * Mathf.PI * 2f / period + home.x;
            transform.position = home + new Vector3(Mathf.Sin(phase) * drift, Mathf.Sin(phase * 3f) * bob, 0f);
        }
    }
}
