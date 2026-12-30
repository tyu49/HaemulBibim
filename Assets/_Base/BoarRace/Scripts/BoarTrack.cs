using UnityEngine;

namespace HaemulBibim.BoarRace
{
    /// <summary>경주로 위의 거리와 좌우 위치를 씬 좌표로 바꾼다. 완만하게 굽이치는 한 줄기 길이다.</summary>
    public static class BoarTrack
    {
        public const float From = -80f, To = BoarCourse.Length + 110f;
        private const float Cell = 1f;

        private static readonly Vector3[] Points = Build();

        private static float Heading(float s) => 0.42f * Mathf.Sin(s / 95f) + 0.26f * Mathf.Sin(s / 52f + 0.6f) - 0.147f;

        public static float Height(float s)
        {
            float hills = 1.9f * Mathf.Sin(s / 58f) + 1f * Mathf.Sin(s / 26f + 2f);
            // 골짜기를 건너는 곳과 도착점은 평평하게 만든다.
            float flat = Mathf.InverseLerp(BoarCourse.Length - 40f, BoarCourse.Length - 5f, s);
            foreach (float leap in BoarCourse.Leaps)
            {
                float middle = leap + BoarCourse.LeapLength * 0.5f;
                flat = Mathf.Max(flat, 1f - Mathf.InverseLerp(BoarCourse.LeapLength * 0.5f + 4f, BoarCourse.LeapLength * 0.5f + 30f, Mathf.Abs(s - middle)));
            }
            return 6f + Mathf.Lerp(hills, 0.8f, Mathf.SmoothStep(0f, 1f, flat));
        }

        private static Vector3[] Build()
        {
            var points = new Vector3[Mathf.CeilToInt((To - From) / Cell) + 2];
            Vector3 at = new(0f, 0f, From);
            for (int i = 0; i < points.Length; i++)
            {
                float s = From + i * Cell;
                points[i] = new Vector3(at.x, Height(s), at.z);
                float angle = Heading(s + Cell * 0.5f);
                at += new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Cell;
            }
            return points;
        }

        public static Pose At(float s, float x = 0f, float up = 0f)
        {
            float u = Mathf.Clamp((s - From) / Cell, 0f, Points.Length - 1.001f);
            int i = (int)u;
            Vector3 position = Vector3.LerpUnclamped(Points[i], Points[i + 1], (s - From) / Cell - i);
            Quaternion facing = Quaternion.Euler(0f, Heading(Mathf.Clamp(s, From, To)) * Mathf.Rad2Deg, 0f);
            position += facing * new Vector3(x, 0f, 0f);
            position.y += up;
            return new Pose(position, facing);
        }

        /// <summary>길의 오르내림과 날아오른 각도까지 더한 방향</summary>
        public static Quaternion Facing(float s)
        {
            float slope = Height(s + 0.6f) + BoarCourse.LeapAt(s + 0.6f) - Height(s - 0.6f) - BoarCourse.LeapAt(s - 0.6f);
            return At(s).rotation * Quaternion.Euler(-Mathf.Atan2(slope, 1.2f) * Mathf.Rad2Deg, 0f, 0f);
        }
    }
}
