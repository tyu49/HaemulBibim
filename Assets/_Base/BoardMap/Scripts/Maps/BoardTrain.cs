using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>섬 둘레의 철길을 도는 장식용 기차. 게임 진행과 상관없어 각 PC에서 따로 움직인다.</summary>
    public sealed class BoardTrain : MonoBehaviour
    {
        [Tooltip("맵 기준 좌표. 마지막 점은 첫 점과 이어진다.")]
        [SerializeField] private Vector3[] path = new Vector3[0];
        [SerializeField] private Transform[] cars = new Transform[0];
        [SerializeField] private float speed = 6f;
        [SerializeField] private float spacing = 3.7f;

        private float[] lengths;
        private float total, head;

        private void Awake()
        {
            lengths = new float[path.Length + 1];
            for (int i = 0; i < path.Length; i++)
                lengths[i + 1] = lengths[i] + Vector3.Distance(path[i], path[(i + 1) % path.Length]);
            total = lengths[path.Length];
        }

        private void Update()
        {
            if (total <= 0f) return;

            head = Mathf.Repeat(head + speed * Time.deltaTime, total);
            for (int i = 0; i < cars.Length; i++)
            {
                Vector3 front = PointAt(head - i * spacing + spacing * 0.35f);
                Vector3 back = PointAt(head - i * spacing - spacing * 0.35f);
                cars[i].localPosition = (front + back) * 0.5f;
                cars[i].localRotation = Quaternion.LookRotation(front - back);
            }
        }

        private Vector3 PointAt(float distance)
        {
            distance = Mathf.Repeat(distance, total);
            int low = 0, high = path.Length;
            while (high - low > 1)
            {
                int middle = (low + high) / 2;
                if (lengths[middle] <= distance) low = middle;
                else high = middle;
            }

            return Vector3.Lerp(path[low], path[(low + 1) % path.Length], (distance - lengths[low]) / (lengths[low + 1] - lengths[low]));
        }
    }
}
