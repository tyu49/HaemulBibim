using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace HaemulBibim.Hospital
{
    /// <summary>
    /// 혼자 테스트할 때 빈자리를 채우는 봇. 보드게임에서는 쓰지 않는다.
    /// 사람처럼 보고 듣는 것만으로 움직이고, 결과도 사람과 똑같이 위치와 단추로만 알려 준다.
    /// </summary>
    public sealed class HospitalBot
    {
        private const float SightRange = 11f, HearRange = 13f, Skill = 0.95f;

        private readonly HospitalRules rules;
        private readonly HospitalPlan plan;
        private readonly HospitalPerson me;
        private readonly int seat;
        private readonly bool isMonster;
        private readonly Random random;
        private readonly List<Vector2> path = new(), trial = new(), spots = new();
        private readonly HashSet<int> known = new();
        private Vector2 position, goal;
        private float nextTrap = 3f, repath, decide, stamina = HospitalRules.StaminaSeconds, hiddenFor, fear, seenAgo = 99f, waited, yaw;
        private int checking = -1;
        private bool isSpent, wantsHide, isHelping;

        public HospitalBot(HospitalRules rules, int seat, int seed)
        {
            this.rules = rules;
            this.seat = seat;
            plan = rules.Plan;
            me = rules.People[seat];
            position = goal = me.Position;
            yaw = me.Yaw;
            random = new Random(seed * 31 + seat);
            isMonster = seat == rules.MonsterSeat;
            for (int i = 0; i < 3; i++)
                foreach (HospitalPlan.Item item in plan.Of("fuse" + i)) spots.Add(item.Position);
            if (isMonster) rules.Heard += OnHeard;
        }

        public void Think(float dt)
        {
            if (rules.IsOver || me.State is PersonState.Held or PersonState.Escaped) return;
            decide -= dt;
            seenAgo += dt;
            isHelping = false;
            float speed = isMonster ? Hunt(dt) : me.State == PersonState.Down ? Crawl() : Flee(dt);
            Walk(speed, dt);
            // 막혀서 밀려났거나 사물함을 드나들었으면 실제 위치에서 다시 시작한다.
            if ((position - me.Position).sqrMagnitude > 0.6f) position = me.Position;
            rules.Report(seat, position, yaw, 0f, isMonster || Vector2.Distance(position, rules.Monster.Position) > 6f, isHelping);
        }

        private bool Sees(Vector2 target, float range, float half) =>
            Vector2.Distance(position, target) < range && Vector2.Angle(HospitalRules.Facing(yaw), target - position) < half && plan.CanSee(position, target);

        // ---------- 괴물 ----------

        private void OnHeard(int who, Vector2 where, HospitalNoise what)
        {
            if (who == seat || seenAgo < 1f || Vector2.Distance(where, position) > (what is HospitalNoise.Fuse or HospitalNoise.Trapped ? 99f : what == HospitalNoise.Help ? HospitalRules.HelpHeard : HearRange)) return;
            goal = where;
            waited = 0f;
            decide = 4f;
        }

        private float Hunt(float dt)
        {
            HospitalPerson prey = null;
            float nearest = float.MaxValue;
            for (int i = 0; i < rules.People.Count; i++)
            {
                HospitalPerson person = rules.People[i];
                float distance = Vector2.Distance(position, person.Position);
                if (!rules.IsActive(i) || person.Locker >= 0 || person.SafeLeft > 1f || distance >= nearest || (person.SeenLeft <= 0f && !Sees(person.Position, person.IsLit ? SightRange + 3f : 6.5f, distance < 2f ? 180f : 60f))) continue;
                nearest = distance;
                prey = person;
            }
            if (prey != null)
            {
                goal = prey.Position;
                seenAgo = 0f;
                checking = -1;
                if (nearest < HospitalRules.SwingReach + 0.15f && plan.CanSee(position, goal) && random.NextDouble() < dt * 7f) rules.Swing();
                return rules.MonsterSpeed;
            }

            // 놓친 곳 가까이에 사물함이 있으면 열어 본다.
            if (checking < 0 && seenAgo is > 0.5f and < 5f && Vector2.Distance(position, goal) < 1.5f)
            {
                checking = HospitalRules.NearestLocker(plan, position);
                if (checking < 0)
                    for (int i = 0; i < plan.Of("locker").Count && checking < 0; i++)
                        if (Vector2.Distance(plan.Of("locker")[i].Position, position) < 4.5f) checking = i;
                if (checking >= 0) goal = HospitalRules.FrontOf(plan.Of("locker")[checking]);
                decide = 4f;
            }
            if (checking >= 0 && Vector2.Distance(position, goal) < 0.6f)
            {
                rules.Use(seat);
                checking = -1;
                seenAgo = 9f;
                decide = 1.2f;
            }
            // 지나다니는 길목에 함정을 놓는다.
            nextTrap -= dt;
            if (nextTrap <= 0f && rules.TrapWait <= 0f && NearDoorway()) { rules.SetTrap(); nextTrap = 4f; }
            waited = Vector2.Distance(position, goal) < 0.6f ? waited + dt : 0f;
            if (decide <= 0f || waited > 0.9f)
            {
                waited = 0f;
                decide = 12f;
                goal = rules.HasPower ? plan.Of("exit")[random.Next(plan.Of("exit").Count)].Position : spots[random.Next(spots.Count)];
                checking = -1;
            }
            return rules.MonsterSpeed;
        }

        private bool NearDoorway()
        {
            foreach (Vector2 door in plan.Doorways) if (Vector2.Distance(door, position) < 0.9f) return true;
            return false;
        }

        // ---------- 사람 ----------

        // 문이 열려 있으면 출구로, 아니면 친구 쪽으로 기어간다.
        private float Crawl()
        {
            if (decide > 0f) return HospitalRules.CrawlSpeed;
            decide = 1.5f;
            float least = float.MaxValue;
            for (int i = 0; i < rules.People.Count; i++)
            {
                if (!rules.IsActive(i) || rules.HasPower) continue;
                float far = plan.FindPath(position, rules.People[i].Position, trial);
                if (far < 0f || far >= least) continue;
                least = far;
                goal = rules.People[i].Position;
            }
            if (rules.HasPower) goal = NextPlace();
            return HospitalRules.CrawlSpeed;
        }

        // 쓰러진 친구가 가깝고 괴물이 멀면 구하러 간다.
        private int Friend()
        {
            int best = -1;
            float least = rules.TimeLeft * 1.4f;
            for (int i = 0; i < rules.People.Count; i++)
            {
                if (rules.People[i].State != PersonState.Down || Vector2.Distance(rules.People[i].Position, rules.Monster.Position) < 5.5f) continue;
                float far = plan.FindPath(position, rules.People[i].Position, trial);
                if (far >= least) continue;
                least = far;
                best = i;
            }
            return best;
        }

        private float Flee(float dt)
        {
            HospitalPerson monster = rules.Monster;
            float distance = Vector2.Distance(position, monster.Position);
            bool isNear = distance < 7.5f && plan.CanSee(position, monster.Position);
            // 알아차리고 움직이기까지 조금 걸린다.
            fear = isNear || distance < 3f ? Mathf.Min(2.5f, fear + dt * 3f) : Mathf.Max(0f, fear - dt * 0.7f);

            if (me.Locker >= 0)
            {
                position = me.Position;
                hiddenFor += dt;
                if ((hiddenFor > 1.5f && distance > 4.5f) || hiddenFor > 8f)
                {
                    rules.Use(seat);
                    position = me.Position;
                    decide = hiddenFor = 0f;
                }
                return 0f;
            }

            for (int i = 0; i < rules.Fuses.Count; i++)
                if (Vector2.Distance(position, rules.Fuses[i]) < 7f && plan.CanSee(position, rules.Fuses[i])) known.Add(i);
            spots.RemoveAll(spot => Vector2.Distance(position, spot) < 4.5f && plan.CanSee(position, spot) && !IsWaiting(spot));

            bool isAfraid = fear > 0.8f;
            if (!isAfraid && rules.HelpTarget(seat) >= 0)
            {
                isHelping = true;
                return 0f;
            }
            if (decide <= 0f || (isAfraid && !wantsHide))
            {
                decide = 0.6f;
                wantsHide = isAfraid;
                goal = isAfraid ? Refuge(monster.Position) : Friend() is >= 0 and var friend ? rules.People[friend].Position : NextPlace();
            }
            if (isAfraid && !isNear && Vector2.Distance(position, goal) < 0.7f && HospitalRules.NearestLocker(plan, position) >= 0)
            {
                hiddenFor = 0f;
                rules.Use(seat);
                return 0f;
            }
            return (isAfraid || rules.HasPower) && CanRun(dt) ? HospitalRules.RunSpeed : Rest(dt);
        }

        private bool IsWaiting(Vector2 spot)
        {
            for (int i = 0; i < rules.Fuses.Count; i++)
                if ((rules.Collected & 1 << i) == 0 && (rules.Fuses[i] - spot).sqrMagnitude < 0.01f) return true;
            return false;
        }

        private Vector2 NextPlace()
        {
            var choices = new List<Vector2>();
            if (rules.HasPower) foreach (HospitalPlan.Item exit in plan.Of("exit")) choices.Add(exit.Position);
            else
            {
                foreach (int fuse in known)
                    if ((rules.Collected & 1 << fuse) == 0) choices.Add(rules.Fuses[fuse]);
                if (choices.Count == 0) choices.AddRange(spots);
            }
            Vector2 best = position;
            float least = float.MaxValue;
            for (int i = 0; i < choices.Count; i++)
            {
                // 괴물이 있는 쪽은 피하고, 여럿이면 서로 다른 쪽부터 본다.
                float danger = Mathf.Max(0f, 9f - Vector2.Distance(choices[i], rules.Monster.Position)) * 2f;
                float cost = plan.FindPath(position, choices[i], trial) + danger + (i * 7 + seat * 5) % 11 * 0.6f;
                if (cost >= least) continue;
                least = cost;
                best = choices[i];
            }
            return best;
        }

        private Vector2 Refuge(Vector2 threat)
        {
            Vector2 best = position;
            float most = float.MinValue;
            foreach (HospitalPlan.Item locker in plan.Of("locker"))
            {
                Vector2 front = HospitalRules.FrontOf(locker);
                float mine = plan.FindPath(position, front, trial), score = plan.FindPath(threat, front, trial) - mine * 1.25f + (plan.CanSee(threat, front) ? -3f : 2f);
                if (score <= most) continue;
                most = score;
                best = front;
            }
            return best;
        }

        private bool CanRun(float dt)
        {
            if (isSpent) return false;
            stamina -= dt;
            isSpent = stamina <= 0f;
            return true;
        }

        private float Rest(float dt)
        {
            stamina = Mathf.Min(HospitalRules.StaminaSeconds, stamina + dt * HospitalRules.StaminaRecovery);
            if (stamina > HospitalRules.StaminaNeeded) isSpent = false;
            return HospitalRules.WalkSpeed;
        }

        // ---------- 걸음 ----------

        private void Walk(float speed, float dt)
        {
            if (speed <= 0f) return;
            speed = isMonster ? rules.SpeedLimit(seat) : Mathf.Min(speed, rules.SpeedLimit(seat));
            repath -= dt;
            if (repath <= 0f)
            {
                repath = 0.25f;
                plan.FindPath(position, goal, path);
            }
            while (path.Count > 0 && Vector2.Distance(position, path[0]) < 0.12f) path.RemoveAt(0);
            if (path.Count == 0)
            {
                yaw += Mathf.Cos(Time01() * 3f) * 120f * dt;
                return;
            }
            Vector2 way = path[0] - position;
            yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg, 420f * dt);
            position = plan.Move(position, Vector2.ClampMagnitude(way, speed * Skill * dt), HospitalRules.BodyRadius);
        }

        private float Time01() => rules.TimeLeft;
    }
}
