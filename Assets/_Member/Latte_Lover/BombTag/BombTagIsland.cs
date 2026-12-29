using System;
using UnityEngine;

namespace HaemulBibim.BombTag
{
    [DisallowMultipleComponent]
    public sealed class BombTagIsland : MonoBehaviour
    {
        public Transform land, obstacles, foam, glints;
        public Transform[] spawns;
        public Camera overview;
        public bool autoPlay = true;
        [Min(.1f)] public float riseSeconds = 3f;
        [Min(.1f)] public float rainSeconds = 1.65f;

        public bool IsReady { get; private set; }
        public event Action Ready;
        Vector3[] homes;
        Collider[] solids;
        float time;
        bool playing;
        const float Wait = .4f;

        void Awake()
        {
            homes = new Vector3[obstacles.childCount];
            for (int i = 0; i < homes.Length; i++) homes[i] = obstacles.GetChild(i).localPosition;
            solids = land.GetComponentsInChildren<Collider>(true);
            if (autoPlay) Replay();
            else FinishIntro();
        }

        public void Replay()
        {
            foreach (var c in solids) c.enabled = false;
            time = 0;
            IsReady = false;
            playing = true;
            SampleIntro(0);
        }

        void Update()
        {
            if (playing)
            {
                time += Time.deltaTime;
                if (time >= Wait + riseSeconds + rainSeconds) FinishIntro();
                else SampleIntro(time);
            }
            else FitCamera(1f, 0f);
            float t = Time.time;
            glints.localPosition = new Vector3(.16f * Mathf.Sin(t), .006f * Mathf.Cos(2f*t), .07f * Mathf.Sin(1.3f*t));
            if (IsReady) foam.localScale = Vector3.one * (1f + .006f * Mathf.Sin(t * 2f));
        }

        public void FinishIntro()
        {
            if (IsReady) return;
            playing = false;
            SampleIntro(Wait + riseSeconds + rainSeconds + .1f);
            foreach (var c in solids) c.enabled = true;
            IsReady = true;
            Ready?.Invoke();
        }

        static float Back(float k)
        {
            float x = k - 1f;
            return 1 + x * x * (1.75f * x + .75f);
        }

        // Same rise curve as BoardMapTransition, scaled for the smaller island.
        void SampleIntro(float seconds)
        {
            float k = Mathf.Clamp01((seconds - Wait) / riseSeconds);
            float rain = Mathf.Clamp01((seconds - Wait - riseSeconds) / rainSeconds);
            float y = -6.5f * (1f - Back(k));
            land.localPosition = Vector3.up * y;
            land.localRotation = Quaternion.Euler(0, 0, 1.5f * (1f-k));
            foam.gameObject.SetActive(y > -1.16f);
            foam.localScale = Vector3.one * (1f + .072f * Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.45f, 1f, k)));
            for (int i = 0; i < homes.Length; ++i)
            {
                var item = obstacles.GetChild(i);
                float u = Mathf.Clamp01((rain - .60f * i / Mathf.Max(1, homes.Length - 1)) / .40f);
                item.gameObject.SetActive(u > 0f);
                if (u <= 0f) continue;
                float fall = Mathf.Clamp01(u / .68f);
                float squash = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.68f, 1f, u));
                item.localPosition = homes[i] + Vector3.up * (8f * (1f - fall * fall));
                item.localScale = new Vector3(1 + .07f*squash, 1 - .15f*squash, 1 + .07f*squash);
            }
            FitCamera(Mathf.SmoothStep(0,1,(k+rain)*.5f), .048f * (1-k*k) * Mathf.Clamp01(k*5));
        }

        void FitCamera(float mix, float shake)
        {
            if (!overview) return;
            var turn = Quaternion.Euler(Mathf.Lerp(44f, 61f, mix), 0, 0);
            var aim = transform.position + Vector3.up * Mathf.Lerp(-.65f, -.18f, mix);
            aim += shake * new Vector3(Mathf.Sin(52*time), Mathf.Sin(73*time), 0);
            overview.transform.SetPositionAndRotation(aim - turn * Vector3.forward * 34, turn);
            overview.orthographicSize = Mathf.Max(Mathf.Lerp(11.8f, 9.55f, mix), 10.75f / Mathf.Max(.1f, overview.aspect));
        }
    }
}
