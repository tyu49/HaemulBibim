using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.SubwayBoss
{
    /// <summary>날아가는 음표와 퍼지는 음파. 나온 틱만 알면 되므로 모두의 화면에서 같은 자리에 보인다.</summary>
    public sealed class FightShots : MonoBehaviour
    {
        [SerializeField] private GameObject notePrefab;
        [Tooltip("반지름 1인 띠")]
        [SerializeField] private GameObject ringPrefab;

        private sealed class Flying
        {
            public Shot Shot;
            public Transform Body;
            public LineRenderer Line;
        }

        private const int Corners = 72;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private readonly List<Flying> flying = new();
        private MaterialPropertyBlock colors;

        private void Awake()
        {
            colors = new MaterialPropertyBlock();
            notePrefab.SetActive(false);
            ringPrefab.SetActive(false);
        }

        public void Add(Shot shot)
        {
            // 한꺼번에 쏜 것은 여기서 하나씩 나눈다.
            foreach (Shot each in shot.Split()) AddOne(each);
        }

        private void AddOne(Shot shot)
        {
            GameObject body = Instantiate(shot.IsRing ? ringPrefab : notePrefab, transform);
            flying.Add(new Flying { Shot = shot, Body = body.transform, Line = body.GetComponentInChildren<LineRenderer>(true) });
            if (shot.Kind != ShotKind.Fan) return;
            body.transform.localScale = Vector3.one * 0.85f;
            colors.SetColor(BaseColor, new Color(4.2f, 1.5f, 0.25f));
            foreach (MeshRenderer part in body.GetComponentsInChildren<MeshRenderer>(true)) part.SetPropertyBlock(colors);
        }

        public void Clear()
        {
            foreach (Flying item in flying) Destroy(item.Body.gameObject);
            flying.Clear();
        }

        public void Show(float tick)
        {
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                Flying item = flying[i];
                Shot shot = item.Shot;
                float age = shot.Age(tick);
                item.Body.gameObject.SetActive(age >= 0f);
                if (shot.IsOver(tick))
                {
                    Destroy(item.Body.gameObject);
                    flying.RemoveAt(i);
                    continue;
                }
                if (age < 0f) continue;
                if (shot.IsRing) ShowRing(item, age);
                else
                {
                    float far = age * shot.Speed;
                    item.Body.SetPositionAndRotation(
                        new Vector3(shot.X + Mathf.Sin(shot.Yaw) * far, 1.15f + 1.1f * Mathf.Exp(-far * 0.55f) + Mathf.Sin(age * 14f + shot.Id) * 0.1f, shot.Z + Mathf.Cos(shot.Yaw) * far),
                        Quaternion.Euler(0f, shot.Yaw * Mathf.Rad2Deg + 90f + Mathf.Sin(age * 9f) * 35f, Mathf.Sin(age * 12f) * 14f));
                }
            }
        }

        private void ShowRing(Flying item, float age)
        {
            bool isWave = item.Shot.Kind == ShotKind.Wave;
            float radius = Mathf.Max(0.05f, item.Shot.Radius(age)), life = Mathf.Clamp01((item.Shot.Seconds - age) * (isWave ? 5f : 3f));
            item.Body.position = new Vector3(item.Shot.X, 0f, item.Shot.Z);
            Transform wall = item.Body.GetChild(0);
            wall.localScale = new Vector3(radius, (isWave ? 1.5f : 0.85f + 0.12f * Mathf.Sin(age * 40f)) * life, radius);
            colors.SetColor(BaseColor, isWave ? new Color(2.7f, 1.25f, 0.4f, life) : new Color(5f, 0.75f, 0.5f, life));
            foreach (Renderer part in item.Body.GetComponentsInChildren<Renderer>()) part.SetPropertyBlock(colors);
            item.Line.positionCount = Corners;
            for (int i = 0; i < Corners; i++)
            {
                float angle = i * Mathf.PI * 2f / Corners;
                item.Line.SetPosition(i, new Vector3(Mathf.Sin(angle) * radius, 0.08f, Mathf.Cos(angle) * radius));
            }
        }
    }
}
