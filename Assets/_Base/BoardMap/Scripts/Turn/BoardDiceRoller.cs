using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 주사위 두 개를 물리로 굴린다. 던지는 과정을 미리 계산해 녹화한 뒤, 멈춘 윗면이
    /// 서버가 정한 눈이 되도록 모델만 돌려 놓고 재생한다. 그래서 굴림은 진짜 물리이고 결과는 전원이 같다.
    /// </summary>
    public sealed class BoardDiceRoller : MonoBehaviour
    {
        [SerializeField] private Transform[] dice = new Transform[2];
        [SerializeField] private Camera diceCamera;
        [SerializeField] private float trayRadius = 2.9f;
        [SerializeField] private float gravity = 32f;
        [SerializeField] private float maxSeconds = 1.6f;

        // 모델에서 눈이 있는 방향. 1의 반대는 6, 2의 반대는 5, 3의 반대는 4.
        private static readonly Vector3[] FaceNormals =
        {
            Vector3.up, Vector3.forward, Vector3.right, Vector3.left, Vector3.back, Vector3.down
        };

        private struct Pose
        {
            public Vector3 Position;
            public Quaternion Rotation;
        }

        private readonly Rigidbody[] bodies = new Rigidbody[2];
        private readonly List<Pose>[] poses = { new List<Pose>(), new List<Pose>() };
        private readonly List<float> hits = new List<float>();
        private Transform arena;

        public Camera Camera => diceCamera;

        private void Awake()
        {
            BuildArena();
            Show(false);
        }

        public void Show(bool visible)
        {
            diceCamera.enabled = visible;
            foreach (Transform child in transform)
                if (child != arena && child != diceCamera.transform) child.gameObject.SetActive(visible);
        }

        /// <summary>주사위 몸통 색을 바꾼다. null이면 원래 색이다.</summary>
        public void SetTint(Color? color)
        {
            MaterialPropertyBlock block = null;
            if (color.HasValue)
            {
                block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", color.Value);
            }

            foreach (Transform die in dice)
            foreach (Renderer part in die.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = part.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] != null && materials[i].name.StartsWith("Dice_Body")) part.SetPropertyBlock(block, i);
            }
        }

        /// <summary>first, second가 나오도록 굴린다. onHit에는 부딪힌 세기(0~1)가 전달된다.</summary>
        public IEnumerator Play(int first, int second, int seed, Action<float> onHit)
        {
            Record(seed);

            int last = poses[0].Count - 1;
            Quaternion[] offsets = { FaceUp(poses[0][last].Rotation, first), FaceUp(poses[1][last].Rotation, second) };
            float length = last * Time.fixedDeltaTime;
            float rate = Mathf.Max(1f, length / maxSeconds);

            Show(true);
            foreach (Transform die in dice) die.localScale = Vector3.one;
            int nextHit = 0;
            for (float time = 0f; ; time += Time.deltaTime * rate)
            {
                float frame = Mathf.Min(time / Time.fixedDeltaTime, last);
                int from = Mathf.Min((int)frame, last - 1);
                for (int i = 0; i < 2; i++)
                {
                    Pose a = poses[i][from], b = poses[i][from + 1];
                    dice[i].localPosition = Vector3.Lerp(a.Position, b.Position, frame - from);
                    dice[i].localRotation = Quaternion.Slerp(a.Rotation, b.Rotation, frame - from) * offsets[i];
                }

                while (nextHit < hits.Count && hits[nextHit] <= time)
                {
                    onHit?.Invoke(1f - nextHit / (float)hits.Count);
                    nextHit++;
                }

                if (time >= length) break;
                yield return null;
            }

            yield return Present();
        }

        /// <summary>멈춘 주사위 둘을 카메라 앞으로 들어 올려 나란히 보여준다.</summary>
        private IEnumerator Present()
        {
            yield return new WaitForSeconds(0.16f);

            Vector3 toCamera = (diceCamera.transform.localPosition - Vector3.up).normalized;
            Quaternion tilt = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, toCamera, 0.7f));
            bool swap = dice[0].localPosition.x > dice[1].localPosition.x;
            var from = new Pose[2];
            var to = new Pose[2];
            for (int i = 0; i < 2; i++)
            {
                from[i] = new Pose { Position = dice[i].localPosition, Rotation = dice[i].localRotation };

                // 윗면은 그대로 두고 옆으로 비틀린 각도만 바로잡는다.
                Vector3 side = from[i].Rotation * Vector3.right;
                if (Mathf.Abs(side.y) > 0.5f) side = from[i].Rotation * Vector3.forward;
                float yaw = Mathf.Atan2(side.z, side.x) * Mathf.Rad2Deg;
                float straighten = Mathf.DeltaAngle(Mathf.Round(yaw / 90f) * 90f, yaw);
                to[i].Position = new Vector3((i == 0) != swap ? -1.15f : 1.15f, 2.2f, 0.2f);
                to[i].Rotation = tilt * Quaternion.Euler(0f, straighten, 0f) * from[i].Rotation;
            }

            for (float t = 0f; t < 1f; )
            {
                t = Mathf.Min(1f, t + Time.deltaTime / 0.24f);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                for (int i = 0; i < 2; i++)
                {
                    dice[i].localPosition = Vector3.Lerp(from[i].Position, to[i].Position, eased);
                    dice[i].localRotation = Quaternion.Slerp(from[i].Rotation, to[i].Rotation, eased);
                    dice[i].localScale = Vector3.one * Mathf.Lerp(1f, 1.75f, eased);
                }

                yield return null;
            }
        }

        private void Record(int seed)
        {
            // 서로 기대어 비스듬히 멈추면 다시 던진다.
            for (int attempt = 0; attempt < 12; attempt++)
                if (Simulate(new System.Random(seed + attempt * 7919))) return;
        }

        private bool Simulate(System.Random random)
        {
            float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

            hits.Clear();
            arena.gameObject.SetActive(true);
            for (int i = 0; i < 2; i++)
            {
                poses[i].Clear();
                float side = i == 0 ? -1f : 1f;
                Transform body = bodies[i].transform;
                body.localPosition = new Vector3(side * Range(1.1f, 1.6f), Range(3.2f, 4.2f), Range(-1.6f, -1f));
                body.localRotation = Quaternion.Euler(Range(0f, 360f), Range(0f, 360f), Range(0f, 360f));
                bodies[i].position = body.position;
                bodies[i].rotation = body.rotation;
                bodies[i].linearVelocity = new Vector3(-side * Range(1f, 4f), Range(-2f, 2f), Range(4f, 8f));
                bodies[i].angularVelocity = new Vector3(Range(12f, 24f), Range(-14f, 14f), Range(-20f, 20f));
            }

            SimulationMode previous = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            Physics.SyncTransforms();

            float step = Time.fixedDeltaTime;
            float lastHit = -1f;
            int still = 0;
            for (int n = 0; n < 200 && still < 6; n++)
            {
                bool moving = false;
                for (int i = 0; i < 2; i++)
                {
                    poses[i].Add(new Pose { Position = bodies[i].transform.localPosition, Rotation = bodies[i].transform.localRotation });
                    bodies[i].AddForce(Vector3.down * gravity, ForceMode.Acceleration);
                }

                Vector3 before0 = bodies[0].linearVelocity, before1 = bodies[1].linearVelocity;
                Physics.Simulate(step);

                Vector3 fall = Vector3.down * gravity * step;
                float impact = Mathf.Max((bodies[0].linearVelocity - before0 - fall).magnitude, (bodies[1].linearVelocity - before1 - fall).magnitude);
                if (impact > 2.5f && n * step - lastHit > 0.06f)
                {
                    lastHit = n * step;
                    hits.Add(lastHit);
                }

                for (int i = 0; i < 2; i++)
                    moving |= bodies[i].linearVelocity.sqrMagnitude > 0.01f || bodies[i].angularVelocity.sqrMagnitude > 0.04f;
                still = moving ? 0 : still + 1;
            }

            Physics.simulationMode = previous;
            arena.gameObject.SetActive(false);

            return still >= 6 && IsFlat(bodies[0].transform.localRotation) && IsFlat(bodies[1].transform.localRotation);
        }

        private static bool IsFlat(Quaternion rotation)
        {
            Vector3 up = Quaternion.Inverse(rotation) * Vector3.up;
            return Mathf.Max(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)) > 0.995f;
        }

        /// <summary>멈춘 자세에서 value 눈이 위로 오게 하는, 정육면체를 겹쳐 돌리는 회전.</summary>
        private static Quaternion FaceUp(Quaternion rest, int value)
        {
            Vector3 up = Quaternion.Inverse(rest) * Vector3.up;
            Quaternion best = Quaternion.identity;
            float bestDot = -2f;
            for (int x = 0; x < 4; x++)
            for (int y = 0; y < 4; y++)
            for (int z = 0; z < 4; z++)
            {
                Quaternion candidate = Quaternion.Euler(x * 90f, y * 90f, z * 90f);
                float dot = Vector3.Dot(candidate * FaceNormals[value - 1], up);
                if (dot <= bestDot + 0.001f) continue;
                best = candidate;
                bestDot = dot;
            }

            return best;
        }

        private void BuildArena()
        {
            arena = new GameObject("DicePhysics").transform;
            arena.SetParent(transform, false);
            var material = new PhysicsMaterial { bounciness = 0.35f, dynamicFriction = 0.45f, staticFriction = 0.5f };

            AddBox(new Vector3(0f, -0.5f, 0f), Quaternion.identity, new Vector3(12f, 1f, 12f), material);
            const int sides = 12;
            for (int i = 0; i < sides; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 360f / sides * i, 0f);
                AddBox(turn * new Vector3(0f, 5f, trayRadius + 0.5f), turn, new Vector3(3f, 12f, 1f), material);
            }

            for (int i = 0; i < 2; i++)
            {
                var body = new GameObject("DiceBody") { hideFlags = HideFlags.DontSave };
                body.transform.SetParent(arena, false);
                body.AddComponent<BoxCollider>().material = material;
                bodies[i] = body.AddComponent<Rigidbody>();
                bodies[i].useGravity = false;
                bodies[i].maxAngularVelocity = 40f;
                bodies[i].collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }

            arena.gameObject.SetActive(false);
        }

        private void AddBox(Vector3 position, Quaternion rotation, Vector3 size, PhysicsMaterial material)
        {
            var wall = new GameObject("Wall");
            wall.transform.SetParent(arena, false);
            wall.transform.localPosition = position;
            wall.transform.localRotation = rotation;
            var box = wall.AddComponent<BoxCollider>();
            box.size = size;
            box.material = material;
        }
    }
}
