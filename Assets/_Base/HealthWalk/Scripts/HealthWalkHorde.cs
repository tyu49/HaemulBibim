using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.HealthWalk
{
    /// <summary>
    /// 뒤쫓는 선생님 무리와 앞질러 달려드는 선생님. 어디까지 왔는지는 코스가 시간으로 정하고 여기서는 보여 주기만 한다.
    /// </summary>
    public sealed class HealthWalkHorde : MonoBehaviour
    {
        // 입구 건물의 문은 이보다 좁다.
        private const float DoorHalf = 1.35f;
        private const float CatchersPerPlayer = 3;
        private const float ThrowTime = 0.9f;

        private sealed class Member
        {
            public Transform Body;
            public Animator Animator;
            public float Back, Side, Phase, Weave;
            public bool IsPinned, IsTired;
        }

        [Tooltip("선생님 한 명")]
        [SerializeField] private Animator teacher;
        [Tooltip("폼과 인원. 앞에서부터 고루 섞인다.")]
        [SerializeField] private string[] forms;
        [SerializeField] private int[] counts;
        [SerializeField] private float[] scales;
        [SerializeField] private float[] speeds;
        [Tooltip("무리의 앞뒤 길이(m)")]
        [SerializeField] private float depth = 17f;
        [SerializeField] private ParticleSystem dust;

        private readonly List<Member> members = new();
        private readonly List<Member> rushers = new();
        private HealthWalkCourse course;
        private float doorS, dustLeft;

        public void Setup(HealthWalkCourse newCourse, float doorPosition)
        {
            course = newCourse;
            doorS = doorPosition;
            var random = new System.Random(5);
            float Next(float a, float b) => a + (b - a) * (float)random.NextDouble();

            var order = new List<int>();
            for (int form = 0; form < forms.Length; form++)
                for (int i = 0; i < counts[form]; i++) order.Add(form);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            // 맨 앞줄에서 다섯 가지 폼이 모두 보이게 한다.
            for (int form = 0; form < forms.Length; form++)
            {
                int at = order.IndexOf(form);
                (order[at], order[form]) = (order[form], order[at]);
            }

            for (int i = 0; i < order.Count; i++)
            {
                Member member = Create(order[i], Next(0f, 1f));
                member.Back = depth * i / order.Count + Next(0f, 0.5f);
                // 좌우를 번갈아 채워 겹치지 않게 한다.
                member.Side = ((i * 2 % 5) - 2) * 0.95f + Next(-0.2f, 0.2f);
                member.Phase = Next(0f, 6.28f);
                member.Weave = Next(0.12f, 0.35f);
                members.Add(member);
            }
            foreach (Rusher rusher in course.Rushers)
            {
                Member member = Create(System.Array.IndexOf(forms, rusher.Crawls ? "CrawlFast" : "RunNaruto"), 0f);
                member.Body.gameObject.SetActive(false);
                rushers.Add(member);
            }
        }

        private Member Create(int form, float cycle)
        {
            Animator animator = Instantiate(teacher, transform);
            animator.name = forms[form];
            animator.transform.localScale = Vector3.one * scales[form];
            // 문 안에 숨겼다가 켜도 하던 동작이 이어지게 한다.
            animator.keepAnimatorStateOnDisable = true;
            animator.speed = speeds[form];
            animator.Play(forms[form], 0, cycle);
            return new Member { Body = animator.transform, Animator = animator };
        }

        public void Show(float tick)
        {
            float front = HealthWalkCourse.HordeAt(tick);
            for (int i = 0; i < members.Count; i++)
            {
                Member member = members[i];
                if (member.IsPinned) continue;

                float time = tick * HealthWalkCourse.Step;
                float s = front - member.Back + Mathf.Sin(time * 1.7f + member.Phase) * 0.5f;
                // 결승 아치 앞에서 지쳐 멈춘다.
                float stop = HealthWalkCourse.Length - 1.5f - member.Back * 0.55f;
                if (s >= stop)
                {
                    s = stop;
                    if (!member.IsTired)
                    {
                        member.IsTired = true;
                        member.Animator.speed = 1f + member.Phase * 0.05f;
                        member.Animator.CrossFadeInFixedTime("Tired", 0.25f, 0, member.Phase * 0.2f);
                    }
                }
                bool visible = s > doorS - 4.5f;
                if (member.Body.gameObject.activeSelf != visible) member.Body.gameObject.SetActive(visible);
                if (!visible) continue;

                float side = member.IsTired ? member.Side : member.Side + Mathf.Sin(time * 2.3f + member.Phase * 2f) * member.Weave;
                // 문을 나오면서 옆으로 퍼진다.
                float room = Mathf.Lerp(DoorHalf, HealthWalkTrack.HalfWidth - 0.3f, Mathf.InverseLerp(doorS + 0.5f, doorS + 5f, s));
                side = Mathf.Clamp(side, -room, room);
                member.Body.SetPositionAndRotation(HealthWalkTrack.At(s, side).position, HealthWalkTrack.Slope(s));
            }

            for (int i = 0; i < rushers.Count; i++) ShowRusher(rushers[i], course.Rushers[i], tick);

            if (front < doorS || front > HealthWalkCourse.Length || (dustLeft -= Time.deltaTime) > 0f) return;
            dustLeft = 0.03f;
            dust.transform.position = HealthWalkTrack.At(front - Random.value * depth * 0.6f, Random.Range(-2.3f, 2.3f), 0.1f).position;
            dust.Emit(2);
        }

        private static void ShowRusher(Member member, Rusher rusher, float tick)
        {
            float age = rusher.Age(tick);
            bool visible = age is > -Rusher.Lead and < Rusher.Overrun + ThrowTime;
            if (member.Body.gameObject.activeSelf != visible)
            {
                member.Body.gameObject.SetActive(visible);
                // 껐다 켜면 처음 상태로 돌아가므로 다시 튼다.
                if (visible) member.Animator.Play(member.Animator.name, 0, 0f);
            }
            if (!visible) return;

            float s = rusher.PositionAt(tick), x = rusher.Lane * HealthWalkTrack.LaneWidth;
            float thrown = Mathf.Max(0f, age - Rusher.Overrun);
            if (thrown > 0f)
            {
                // 신나게 앞질러 가다가 발이 꼬여 길 밖으로 날아간다.
                float way = rusher.Lane == 0 ? 1f : rusher.Lane;
                Pose off = HealthWalkTrack.At(s, x + way * thrown * 9f, 5.5f * thrown - 7f * thrown * thrown);
                member.Body.SetPositionAndRotation(off.position, off.rotation * Quaternion.Euler(thrown * 700f, thrown * 300f * way, 0f));
                return;
            }
            member.Body.SetPositionAndRotation(HealthWalkTrack.At(s, x).position, HealthWalkTrack.Slope(s));
        }

        /// <summary>가까운 선생님 셋이 잡힌 사람을 둘러싸고 덮친다. 나머지는 계속 달려간다.</summary>
        public void Tackle(Vector3 target, Quaternion facing)
        {
            for (int n = 0; n < CatchersPerPlayer; n++)
            {
                Member nearest = null;
                foreach (Member member in members)
                    if (!member.IsPinned && member.Body.gameObject.activeSelf && member.Body.localScale.x < 1.6f &&
                        (nearest == null || (member.Body.position - target).sqrMagnitude < (nearest.Body.position - target).sqrMagnitude)) nearest = member;
                if (nearest == null) return;
                PinOver(nearest, target, facing * Quaternion.Euler(0f, n * 120f + 20f, 0f), n * 0.11f);
            }
        }

        private static void PinOver(Member member, Vector3 target, Quaternion facing, float delay)
        {
            member.IsPinned = true;
            Vector3 from = member.Body.position, to = target - facing * Vector3.forward * 0.55f;
            Quaternion turned = member.Body.rotation;
            member.Animator.speed = 1f;
            member.Animator.CrossFadeInFixedTime("Tackle", 0.05f, 0, 0f);
            PrimeTween.Tween.Custom(0f, 1f, 0.3f, t => member.Body.SetPositionAndRotation(Vector3.Lerp(from, to, t), Quaternion.Slerp(turned, facing, t)), startDelay: delay);
        }

        /// <summary>결과 화면. 시상대 양옆과 앞에 모여 숨을 고른다.</summary>
        public void Gather()
        {
            int place = 0, giant = 0;
            foreach (Member member in members)
            {
                if (member.IsPinned) continue;
                member.IsPinned = true;
                bool big = member.Body.localScale.x > 1.6f;
                int n = big ? giant++ : place++;
                float side = n % 2 == 0 ? 1f : -1f;
                float x = big ? 5.6f + n / 2 * 1.5f : 2f + n / 2 % 3 * 1.05f + n / 6 * 0.12f;
                float s = HealthWalkCourse.Length + (big ? 7.5f - n / 2 * 1.2f : 4.6f - n / 6 * 1.1f);
                Pose spot = HealthWalkTrack.At(s, side * x);
                member.Body.gameObject.SetActive(true);
                member.Body.SetPositionAndRotation(spot.position, spot.rotation * Quaternion.Euler(0f, -side * 18f, 0f));
                member.Animator.speed = 1f + member.Phase * 0.05f;
                member.Animator.Play("Tired", 0, member.Phase * 0.16f);
            }
        }

        /// <summary>결과 화면에서 잡힌 사람 옆에 한 명을 앉힌다.</summary>
        public void SitOn(Pose place)
        {
            Animator guard = Instantiate(teacher, transform);
            guard.transform.SetPositionAndRotation(place.position, place.rotation);
            guard.transform.localScale = Vector3.one * scales[0];
            guard.Play("Tackle", 0, 0.4f);
        }
    }
}
