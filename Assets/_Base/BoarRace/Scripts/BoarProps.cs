using System.Collections.Generic;
using PrimeTween;
using UnityEngine;

namespace HaemulBibim.BoarRace
{
    /// <summary>시드로 정해진 장애물과 과일을 경주로에 놓고, 구르는 덤불을 움직인다.</summary>
    public sealed class BoarProps : MonoBehaviour
    {
        [Tooltip("선인장 둘, 바위 둘, 해골, 마차, 덤불 순서")]
        [SerializeField] private GameObject[] models;
        [SerializeField] private GameObject fruit;
        [SerializeField] private BoarWild wild;

        private readonly List<Transform> hazards = new(), fruits = new();
        private readonly List<BoarWild> wilds = new();
        private BoarCourse course;

        public void Setup(BoarCourse source)
        {
            course = source;
            for (int i = 0; i < course.Hazards.Count; i++)
            {
                Hazard hazard = course.Hazards[i];
                int model = hazard.Kind switch { HazardKind.Cactus => i % 2, HazardKind.Rock => 2 + i % 2, HazardKind.Skull => 4, HazardKind.Wagon => 5, _ => 6 };
                Pose place = BoarTrack.At(hazard.S, hazard.X);
                float yaw = hazard.Kind == HazardKind.Rock ? i * 97f : hazard.Kind == HazardKind.Wagon ? (i % 2) * 180f : 180f + (i * 37 % 40 - 20);
                Transform item = Instantiate(models[model], place.position, place.rotation * Quaternion.Euler(0f, yaw, 0f), transform).transform;
                item.localScale = Vector3.one * hazard.Size;
                hazards.Add(item);
            }
            foreach (Fruit one in course.Fruits)
            {
                Pose place = BoarTrack.At(one.S, one.X, 0.45f);
                fruits.Add(Instantiate(fruit, place.position, place.rotation, transform).transform);
            }
            foreach (WildBoar _ in course.Wilds) wilds.Add(Instantiate(wild, transform));
        }

        /// <summary>tick은 보고 있는 사람의 시각이다. 덤불은 그 사람의 판정과 같은 자리에 보인다.</summary>
        public void Show(float tick, float s)
        {
            for (int i = BoarRider.FirstFrom(course.Hazards, s - 25f); i < course.Hazards.Count && course.Hazards[i].S < s + 160f; i++)
            {
                Hazard hazard = course.Hazards[i];
                if (hazard.Kind != HazardKind.Weed) continue;
                float x = hazard.XAt(tick), radius = 0.6f * hazard.Size;
                float hop = Mathf.Abs(Mathf.Sin(tick * 0.11f + i)) * 0.4f;
                Pose place = BoarTrack.At(hazard.S, x, radius + hop);
                hazards[i].SetPositionAndRotation(place.position, place.rotation * Quaternion.Euler(0f, 0f, -x / radius * Mathf.Rad2Deg));
            }
            float bob = Mathf.Sin(Time.time * 4f) * 0.12f;
            for (int i = 0; i < fruits.Count; i++)
            {
                if (Mathf.Abs(course.Fruits[i].S - s) > 120f || !fruits[i].gameObject.activeSelf) continue;
                fruits[i].position = BoarTrack.At(course.Fruits[i].S, course.Fruits[i].X, 0.5f + bob).position;
                fruits[i].Rotate(0f, 130f * Time.deltaTime, 0f);
            }
        }

        /// <summary>야생 멧돼지를 달리게 한다. taken은 누가 이미 올라탄 것, aimed는 지금 채찍이 닿는 것이다.</summary>
        public void ShowWilds(BoarHerd herd, float tick, System.Predicate<int> taken, int aimed, Transform view)
        {
            for (int i = 0; i < wilds.Count; i++)
            {
                float age = herd.AgeAt(i, tick);
                bool visible = WildBoar.IsVisible(age) && !taken(i);
                if (wilds[i].gameObject.activeSelf != visible) wilds[i].gameObject.SetActive(visible);
                if (!visible) continue;
                WildBoar path = herd[i];
                wilds[i].Run(path.SAt(age), path.XAt(age), WildBoar.Speed, (path.XAt(age + 2f) - path.XAt(age)) * 0.5f * BoarCourse.TicksPerSecond, view);
                wilds[i].SetAim(i == aimed);
            }
        }

        public Transform Wild(int index) => wilds[index].transform;

        /// <summary>부딪힌 장애물이 잠깐 휘청인다.</summary>
        public void Knock(int index)
        {
            Tween.StopAll(hazards[index]);
            hazards[index].localScale = Vector3.one * course.Hazards[index].Size;
            Tween.PunchScale(hazards[index], new Vector3(0.25f, -0.3f, 0.25f), 0.45f, 7f);
        }

        /// <summary>과일은 한 사람이 먹어도 다른 사람 몫이 남는다. 내가 먹은 것만 사라진다.</summary>
        public void Eat(int index) =>
            Tween.Scale(fruits[index], 0f, 0.16f, Ease.InBack).OnComplete(fruits[index].gameObject, eaten => eaten.SetActive(false));
    }
}
