using System;
using System.Collections.Generic;
using PrimeTween;
using UnityEngine;

namespace HaemulBibim.HealthWalk
{
    /// <summary>길 위의 장애물과 물병. 부딪히거나 선생님 무리가 지나가면 날아간다.</summary>
    public sealed class HealthWalkProps : MonoBehaviour
    {
        [Serializable]
        private struct Zone
        {
            public GameObject low, wide, high, block;
        }

        [Tooltip("해변, 마을, 언덕")]
        [SerializeField] private Zone[] zones;
        [SerializeField] private GameObject bottle;

        private readonly List<Transform> items = new();
        private HealthWalkCourse course;
        private int trampled;

        public void Setup(HealthWalkCourse newCourse)
        {
            course = newCourse;
            foreach (Hazard hazard in course.Hazards)
            {
                Zone zone = zones[hazard.S < HealthWalkCourse.TownStart ? 0 : hazard.S < HealthWalkCourse.HillStart ? 1 : 2];
                GameObject source = hazard.Kind switch
                {
                    HazardKind.Low => zone.low,
                    HazardKind.Wide => zone.wide,
                    HazardKind.High => zone.high,
                    HazardKind.Block => zone.block,
                    _ => bottle
                };
                Pose place = HealthWalkTrack.At(hazard.S, hazard.Lane * HealthWalkTrack.LaneWidth, hazard.Kind == HazardKind.Bottle ? 0.35f : 0f);
                items.Add(Instantiate(source, place.position, place.rotation * source.transform.rotation, transform).transform);
            }
        }

        /// <summary>무리가 지나간 곳의 장애물을 전부 걷어찬다.</summary>
        public void Trample(float hordeS)
        {
            while (trampled < items.Count && course.Hazards[trampled].S < hordeS) Knock(trampled++, 0.8f);
        }

        public void Knock(int index, float power)
        {
            Transform item = items[index];
            if (item == null) return;
            items[index] = null;
            Pose place = HealthWalkTrack.At(course.Hazards[index].S);
            float side = course.Hazards[index].Lane == 0 ? (index % 2 == 0 ? 1f : -1f) : course.Hazards[index].Lane;
            Vector3 start = item.position;
            Vector3 push = place.rotation * new Vector3(side * 4.5f, 0f, 9f) * power;
            Quaternion turned = item.rotation;
            Vector3 axis = place.rotation * new Vector3(1f, 0.3f, -side);
            Tween.Custom(0f, 1.1f, 1.1f, t =>
            {
                item.position = start + push * t + Vector3.up * (6f * power * t - 7f * t * t);
                item.rotation = Quaternion.AngleAxis(t * 620f, axis) * turned;
            }, Ease.Linear).OnComplete(item, gone => Destroy(gone.gameObject));
        }

        public void Drink(int index)
        {
            Transform item = items[index];
            if (item == null) return;
            items[index] = null;
            Tween.Scale(item, 0f, 0.14f).OnComplete(item, gone => Destroy(gone.gameObject));
        }

        private void Update()
        {
            if (course == null) return;
            for (int i = trampled; i < items.Count; i++)
                if (course.Hazards[i].Kind == HazardKind.Bottle && items[i] != null) items[i].Rotate(0f, 160f * Time.deltaTime, 0f, Space.World);
        }
    }
}
