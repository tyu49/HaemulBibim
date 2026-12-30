using UnityEngine;

namespace HaemulBibim.SubwayBoss
{
    /// <summary>
    /// 2페이즈의 쌍절곤. 손에 쥔 단소 끝에 단소 두 자루를 사슬로 이었다.
    /// 뒤의 두 자루는 애니메이션이 아니라 점과 길이만으로 흔들리므로, 휘두르면 저절로 채찍처럼 따라온다.
    /// </summary>
    public sealed class BossNunchaku : MonoBehaviour
    {
        [Tooltip("손에 쥔 단소와 그 끝")]
        [SerializeField] private Transform held, tip;
        [Tooltip("사슬로 이어질 단소 두 자루")]
        [SerializeField] private Transform[] parts;
        [Tooltip("사슬 고리. 앞의 절반은 첫 이음매, 나머지는 둘째 이음매")]
        [SerializeField] private Transform[] links;
        [SerializeField] private TrailRenderer trail;
        [SerializeField] private float length = 1.55f, chain = 0.42f, thickness = 4.6f;
        [Tooltip("이어진 뒤 손에 쥔 자루의 길이 비율")]
        [SerializeField] private float heldShare = 0.62f;
        [SerializeField] private float gravity = 16f;

        private const float Step = 1f / 150f, Floor = 0.14f, ModelLength = 0.6f, ModelBack = 0.13f;

        private readonly Vector3[] now = new Vector3[4], old = new Vector3[4];
        private Vector3 heldScale, lastTip;
        private float share, left;
        private bool isLinked;

        public bool IsLinked => isLinked;
        /// <summary>맨 끝. 휘두르는 자국과 번쩍임이 여기서 난다.</summary>
        public Vector3 End => now[3];

        private void Awake()
        {
            heldScale = held.localScale;
            trail.emitting = false;
            Hide();
        }

        public void Trail(bool isOn) => trail.emitting = isOn && isLinked;

        /// <summary>0이면 단소 한 자루, 1이면 다 이어진 쌍절곤이다. 그 사이에는 두 자루가 돌며 날아온다.</summary>
        public void Grow(float amount)
        {
            if (amount <= 0f)
            {
                if (share > 0f) Hide();
                return;
            }
            share = amount;
            if (amount < 1f || isLinked) return;
            isLinked = true;
            lastTip = tip.position;
            // 날아오던 자리에서 그대로 이어 받는다.
            for (int i = 0; i < 2; i++)
            {
                now[i * 2] = old[i * 2] = parts[i].position - parts[i].up * (ModelBack * length / ModelLength);
                now[i * 2 + 1] = old[i * 2 + 1] = now[i * 2] + parts[i].up * length;
            }
            foreach (Transform link in links) link.gameObject.SetActive(true);
        }

        private void Hide()
        {
            share = 0f;
            isLinked = false;
            held.localScale = heldScale;
            foreach (Transform part in parts) part.gameObject.SetActive(false);
            foreach (Transform link in links) link.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (share <= 0f) return;
            if (!isLinked)
            {
                Gather();
                return;
            }
            held.localScale = Vector3.Lerp(held.localScale, new Vector3(heldScale.x, heldScale.y * heldShare, heldScale.z), 1f - Mathf.Exp(-14f * Time.deltaTime));
            Swing(Mathf.Min(Time.deltaTime, 0.1f));
            for (int i = 0; i < 2; i++) Put(parts[i], now[i * 2], now[i * 2 + 1], 1f);
            int half = links.Length / 2;
            for (int i = 0; i < links.Length; i++)
            {
                bool isFirst = i < half;
                Vector3 a = isFirst ? tip.position : now[1], b = isFirst ? now[0] : now[2], way = b - a;
                links[i].position = Vector3.Lerp(a, b, (i % half + 0.5f) / half);
                if (way.sqrMagnitude > 0.0001f) links[i].rotation = Quaternion.LookRotation(way) * Quaternion.Euler(0f, 0f, i % 2 * 90f);
            }
        }

        // 치켜든 단소를 돌며 좁혀 들어온다.
        private void Gather()
        {
            float close = Mathf.SmoothStep(0f, 1f, share / 0.8f), size = Mathf.Clamp01(share * 6f);
            for (int i = 0; i < 2; i++)
            {
                float angle = share * 11f + i * Mathf.PI;
                var side = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 middle = tip.position + side * 2.6f + Vector3.up * (0.6f * Mathf.Sin(share * 9f + i * 2f)), way = Quaternion.AngleAxis(share * 700f, side) * Vector3.up;
                // 마지막에는 손에 쥔 단소와 한 줄로 늘어선다.
                Vector3 line = held.up, place = tip.position + line * (chain + length * 0.5f + i * (length + chain));
                middle = Vector3.Lerp(middle, place, close);
                way = Vector3.Slerp(way, line, close);
                Put(parts[i], middle - way * length * 0.5f, middle + way * length * 0.5f, size);
            }
        }

        private void Put(Transform part, Vector3 a, Vector3 b, float size)
        {
            Vector3 way = (b - a).normalized;
            float scale = length / ModelLength;
            part.gameObject.SetActive(true);
            part.SetPositionAndRotation(a + way * (ModelBack * scale), Quaternion.FromToRotation(Vector3.up, way));
            part.localScale = new Vector3(thickness, scale, thickness) * size;
        }

        private void Swing(float delta)
        {
            left += delta;
            int steps = Mathf.FloorToInt(left / Step);
            left -= steps * Step;
            Vector3 from = lastTip;
            for (int s = 1; s <= steps; s++)
            {
                Vector3 root = Vector3.Lerp(from, tip.position, (float)s / steps);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 move = (now[i] - old[i]) * 0.994f;
                    old[i] = now[i];
                    now[i] += move + Vector3.down * (gravity * Step * Step);
                }
                for (int turn = 0; turn < 10; turn++)
                {
                    Vector3 way = now[0] - root;
                    if (way.magnitude > chain) now[0] = root + way.normalized * chain;
                    Keep(0, 1, length, false);
                    Keep(1, 2, chain, true);
                    Keep(2, 3, length, false);
                    for (int i = 0; i < 4; i++) Block(i);
                }
            }
            if (steps > 0) lastTip = tip.position;
        }

        private void Keep(int a, int b, float far, bool isLoose)
        {
            Vector3 way = now[b] - now[a];
            float away = way.magnitude;
            if (away < 0.0001f || isLoose && away <= far) return;
            Vector3 fix = way * (0.5f * (away - far) / away);
            now[a] += fix;
            now[b] -= fix;
        }

        // 바닥과 몸을 뚫지 않는다. 바닥에서는 끌리며 느려진다.
        private void Block(int i)
        {
            if (now[i].y < Floor)
            {
                now[i].y = Floor;
                old[i] = Vector3.Lerp(old[i], now[i], 0.02f);
            }
            if (now[i].y > 2.9f) return;
            Vector3 center = transform.position;
            var flat = new Vector2(now[i].x - center.x, now[i].z - center.z);
            float away = flat.magnitude;
            if (away > 0.7f || away < 0.001f) return;
            flat *= 0.7f / away;
            now[i] = new Vector3(center.x + flat.x, now[i].y, center.z + flat.y);
        }
    }
}
