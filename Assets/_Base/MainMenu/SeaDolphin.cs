using HaemulBibim.Board;
using UnityEngine;

namespace HaemulBibim.Menu
{
    /// <summary>
    /// 메인 메뉴 바다에서 돌고래 춤을 추는 플레이어. 물에서 뛰어올랐다가 잠수하기를 되풀이한다.
    /// 부모의 X축이 화면 좌우, Y=0이 수면이다.
    /// </summary>
    public sealed class SeaDolphin : MonoBehaviour
    {
        private static readonly int DolphinState = Animator.StringToHash("Base Layer.Dolphin");
        private static readonly Color EyeColor = new(0.015f, 0.019f, 0.027f);

        [SerializeField] private Animator avatar;
        [SerializeField] private ParticleSystem splash;
        [SerializeField] private Color color = Color.white;

        [Header("뛰기")]
        [SerializeField] private float range = 14f;
        [SerializeField] private float length = 20f;
        [SerializeField] private float height = 8f;
        [SerializeField] private float airTime = 2.1f;
        [Tooltip("물속에 숨는 깊이. 몸이 비치지 않을 만큼 깊게 둔다.")]
        [SerializeField] private float depth = 9f;
        [SerializeField] private Vector2 rest = new(0.3f, 1.4f);
        [SerializeField, Range(0f, 1f)] private float spinChance = 0.35f;
        [SerializeField] private int splashCount = 26;

        private Vector3 home, from, to;
        private float time, spin;
        private float side = 1f;

        private void Start()
        {
            home = from = transform.localPosition;
            if (avatar.TryGetComponent(out BoardPlayerMotion motion)) motion.SetColors(color, EyeColor);
            avatar.Play(DolphinState, 0, Random.value);
            avatar.speed = Random.Range(1.1f, 1.4f);
            side = Random.value < 0.5f ? -1f : 1f;
            // 첫 도약의 꼭대기가 배치한 자리에 오게 한다.
            from.x -= side * length * 0.5f;
            transform.localPosition = new Vector3(from.x, -depth, from.z);
            time = -Random.Range(0f, 2f);
            PickLeap();
        }

        private void Update()
        {
            float before = Height(time);
            time += Time.deltaTime;
            if (time < 0f) return;

            if (time >= airTime)
            {
                from = to;
                time = -Random.Range(rest.x, rest.y);
                PickLeap();
                transform.localPosition = new Vector3(from.x, -depth, from.z);
                return;
            }

            float u = time / airTime;
            float now = Height(time);
            Vector3 position = Vector3.Lerp(from, to, u);
            position.y = now;
            transform.localPosition = position;

            // 포물선의 기울기를 따라 머리부터 솟고 머리부터 들어간다.
            Vector3 velocity = to - from;
            velocity.y = -4f * (height + depth) * (2f * u - 1f);
            float roll = spin * Mathf.SmoothStep(0f, 360f, Mathf.InverseLerp(0.25f, 0.75f, u));
            transform.localRotation = Quaternion.LookRotation(velocity) * Quaternion.Euler(0f, 0f, roll);

            if (before < 0f != now < 0f) Splash(position, now < 0f ? 1.3f : 1f);
        }

        private float Height(float t)
        {
            float x = 2f * Mathf.Clamp01(t / airTime) - 1f;
            return height - (height + depth) * x * x;
        }

        /// <summary>제자리에서 너무 멀어지면 물속에서 돌아선다.</summary>
        private void PickLeap()
        {
            float offset = from.x - home.x;
            if (Mathf.Abs(offset) > range * 0.5f) side = -Mathf.Sign(offset);
            float z = Mathf.Clamp(from.z + Random.Range(-6f, 6f), home.z - 6f, home.z + 6f);
            to = new Vector3(from.x + side * length * Random.Range(0.8f, 1.1f), 0f, z);
            spin = Random.value < spinChance ? side : 0f;
        }

        private void Splash(Vector3 position, float power)
        {
            position.y = 0f;
            Vector3 center = transform.parent.TransformPoint(position);
            for (int i = 0; i < splashCount; i++)
            {
                Vector2 around = Random.insideUnitCircle;
                splash.Emit(new ParticleSystem.EmitParams
                {
                    position = center + new Vector3(around.x, 0f, around.y) * 1.6f,
                    velocity = new Vector3(around.x * 5f, Random.Range(5f, 12f), around.y * 5f) * power,
                    startSize = Random.Range(0.3f, 0.95f) * power,
                    startLifetime = Random.Range(0.7f, 1.2f)
                }, 1);
            }
        }
    }
}
