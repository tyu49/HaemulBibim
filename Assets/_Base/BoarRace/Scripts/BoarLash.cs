using UnityEngine;

namespace HaemulBibim.BoarRace
{
    /// <summary>채찍의 줄. 평소에는 손에서 늘어져 뒤로 휘날리고, 휘두르면 크게 말렸다가 목표까지 뻗어 끝이 튕긴다.</summary>
    [RequireComponent(typeof(LineRenderer))]
    public sealed class BoarLash : MonoBehaviour
    {
        /// <summary>휘두르기 시작해서 줄 끝이 목표에 닿을 때까지의 시간(초)</summary>
        public const float CrackTime = 0.16f;
        private const float Total = 0.5f;
        private const int Count = 18;
        private static readonly Color Leather = new(0.13f, 0.06f, 0.04f), Flash = new(1f, 0.93f, 0.72f);

        [SerializeField] private Transform tip;

        private readonly Vector3[] points = new Vector3[Count];
        private LineRenderer line;
        private Transform target;
        private Vector3 reach;
        private float age = -1f, side = 1f;

        private void Awake()
        {
            line = GetComponent<LineRenderer>();
            line.positionCount = Count;
            line.useWorldSpace = true;
        }

        /// <summary>aim이 없으면 owner 기준의 away 쪽 허공을 친다.</summary>
        public void Swing(Transform owner, Transform aim, Vector3 away)
        {
            target = aim;
            reach = away;
            root = owner;
            side = owner.InverseTransformDirection(aim != null ? aim.position - owner.position : owner.TransformVector(away)).x >= 0f ? 1f : -1f;
            age = 0f;
        }

        private Transform root;

        public void Draw(Transform owner, float speed)
        {
            root = owner;
            Vector3 hand = tip.position;
            Vector3 right = owner.right, up = Vector3.up, back = -owner.forward;
            if (age >= 0f) age += Time.deltaTime;
            if (age > Total) age = -1f;

            // 평소의 모양: 짧게 늘어져 바람에 물결친다.
            float wind = Mathf.Clamp01(speed / 15f);
            float strike = age < 0f ? 0f : age < CrackTime ? Mathf.Pow(age / CrackTime, 1.6f) : 1f - Mathf.SmoothStep(0f, 1f, (age - CrackTime - 0.06f) / (Total - CrackTime - 0.06f));
            Vector3 goal = target != null ? target.position + up * 0.95f : owner.TransformPoint(reach);
            for (int i = 0; i < Count; i++)
            {
                float k = i / (Count - 1f);
                Vector3 rest = hand + back * (k * 1.15f * wind) + Vector3.down * (k * Mathf.Lerp(0.9f, 0.35f, wind))
                    + right * (Mathf.Sin(Time.time * 17f - k * 7f) * 0.13f * k) + up * (Mathf.Sin(Time.time * 13f - k * 6f) * 0.08f * k);
                // 뻗는 동안에는 위로 부푼 고리가 손에서 끝으로 달려간다.
                float front = age < 0f ? 1f : Mathf.Clamp01(age / CrackTime);
                float hump = Mathf.Exp(-Mathf.Pow((k - front) * 4.2f, 2f)) * (1f - front * 0.55f);
                Vector3 thrown = Vector3.Lerp(hand, goal, k) + up * (hump * 1.9f + Mathf.Sin(k * Mathf.PI) * 0.35f) + right * (side * hump * 0.8f);
                if (age > CrackTime) thrown += up * (Mathf.Sin((age - CrackTime) * 60f - k * 9f) * 0.2f * k);
                points[i] = Vector3.Lerp(rest, thrown, strike);
            }
            line.SetPositions(points);
            line.widthMultiplier = Mathf.Lerp(0.06f, 0.26f, strike);
            // 휘두르는 동안에는 밝게 번쩍여 줄이 눈에 들어온다.
            line.startColor = Color.Lerp(Leather, Flash, strike * 0.6f);
            line.endColor = Color.Lerp(Leather, Flash, strike);
        }
    }
}
