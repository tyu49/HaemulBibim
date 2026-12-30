using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 섬 둘레의 철길을 도는 기차. 평소에는 장식이라 각 PC에서 따로 움직이고,
    /// 지하철을 이용하면 잠시 맡아서 역에서 역으로 운행한다. 항상 한 방향으로만 달린다.
    /// </summary>
    public sealed class BoardTrain : MonoBehaviour
    {
        [Tooltip("맵 기준 좌표. 마지막 점은 첫 점과 이어진다.")]
        [SerializeField] private Vector3[] path = new Vector3[0];
        [SerializeField] private Transform[] cars = new Transform[0];
        [SerializeField] private float speed = 6f;
        [SerializeField] private float spacing = 3.7f;

        private float[] lengths;
        private float total, head, cruise;
        private bool held;

        private float HalfLength => (cars.Length - 1) * spacing * 0.5f;
        /// <summary>기차 한가운데의 위치</summary>
        public Vector3 Middle => PointNear(head);
        /// <summary>맨 뒤 칸의 위치</summary>
        public Vector3 Rear => WorldAt(head - HalfLength * 2f);
        /// <summary>기차가 달리는 방향. 카메라가 떨리지 않게 앞뒤로 넓게 잰다.</summary>
        public Vector3 Direction => HeadingNear(head);

        private void Awake()
        {
            lengths = new float[path.Length + 1];
            for (int i = 0; i < path.Length; i++)
                lengths[i + 1] = lengths[i] + Vector3.Distance(path[i], path[(i + 1) % path.Length]);
            total = lengths[path.Length];
            cruise = speed;
        }

        // 맵이 꺼지면 운행하던 연출도 끝난 것이다.
        private void OnDisable() => held = false;

        private void Update()
        {
            if (total <= 0f || held) return;

            cruise = Mathf.MoveTowards(cruise, speed, Time.deltaTime * speed * 0.8f);
            head = Mathf.Repeat(head + cruise * Time.deltaTime, total);
            PlaceCars();
        }

        /// <summary>이 지점과 가장 가까운 철길에 기차 한가운데가 오도록 멈추는 자리</summary>
        public float StopNear(Vector3 world)
        {
            Vector3 local = transform.InverseTransformPoint(world);
            int nearest = 0;
            float best = float.MaxValue;
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 gap = path[i] - local;
                gap.y = 0f;
                if (gap.sqrMagnitude >= best) continue;
                best = gap.sqrMagnitude;
                nearest = i;
            }

            return Mathf.Repeat(lengths[nearest] + HalfLength, total);
        }

        /// <summary>stop에 멈췄을 때 기차 한가운데의 위치와 달리는 방향</summary>
        public Vector3 PointNear(float stop) => WorldAt(stop - HalfLength);
        public Vector3 HeadingNear(float stop) => (WorldAt(stop - HalfLength + 6f) - WorldAt(stop - HalfLength - 6f)).normalized;

        /// <summary>한 자리에서 다른 자리까지 달리는 거리</summary>
        public float TravelLength(float from, float to) => Mathf.Repeat(to - from, total);

        /// <summary>기차를 맡아 정한 시간 동안 stop까지 달리고 그 자리에 세워 둔다. 다 쓰면 Release를 부른다.</summary>
        public IEnumerator DriveTo(float stop, float seconds, System.Func<float, float> ease)
        {
            held = true;
            float start = head;
            float distance = TravelLength(start, stop);
            for (float t = 0f; t < 1f && held;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / seconds);
                head = Mathf.Repeat(start + distance * ease(t), total);
                PlaceCars();
                yield return null;
            }
        }

        /// <summary>폭발에 튕긴 칸들이 철길에서 벗어나 기운다. 다시 달리면 제자리로 돌아온다.</summary>
        public IEnumerator Derail(float seconds)
        {
            var homes = System.Array.ConvertAll(cars, car => new Pose(car.localPosition, car.localRotation));
            for (float t = 0f; t < 1f && held;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / seconds);
                float fall = 1f - (1f - t) * (1f - t);
                for (int i = 0; i < cars.Length; i++)
                {
                    float side = i % 2 == 0 ? 1f : -1f;
                    cars[i].localPosition = homes[i].position + homes[i].rotation * new Vector3(side * 0.55f * fall, 1.5f * Mathf.Sin(Mathf.PI * t), 0f);
                    cars[i].localRotation = homes[i].rotation * Quaternion.Euler(-6f * fall, side * 17f * fall, side * -24f * fall);
                }
                yield return null;
            }
        }

        /// <summary>다시 장식용으로 천천히 출발한다.</summary>
        public void Release()
        {
            if (!held) return;
            held = false;
            cruise = 0f;
        }

        /// <summary>고가 철길이 차지하는 자리. 땅에 놓인 철길은 말을 가리지 않으므로 빈 목록이다.</summary>
        public IEnumerable<Bounds> ElevatedTrack()
        {
            const float ground = 4f;
            foreach (Vector3 point in path)
                if (point.y > ground) yield return new Bounds(transform.TransformPoint(point) + Vector3.down * 0.4f, new Vector3(2.6f, 1.2f, 2.6f));
        }

        private void PlaceCars()
        {
            for (int i = 0; i < cars.Length; i++)
            {
                Vector3 front = PointAt(head - i * spacing + spacing * 0.35f);
                Vector3 back = PointAt(head - i * spacing - spacing * 0.35f);
                cars[i].localPosition = (front + back) * 0.5f;
                cars[i].localRotation = Quaternion.LookRotation(front - back);
            }
        }

        private Vector3 WorldAt(float distance) => transform.TransformPoint(PointAt(distance));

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
