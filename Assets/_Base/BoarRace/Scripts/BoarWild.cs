using PrimeTween;
using UnityEngine;

namespace HaemulBibim.BoarRace
{
    /// <summary>아무도 타지 않은 멧돼지의 모습. 길에 뛰어든 야생 멧돼지와, 갈아탄 사람이 두고 간 멧돼지에 쓴다.</summary>
    public sealed class BoarWild : MonoBehaviour
    {
        [SerializeField] private Transform boar;
        [SerializeField] private Transform head, tail;
        [SerializeField] private Transform[] legs;
        [SerializeField] private Renderer[] hides;
        [SerializeField] private ParticleSystem dust;
        [Tooltip("멀리서도 보이게 머리 위에 띄우는 표시와 채찍이 닿는다는 표시")]
        [SerializeField] private Transform sign, aim;

        private static readonly float[] LegPhase = { 0f, 0.12f, 0.52f, 0.64f };

        private Vector3 home;
        private Quaternion headTurn, tailTurn;
        private Quaternion[] legTurn;
        private float stride, dustLeft, lean, away, strayS, strayX, straySide;
        private bool isStray;

        private void Awake()
        {
            home = boar.localPosition;
            headTurn = head.localRotation;
            tailTurn = tail.localRotation;
            legTurn = System.Array.ConvertAll(legs, leg => leg.localRotation);
            aim.gameObject.SetActive(false);
        }

        public void SetHide(Material hide)
        {
            foreach (Renderer part in hides) part.sharedMaterial = hide;
        }

        public void Run(float s, float x, float speed, float sideSpeed, Transform view)
        {
            lean = Mathf.Lerp(lean, Mathf.Clamp(sideSpeed / 9f, -1f, 1f), 1f - Mathf.Exp(-10f * Time.deltaTime));
            transform.SetPositionAndRotation(BoarTrack.At(s, x).position, BoarTrack.Facing(s) * Quaternion.Euler(0f, lean * 38f, -lean * 12f));
            // 몸이 작은 만큼 발을 더 자주 굴러 허둥지둥 달아나는 것처럼 보인다.
            stride += Mathf.Clamp(speed / 4.2f, 0f, 3.8f) * Time.deltaTime;
            float wave = stride * Mathf.PI * 2f;
            for (int i = 0; i < legs.Length; i++) legs[i].localRotation = Quaternion.Euler(Mathf.Sin(wave + LegPhase[i] * Mathf.PI * 2f) * 46f, 0f, 0f) * legTurn[i];
            float pitch = Mathf.Sin(wave + 1.1f) * 8f;
            boar.localPosition = home + Vector3.up * (Mathf.Abs(Mathf.Sin(wave + 0.5f)) * 0.17f);
            boar.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            head.localRotation = Quaternion.Euler(-pitch * 1.25f, Mathf.Sin(Time.time * 5f) * 9f, 0f) * headTurn;
            tail.localRotation = Quaternion.Euler(Mathf.Sin(wave * 2f) * 20f, Mathf.Sin(Time.time * 9f) * 20f, 0f) * tailTurn;
            sign.rotation = aim.rotation = view.rotation;
            // 멀리서 나타나도 표시가 먼저 눈에 들어온다.
            sign.localScale = Vector3.one * Mathf.Clamp(Vector3.Distance(view.position, transform.position) * 0.085f, 1f, 3.6f);
            sign.localPosition = Vector3.up * (1.7f + sign.localScale.y * 0.5f + Mathf.Abs(Mathf.Sin(Time.time * 5f)) * 0.3f);
            if ((dustLeft -= Time.deltaTime) > 0f) return;
            dustLeft = 0.03f;
            dust.Emit(1);
        }

        public void SetAim(bool visible)
        {
            if (aim.gameObject.activeSelf == visible) return;
            aim.gameObject.SetActive(visible);
            sign.gameObject.SetActive(!visible);
            if (visible) Tween.Scale(aim, 1.8f, 1f, 0.14f, Ease.OutQuad);
        }

        /// <summary>태우던 사람이 뛰어내렸다. 길가로 달아나 사라진다.</summary>
        public void Leave(float s, float x, float speed)
        {
            isStray = true;
            sign.gameObject.SetActive(false);
            strayS = s;
            strayX = x;
            away = Mathf.Max(8f, speed);
            straySide = x >= 0f ? 1f : -1f;
        }

        private void Update()
        {
            if (!isStray) return;
            away = Mathf.MoveTowards(away, 7f, Time.deltaTime * 6f);
            strayS += away * Time.deltaTime;
            strayX += straySide * 7f * Time.deltaTime;
            Run(strayS, strayX, away, straySide * 7f, transform);
            if (Mathf.Abs(strayX) > BoarCourse.HalfWidth + 6f) Destroy(gameObject);
        }
    }
}
