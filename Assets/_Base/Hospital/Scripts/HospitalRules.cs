using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace HaemulBibim.Hospital
{
    public enum PersonState : byte { Active, Caught, Escaped }

    /// <summary>괴물의 몸 상태. Held는 움직일 수 없고(시작, 붙잡은 직후, 사물함 뒤지기), Tired는 덮친 뒤 느려진 때다.</summary>
    public enum MonsterBody : byte { Free, Held, Lunge, Tired }

    public enum HospitalNoise : byte { Run, Fuse, Locker, Search, Lunge }

    /// <summary>병동 안의 한 사람. 괴물도 한 사람이다.</summary>
    public sealed class HospitalPerson
    {
        public Vector2 Position;
        public float Yaw, Pitch;
        public bool IsLit = true;
        /// <summary>숨은 사물함 번호. 밖이면 -1이다.</summary>
        public int Locker = -1;
        public PersonState State;
        /// <summary>붙잡혀도 되는 횟수. 0이 되면 끌려간다.</summary>
        public int Lives = 2;
        /// <summary>뿌리치고 달아나는 동안에는 다시 붙잡히지 않는다.</summary>
        public float SafeLeft;

        // 그 사람의 컴퓨터가 마지막으로 알려 온 위치
        internal Vector2 Reported;
        internal float Pace, StepLeft;
        public bool IsMoving => Pace > 0.4f;
        public bool IsRunning => Pace > HospitalRules.WalkSpeed * 1.25f;
    }

    /// <summary>
    /// 괴물 한 명과 나머지의 탈출 규칙. 온라인에서는 방장만, 혼자 할 때는 그 컴퓨터가 돌린다. 화면이나 소리는 모른다.
    /// 사람은 퓨즈를 모두 모아 전기를 켜고 두 출구 중 하나로 나간다. 괴물은 닿거나 덮쳐서 붙잡고, 사물함을 뒤질 수 있다.
    /// </summary>
    public sealed class HospitalRules
    {
        public const float BodyRadius = 0.3f, EyeHeight = 1.55f, MonsterEyeHeight = 2.05f;
        public const float WalkSpeed = 2.6f, RunSpeed = 4.7f, LungeSpeed = 7.6f, TiredSpeed = 1.7f;
        /// <summary>쉬지 않고 뛸 수 있는 시간, 초당 회복, 바닥났다가 다시 뛸 수 있게 되는 양</summary>
        public const float StaminaSeconds = 4.5f, StaminaRecovery = 0.7f, StaminaNeeded = 1.4f;
        public const float LungeSeconds = 0.42f, TiredSeconds = 1.3f, LungeCooldown = 6f, SearchSeconds = 1.1f, CatchSeconds = 3.2f, SafeSeconds = 4.2f;
        public const int MaxLives = 3;
        private const float CatchDistance = 0.9f, LungeCatchDistance = 1.15f, PickupDistance = 0.95f, ExitDistance = 1.2f, LockerDistance = 1.25f, PaceSeconds = 0.25f, DoorSlow = 0.7f;

        private readonly HospitalPlan plan;
        private readonly HospitalPerson[] people;
        private readonly List<Vector2> fuses = new(), trial = new();
        private float left, step;

        public HospitalPlan Plan => plan;
        public IReadOnlyList<HospitalPerson> People => people;
        public int MonsterSeat { get; }
        /// <summary>한 명만 쫓을 때는 숨 돌릴 틈이 없으므로 조금 느리다.</summary>
        public float MonsterSpeed => people.Length <= 2 ? 3f : 3.5f;
        public HospitalPerson Monster => people[MonsterSeat];
        public IReadOnlyList<Vector2> Fuses => fuses;
        public float TimeLeft { get; private set; }
        public int Collected { get; private set; }
        public bool HasPower => Collected == (1 << fuses.Count) - 1;
        public bool IsOver { get; private set; }
        public MonsterBody Body { get; private set; } = MonsterBody.Held;
        /// <summary>다시 덮칠 수 있을 때까지 남은 시간</summary>
        public float LungeWait { get; private set; }

        /// <summary>소리가 났다. (낸 사람, 위치, 종류)</summary>
        public event Action<int, Vector2, HospitalNoise> Heard;
        /// <summary>붙잡혔다. 목숨이 남아 있으면 뿌리치고 달아난다.</summary>
        public event Action<int> Caught;

        public HospitalRules(HospitalPlan plan, int count, int monsterSeat, int seed, float seconds)
        {
            this.plan = plan;
            MonsterSeat = monsterSeat;
            TimeLeft = seconds;
            left = HeadStart(count);
            var random = new Random(seed);
            people = new HospitalPerson[count];
            HospitalPlan.Item start = plan.Of("start")[0], lair = plan.Of("monster")[0];
            int place = 0;
            for (int i = 0; i < count; i++)
            {
                HospitalPlan.Item spot = i == monsterSeat ? lair : start;
                // 사람들은 세로로 나란히 선다.
                Vector2 at = i == monsterSeat ? spot.Position : spot.Position + new Vector2(0f, (place++ - (count - 2) * 0.5f) * 0.65f);
                people[i] = new HospitalPerson { Position = at, Reported = at, Yaw = spot.Yaw, Lives = LivesFor(count - 1) };
            }
            PickFuses(FuseCount(count - 1), random);
        }

        /// <summary>사람이 많으면 나눠 찾을 수 있으므로 퓨즈가 늘고, 혼자면 목숨이 하나 더 있다.</summary>
        public static int FuseCount(int survivors) => Mathf.Clamp(survivors + 1, 2, 4);

        /// <summary>괴물이 풀려날 때까지의 시간</summary>
        public static float HeadStart(int people) => people <= 2 ? 9f : 6f;

        /// <summary>전기가 돌아오면 괴물 머리의 전구가 과열되어 잠깐 굳는다. 혼자 쫓길 때는 길다.</summary>
        public static float SurgeSeconds(int people) => people <= 2 ? 6f : 1.5f;

        public static int LivesFor(int survivors) => survivors <= 1 ? MaxLives : 2;

        private void PickFuses(int count, Random random)
        {
            Vector2 start = plan.Of("start")[0].Position;
            for (int attempt = 0; attempt < 60; attempt++)
            {
                fuses.Clear();
                int first = random.Next(3);
                while (fuses.Count < count)
                {
                    IReadOnlyList<HospitalPlan.Item> spots = plan.Of("fuse" + (first + fuses.Count) % 3);
                    Vector2 spot = spots[random.Next(spots.Count)].Position;
                    if (!fuses.Contains(spot)) fuses.Add(spot);
                }
                // 시작하자마자 줍거나 한쪽에 몰리지 않게 한다.
                float nearest = float.MaxValue, spread = 0f;
                foreach (Vector2 fuse in fuses)
                {
                    float far = plan.FindPath(start, fuse, trial);
                    nearest = Mathf.Min(nearest, far);
                    spread += far;
                }
                if (nearest > 6.5f && spread / count is > 13f and < 21f) return;
            }
        }

        public bool IsActive(int seat) => seat != MonsterSeat && people[seat].State == PersonState.Active;

        // ---------- 각자의 컴퓨터가 알려 온 것 ----------

        public void Report(int seat, Vector2 position, float yaw, float pitch, bool isLit)
        {
            HospitalPerson person = people[seat];
            person.Reported = position;
            person.Yaw = yaw;
            person.Pitch = pitch;
            person.IsLit = isLit;
        }

        public float SpeedLimit(int seat)
        {
            if (seat != MonsterSeat) return RunSpeed;
            float speed = Body switch { MonsterBody.Held => 0f, MonsterBody.Lunge => LungeSpeed, MonsterBody.Tired => TiredSpeed, _ => MonsterSpeed };
            return Body == MonsterBody.Lunge ? speed : speed * DoorFactor(plan, Monster.Position);
        }

        /// <summary>괴물은 키가 커서 문을 지날 때 몸을 숙이느라 느려진다.</summary>
        public static float DoorFactor(HospitalPlan plan, Vector2 position)
        {
            foreach (Vector2 door in plan.Doorways)
                if ((door - position).sqrMagnitude < 0.45f) return DoorSlow;
            return 1f;
        }

        /// <summary>E. 사람은 숨거나 나오고, 괴물은 앞의 사물함을 연다. 무언가 일어났으면 true.</summary>
        public bool Use(int seat)
        {
            HospitalPerson person = people[seat];
            if (IsOver || person.State != PersonState.Active) return false;
            IReadOnlyList<HospitalPlan.Item> lockers = plan.Of("locker");
            int near = person.Locker >= 0 ? person.Locker : NearestLocker(plan, person.Position);
            if (near < 0) return false;

            if (seat == MonsterSeat)
            {
                if (Body is MonsterBody.Held or MonsterBody.Lunge) return false;
                Hold(SearchSeconds);
                Heard?.Invoke(seat, lockers[near].Position, HospitalNoise.Search);
                for (int i = 0; i < people.Length; i++)
                    if (IsActive(i) && people[i].Locker == near) Catch(i);
                return true;
            }
            if (person.Locker < 0)
            {
                // 한 칸에는 한 명만 들어간다.
                foreach (HospitalPerson other in people)
                    if (other.Locker == near) return false;
            }
            person.Position = person.Locker >= 0 ? FrontOf(lockers[near]) : lockers[near].Position;
            person.Locker = person.Locker >= 0 ? -1 : near;
            person.Reported = person.Position;
            person.Pace = 0f;
            Heard?.Invoke(seat, person.Position, HospitalNoise.Locker);
            return true;
        }

        public bool Lunge()
        {
            if (IsOver || Body != MonsterBody.Free || LungeWait > 0f) return false;
            Body = MonsterBody.Lunge;
            left = LungeSeconds;
            LungeWait = LungeCooldown;
            Heard?.Invoke(MonsterSeat, Monster.Position, HospitalNoise.Lunge);
            return true;
        }

        public static int NearestLocker(HospitalPlan plan, Vector2 position)
        {
            IReadOnlyList<HospitalPlan.Item> lockers = plan.Of("locker");
            int best = -1;
            float least = LockerDistance;
            for (int i = 0; i < lockers.Count; i++)
            {
                float distance = Vector2.Distance(position, FrontOf(lockers[i]));
                if (distance >= least) continue;
                least = distance;
                best = i;
            }
            return best;
        }

        public static Vector2 FrontOf(HospitalPlan.Item locker) => locker.Position + locker.Forward * 0.7f;

        // ---------- 시간 ----------

        public void Step(float elapsed)
        {
            // 컴퓨터가 멈칫해도 벽이나 사람을 건너뛰지 않게 잘게 나눈다.
            step += Mathf.Min(elapsed, 0.5f);
            while (step >= 0.02f && !IsOver)
            {
                step -= 0.02f;
                Tick(0.02f);
            }
        }

        private void Tick(float dt)
        {
            TimeLeft -= dt;
            LungeWait = Mathf.Max(0f, LungeWait - dt);
            left -= dt;
            if (left <= 0f && Body != MonsterBody.Free)
            {
                left = TiredSeconds;
                Body = Body == MonsterBody.Lunge ? MonsterBody.Tired : MonsterBody.Free;
            }

            for (int i = 0; i < people.Length; i++)
            {
                people[i].SafeLeft = Mathf.Max(0f, people[i].SafeLeft - dt);
                Move(i, dt);
            }
            for (int i = 0; i < people.Length; i++)
            {
                if (!IsActive(i) || people[i].Locker >= 0) continue;
                PickUp(i);
                if (HasPower && IsAtExit(people[i].Position)) people[i].State = PersonState.Escaped;
                else if (Body != MonsterBody.Held && people[i].SafeLeft <= 0f && Vector2.Distance(Monster.Position, people[i].Position) < (Body == MonsterBody.Lunge ? LungeCatchDistance : CatchDistance) && plan.CanSee(Monster.Position, people[i].Position)) Catch(i);
            }

            bool isAnyone = false;
            for (int i = 0; i < people.Length; i++) isAnyone |= IsActive(i);
            if (isAnyone && TimeLeft > 0f) return;
            TimeLeft = Mathf.Max(0f, TimeLeft);
            IsOver = true;
        }

        // 알려 온 위치 쪽으로, 낼 수 있는 빠르기까지만 옮긴다. 벽 속이나 먼 곳을 알려 와도 갈 수 없다.
        private void Move(int seat, float dt)
        {
            HospitalPerson person = people[seat];
            if (person.State != PersonState.Active || person.Locker >= 0) return;
            Vector2 before = person.Position;
            float reach = SpeedLimit(seat) * 1.12f * dt;
            person.Position = plan.Move(before, Vector2.ClampMagnitude(person.Reported - before, reach), BodyRadius);
            float moved = Vector2.Distance(before, person.Position);
            // 위치는 띄엄띄엄 오므로 0.25초쯤의 평균으로 걷는지 뛰는지 안다.
            person.Pace += moved / PaceSeconds - person.Pace * dt / PaceSeconds;
            if (seat == MonsterSeat || !person.IsRunning) return;
            person.StepLeft -= moved;
            if (person.StepLeft > 0f) return;
            person.StepLeft = 1.9f;
            Heard?.Invoke(seat, person.Position, HospitalNoise.Run);
        }

        private void PickUp(int seat)
        {
            Vector2 at = people[seat].Position;
            for (int i = 0; i < fuses.Count; i++)
            {
                if ((Collected & 1 << i) != 0 || Vector2.Distance(at, fuses[i]) > PickupDistance || !plan.CanSee(at, fuses[i])) continue;
                Collected |= 1 << i;
                Heard?.Invoke(seat, at, HospitalNoise.Fuse);
                if (HasPower) Hold(Mathf.Max(SurgeSeconds(people.Length), Body == MonsterBody.Held ? left : 0f));
            }
        }

        private bool IsAtExit(Vector2 position)
        {
            foreach (HospitalPlan.Item exit in plan.Of("exit"))
                if (Vector2.Distance(position, exit.Position) < ExitDistance) return true;
            return false;
        }

        private void Hold(float seconds)
        {
            Body = MonsterBody.Held;
            left = seconds;
            Monster.Reported = Monster.Position;
        }

        private void Catch(int seat)
        {
            HospitalPerson person = people[seat];
            if (person.Locker >= 0)
            {
                person.Position = person.Reported = FrontOf(plan.Of("locker")[person.Locker]);
                person.Locker = -1;
            }
            person.SafeLeft = SafeSeconds;
            if (--person.Lives <= 0) person.State = PersonState.Caught;
            Hold(CatchSeconds);
            Caught?.Invoke(seat);
        }

        // ---------- 결과 ----------

        public bool HasEscaped(int seat) => people[seat].State == PersonState.Escaped;

        /// <summary>괴물이 막아 낸 사람 수. 시간 안에 못 나간 사람도 센다.</summary>
        public int Stopped
        {
            get
            {
                int count = 0;
                for (int i = 0; i < people.Length; i++)
                    if (i != MonsterSeat && !HasEscaped(i)) count++;
                return count;
            }
        }

        public static Vector2 Facing(float yaw) => new(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));

        public static int BitCount(int mask)
        {
            int count = 0;
            for (; mask != 0; mask &= mask - 1) count++;
            return count;
        }
    }
}
