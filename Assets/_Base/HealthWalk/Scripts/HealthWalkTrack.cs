using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.HealthWalk
{
    /// <summary>코스 위의 거리와 좌우 위치를 씬 좌표로 바꾼다.</summary>
    public static class HealthWalkTrack
    {
        public const float LaneWidth = 1.5f, HalfWidth = 2.5f;
        private const float BeachHeight = 0.9f, TownHeight = 6f, HillHeight = 26f;

        private struct Leg
        {
            public float Start, Length, Yaw;
            public Vector3 Origin;
            public int Turn;
        }

        private static readonly Leg[] Legs = BuildLegs();

        private static Leg[] BuildLegs()
        {
            var legs = new List<Leg>();
            Vector3 at = Vector3.zero;
            float s = 0f, yaw = 0f;
            foreach ((float length, int turn) in HealthWalkCourse.Legs)
            {
                legs.Add(new Leg { Start = s, Length = length, Yaw = yaw, Origin = at, Turn = turn });
                Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
                at += facing * new Vector3(turn * HealthWalkCourse.CornerRadius, 0f, length + (turn == 0 ? 0f : HealthWalkCourse.CornerRadius));
                s += length + HealthWalkCourse.ArcLength;
                yaw += turn * 90f;
            }
            return legs.ToArray();
        }

        public static float Height(float s)
        {
            float town = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(150f, 330f, s));
            float hill = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(350f, HealthWalkCourse.Length - 25f, s));
            return BeachHeight + (TownHeight - BeachHeight) * town + (HillHeight - TownHeight) * hill;
        }

        /// <summary>s는 시작점보다 뒤거나 도착점보다 앞이어도 된다. x는 가운데에서 오른쪽으로 몇 m인지다.</summary>
        public static Pose At(float s, float x = 0f, float up = 0f)
        {
            Leg leg = Legs[0];
            for (int i = 1; i < Legs.Length && Legs[i].Start <= s; i++) leg = Legs[i];

            Quaternion facing = Quaternion.Euler(0f, leg.Yaw, 0f);
            float along = s - leg.Start;
            Vector3 position;
            if (along <= leg.Length || leg.Turn == 0) position = leg.Origin + facing * new Vector3(x, 0f, along);
            else
            {
                float angle = (along - leg.Length) / HealthWalkCourse.CornerRadius;
                float radius = HealthWalkCourse.CornerRadius - x * leg.Turn;
                var local = new Vector3(leg.Turn * (HealthWalkCourse.CornerRadius - radius * Mathf.Cos(angle)), 0f, leg.Length + radius * Mathf.Sin(angle));
                position = leg.Origin + facing * local;
                facing = Quaternion.Euler(0f, leg.Yaw + leg.Turn * angle * Mathf.Rad2Deg, 0f);
            }
            position.y = Height(s) + up;
            return new Pose(position, facing);
        }

        /// <summary>오르막을 따라 기울어진 방향</summary>
        public static Quaternion Slope(float s) =>
            At(s).rotation * Quaternion.Euler(-Mathf.Atan2(Height(s + 0.5f) - Height(s - 0.5f), 1f) * Mathf.Rad2Deg, 0f, 0f);
    }
}
