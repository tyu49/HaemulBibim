using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>건물 위의 홀로그램이 천천히 돌며 떠다닌다. 컷신이 부모를 움직이므로 자식만 돌린다.</summary>
    public sealed class BoardHologram : MonoBehaviour
    {
        [SerializeField] private Transform model;
        [SerializeField] private float degreesPerSecond = 40f;
        [SerializeField] private float bob = 0.18f;

        private void Update()
        {
            model.localRotation = Quaternion.Euler(0f, Time.time * degreesPerSecond, 0f);
            model.localPosition = Vector3.up * (bob * Mathf.Sin(Time.time * 1.7f + transform.position.x));
        }
    }
}
