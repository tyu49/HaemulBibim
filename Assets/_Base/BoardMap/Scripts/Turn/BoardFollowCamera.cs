using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 차례인 말을 따라가는 카메라. 평소 방향은 북쪽 고정이라 칸의 그림이 바로 보인다.
    /// 건물이 말을 가리면 더 위에서 내려다본다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class BoardFollowCamera : MonoBehaviour
    {
        private static readonly string[] OccluderGroups = { "Buildings", "Landmarks", "Props" };
        private static readonly float[] Pitches = { 46f, 54f, 62f, 70f, 78f };

        [SerializeField] private float smoothTime = 0.28f;

        private Bounds[] occluders = new Bounds[0];
        private readonly System.Collections.Generic.List<Renderer> occluderParts = new System.Collections.Generic.List<Renderer>();
        private Transform target;
        private readonly System.Collections.Generic.List<Vector3> keepVisible = new System.Collections.Generic.List<Vector3>();
        private Vector3 fixedPoint, center, centerVelocity;
        private float distance, wantedDistance, distanceVelocity;
        private float pitch, wantedPitch, pitchVelocity;
        private float yaw, yawVelocity;
        private float shake, nextCheck;
        private bool following, manual;

        public Vector3 Center => center;
        public float Distance => distance;
        public float Pitch => pitch;
        public float Yaw => yaw;

        private void Awake() => ReadPose();

        /// <summary>말을 가릴 수 있는 건물을 새로 읽는다. 맵이 제자리에 다 놓인 뒤에 부른다.</summary>
        public void SetOccluders(BoardEraMap map)
        {
            var list = new System.Collections.Generic.List<Bounds>();
            occluderParts.Clear();
            foreach (string groupName in OccluderGroups)
            {
                Transform root = map.Group(groupName);
                if (root == null) continue;
                foreach (Renderer part in root.GetComponentsInChildren<Renderer>())
                {
                    if (part.bounds.size.y <= 2.5f) continue;
                    list.Add(part.bounds);
                    occluderParts.Add(part);
                }
            }

            if (map.Train != null) list.AddRange(map.Train.ElevatedTrack());
            occluders = list.ToArray();
        }

        /// <summary>컷신이 카메라를 직접 움직인다. 다시 Follow를 부르면 그 자리에서 자연스럽게 이어진다.</summary>
        public void Drive(Vector3 newCenter, float newDistance, float newPitch, float newYaw = 0f)
        {
            manual = following = true;
            center = newCenter;
            distance = newDistance;
            pitch = newPitch;
            yaw = newYaw;
            centerVelocity = Vector3.zero;
            distanceVelocity = pitchVelocity = yawVelocity = 0f;
        }

        public void Follow(Transform pawn, float newDistance)
        {
            target = pawn;
            SetGoal(newDistance);
        }

        public void LookAtPoint(Vector3 point, float newDistance)
        {
            target = null;
            fixedPoint = point;
            SetGoal(newDistance);
        }

        /// <summary>대상 말고도 건물에 가려지면 안 되는 지점(앞으로 갈 칸).</summary>
        public void KeepVisible(System.Collections.Generic.IEnumerable<Vector3> points)
        {
            keepVisible.Clear();
            keepVisible.AddRange(points);
            nextCheck = 0f;
        }

        public void Shake(float amount) => shake = Mathf.Max(shake, amount);

        private void SetGoal(float newDistance)
        {
            wantedDistance = newDistance;
            nextCheck = 0f;
            manual = false;
            if (following) return;

            // 처음에는 전체 맵을 보던 자리에서 자연스럽게 내려온다.
            following = true;
            ReadPose();
        }

        private void ReadPose()
        {
            pitch = transform.eulerAngles.x;
            distance = 70f;
            center = transform.position + transform.forward * distance;
        }

        private void LateUpdate()
        {
            if (!following) return;

            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 1.2f);
            if (!manual) MoveToGoal();

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 jitter = Random.insideUnitSphere * shake;
            transform.SetPositionAndRotation(center - rotation * Vector3.forward * distance + jitter, rotation);
        }

        private void MoveToGoal()
        {
            Vector3 goal = (target != null ? target.position : fixedPoint) + Vector3.up * 0.8f;
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + 0.2f;
                wantedPitch = FindClearPitch(goal);
            }

            center = Vector3.SmoothDamp(center, goal, ref centerVelocity, smoothTime);
            distance = Mathf.SmoothDamp(distance, wantedDistance, ref distanceVelocity, smoothTime * 1.6f);
            pitch = Mathf.SmoothDamp(pitch, wantedPitch, ref pitchVelocity, smoothTime * 1.6f);
            yaw = Mathf.SmoothDampAngle(yaw, 0f, ref yawVelocity, smoothTime * 1.6f);
        }

        private float FindClearPitch(Vector3 goal)
        {
            // 대상이 보이는 각도 중에서 앞길이 가장 많이 보이는 낮은 각도를 고른다.
            float best = Pitches[Pitches.Length - 1];
            int bestScore = int.MinValue;
            foreach (float candidate in Pitches)
            {
                Vector3 eye = goal + Quaternion.Euler(candidate, 0f, 0f) * Vector3.back * wantedDistance;
                int score = IsBlocked(goal, eye) ? -100 : 0;
                foreach (Vector3 point in keepVisible)
                    if (IsBlocked(point, eye)) score--;

                if (score <= bestScore) continue;
                best = candidate;
                bestScore = score;
            }

            return best;
        }

        /// <summary>
        /// eye에서 볼 때 이 지점이 건물에 가려지는지. 컷신이 자리를 고를 때 쓰며, 비스듬한 건물도 딱 맞는 상자로 잰다.
        /// 지점을 품고 있는 상자(나무 그늘, 역 지붕 아래)는 가리는 것으로 치지 않는다.
        /// </summary>
        public bool IsHidden(Vector3 point, Vector3 eye)
        {
            foreach (Renderer part in occluderParts)
            {
                if (part == null || !part.enabled || !part.gameObject.activeInHierarchy) continue;
                Transform space = part.transform;
                Vector3 start = space.InverseTransformPoint(point);
                Vector3 path = space.InverseTransformPoint(eye) - start;
                if (part.localBounds.Contains(start)) continue;
                if (part.localBounds.IntersectRay(new Ray(start, path), out float hit) && hit < path.magnitude) return true;
            }

            return false;
        }

        private bool IsBlocked(Vector3 point, Vector3 eye)
        {
            Vector3 toEye = eye - point;
            var ray = new Ray(point, toEye);
            foreach (Bounds bounds in occluders)
                if (bounds.IntersectRay(ray, out float hit) && hit < toEye.magnitude) return true;
            return false;
        }
    }
}
