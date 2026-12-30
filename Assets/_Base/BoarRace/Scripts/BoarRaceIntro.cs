using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.BoarRace
{
    /// <summary>출발 전의 연출. 멧돼지의 눈앞에서 시작해 출발선을 훑고, 뛰어넘을 골짜기를 보여 준 뒤 내 등 뒤로 온다.</summary>
    public sealed class BoarRaceIntro : MonoBehaviour
    {
        [SerializeField] private AudioSource effects, wind;
        [SerializeField] private AudioClip snortSound, gruntSound, hoofSound, whipSound;

        /// <summary>mine은 카메라가 마지막에 갈 자리</summary>
        public IEnumerator Play(BoarRaceCamera view, IReadOnlyList<BoarMount> mounts, int mine, float mineX, Action title)
        {
            wind.Play();
            BoarMount star = mounts[mine];

            // 1. 앞발로 땅을 긁으며 콧김을 뿜는 얼굴
            int digs = 0;
            for (float t = 0f; t < 2.1f; t += Time.deltaTime)
            {
                float k = t / 2.1f;
                star.Paw(t * 1.7f);
                if (digs < 3 && t >= 0.35f + digs * 0.6f)
                {
                    digs++;
                    star.Kick();
                    effects.PlayOneShot(hoofSound, 0.8f);
                    if (digs == 2)
                    {
                        star.Snort();
                        effects.PlayOneShot(snortSound);
                        view.Shake(0.5f);
                    }
                }
                Transform boar = star.transform;
                view.LookAt(boar.TransformPoint(new Vector3(0.75f - k * 0.35f, 0.42f + k * 0.12f, 3.15f - k * 0.55f)), boar.TransformPoint(new Vector3(0f, 0.86f, 0.9f)), 40f, 5f - k * 3f);
                yield return null;
            }

            // 2. 나란히 선 모두를 낮게 훑는다.
            float edge = mounts.Count * 1.35f + 1.2f;
            effects.PlayOneShot(gruntSound);
            for (float t = 0f; t < 1.9f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 1.9f);
                foreach (BoarMount mount in mounts) mount.Paw(t * 1.5f + mount.transform.GetSiblingIndex() * 0.3f);
                float x = Mathf.Lerp(edge, -edge, k);
                view.LookAt(At(3.9f, x, 0.75f), At(-0.4f, x * 0.55f, 1.35f), 47f, -4f + 8f * k);
                yield return null;
            }

            // 3. 하늘에서 내려다본 협곡과 골짜기
            float gap = BoarCourse.Leaps[0];
            for (float t = 0f; t < 2.1f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 2.1f);
                view.LookAt(At(gap - 46f + k * 34f, 11f - k * 9f, 17f - k * 9.5f), At(gap + 26f + k * 40f, 0f, 1f - k * 1.5f), 58f + k * 10f, -7f * (1f - k));
                yield return null;
            }

            // 4. 제목과 함께 내 등 뒤로
            title();
            effects.PlayOneShot(whipSound);
            star.Whip(null);
            Vector3 chase = At(-4.7f, mineX * 0.8f, 2.65f), ahead = At(7.5f, mineX * 0.68f, 0.9f);
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                float k = 1f - Mathf.Pow(1f - t / 1.5f, 3f);
                view.LookAt(Vector3.Lerp(At(-1.5f, mineX + 5.5f, 1.1f), chase, k), Vector3.Lerp(At(0.5f, mineX, 1.2f), ahead, k), Mathf.Lerp(44f, 56f, k));
                yield return null;
            }
        }

        private static Vector3 At(float s, float x, float up) => BoarTrack.At(s, x, up).position;
    }
}
