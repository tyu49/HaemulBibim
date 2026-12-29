using System;
using System.Collections;
using PrimeTween;
using UnityEngine;

namespace HaemulBibim.HealthWalk
{
    /// <summary>
    /// 전망대 입구에서 선생님들이 문을 부수고 쏟아져 나오는 인트로. 달리기와 같은 시계를 쓰므로 끊기지 않고 바로 출발한다.
    /// </summary>
    public sealed class HealthWalkIntro : MonoBehaviour
    {
        // 무리의 맨 앞이 문에 닿는 순간의 시계(틱)
        private const float BurstTick = -104f;

        [SerializeField] private Transform[] doors;
        [SerializeField] private ParticleSystem doorDust;
        [Tooltip("입구 건물의 앞면이 출발선에서 떨어진 거리")]
        [SerializeField] private float doorDistance = 26.4f;

        [Header("소리")]
        [SerializeField] private AudioSource effects;
        [SerializeField] private AudioSource waves;
        [SerializeField] private AudioClip thumpSound, burstSound, screamSound, gaspSound;

        public float DoorS => -doorDistance;

        /// <summary>stand는 출발선 사람들의 동작과 뒤돌아보는지, clock은 보여 줄 시각(틱)을 받는다.</summary>
        public IEnumerator Play(HealthWalkCamera view, Action<string, bool> stand, Action<float> clock, Action title)
        {
            clock(-400f);
            stand("PlayerWarm", false);
            waves.Play();

            // 1. 평화로운 해변. 멀리 전망대가 보인다.
            for (float t = 0f; t < 1.9f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 1.9f);
                view.LookAt(At(-5.6f + k * 1.2f, 1.5f - k * 0.5f, 0.75f + k * 0.35f), At(12f, 0.4f, 1.9f + k * 0.5f), 48f);
                yield return null;
            }

            // 2. 등 뒤의 문이 덜컹거린다.
            int thumps = 0;
            for (float t = 0f; t < 1.75f; t += Time.deltaTime)
            {
                if (thumps < 3 && t >= 0.25f + thumps * 0.5f) Thump(view, ++thumps);
                float k = t / 1.75f;
                view.LookAt(At(DoorS + 7.2f - k * 2f, -0.5f, 1.0f), At(DoorS, 0f, 1.75f), 46f - k * 5f, -3f);
                yield return null;
            }

            // 3. 다들 뒤를 돌아본다.
            stand("PlayerShock", true);
            effects.PlayOneShot(gaspSound);
            waves.Stop();
            for (float t = 0f; t < 0.85f; t += Time.deltaTime)
            {
                float k = 1f - Mathf.Pow(1f - t / 0.85f, 4f);
                view.LookAt(At(-4.6f + k * 1.1f, 0.35f, 0.85f), At(0f, 0f, 0.85f), 50f - k * 8f, 5f);
                yield return null;
            }

            // 4. 문이 터지고 쏟아져 나온다. 처음은 느리게
            Burst(view);
            float tick = BurstTick;
            for (float t = 0f; t < 2.3f; t += Time.deltaTime)
            {
                tick += Time.deltaTime * HealthWalkCourse.TicksPerSecond * Mathf.Lerp(0.15f, 0.85f, t * t / (2.3f * 2.3f));
                clock(tick);
                float k = t / 2.3f;
                view.LookAt(At(DoorS + 7.4f + k * 2.3f, -1.5f + k * 1.1f, 0.4f + k * 0.35f), At(DoorS + 1f + k * 3.5f, 0f, 1.3f), 50f + k * 14f, 6f - k * 10f);
                view.Shake(0.45f * k);
                yield return null;
            }

            // 5. 무리 앞에서 물러나 출발선 뒤로 넘어간다.
            stand("PlayerRun", false);
            title();
            float left = -tick / HealthWalkCourse.TicksPerSecond, total = left;
            Vector3 from = view.transform.position;
            Quaternion turned = view.transform.rotation;
            while (left > 0f)
            {
                left -= Time.deltaTime;
                clock(Mathf.Min(0f, -left * HealthWalkCourse.TicksPerSecond));
                float k = Mathf.SmoothStep(0f, 1f, 1f - left / total);
                Vector3 end = At(-4.1f, 0f, 2.55f);
                Quaternion look = Quaternion.LookRotation(At(5.5f, 0f, 0.75f) - end);
                Vector3 position = Vector3.Lerp(from, end, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 1.5f);
                // 무리를 보다가 바다 쪽으로 돌아 앞을 본다.
                float yaw = Mathf.LerpAngle(turned.eulerAngles.y, turned.eulerAngles.y - 179f, Mathf.SmoothStep(0f, 1f, k * 1.15f));
                Quaternion sweep = Quaternion.Euler(Mathf.LerpAngle(turned.eulerAngles.x, look.eulerAngles.x, k), yaw, 0f);
                view.Set(position, Quaternion.Slerp(sweep, look, Mathf.InverseLerp(0.75f, 1f, k)), Mathf.Lerp(52f, 62f, k));
                yield return null;
            }
        }

        private void Thump(HealthWalkCamera view, int count)
        {
            effects.PlayOneShot(thumpSound, 0.6f + count * 0.2f);
            view.Shake(0.35f + 0.2f * count);
            doorDust.Emit(6 + count * 5);
            for (int i = 0; i < doors.Length; i++)
                Tween.PunchLocalRotation(doors[i], new Vector3(0f, (i == 0 ? 1f : -1f) * (4f + 3f * count), 0f), 0.32f, 9f);
        }

        private void Burst(HealthWalkCamera view)
        {
            effects.PlayOneShot(burstSound);
            effects.PlayOneShot(screamSound);
            view.Shake(1.25f);
            doorDust.Emit(90);
            for (int i = 0; i < doors.Length; i++)
            {
                Transform door = doors[i];
                Tween.StopAll(door);
                float way = i == 0 ? -1f : 1f;
                Vector3 start = door.position;
                Quaternion turned = door.rotation;
                Tween.Custom(0f, 1f, 2.4f, t =>
                {
                    door.position = start + new Vector3(way * 7f * t, 6.5f * t - 7.5f * t * t, 15f * t);
                    door.rotation = Quaternion.Euler(t * 420f, way * t * 260f, way * t * 130f) * turned;
                }, Ease.OutSine).OnComplete(door, gone => gone.gameObject.SetActive(false));
            }
        }

        private static Vector3 At(float s, float x, float up) => HealthWalkTrack.At(s, x, up).position;
    }
}
