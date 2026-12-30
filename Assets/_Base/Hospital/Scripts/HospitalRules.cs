using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace HaemulBibim.Hospital
{
    /// <summary>Held는 괴물에게 붙잡혀 패대기쳐지는 중, Down은 다쳐서 기어다니는 중이다.</summary>
    public enum PersonState : byte { Active, Held, Down, Escaped }

    /// <summary>괴물의 몸 상태. Held는 움직일 수 없고(시작, 처형, 사물함 뒤지기, 함정 놓기), Tired는 헛친 뒤 느려진 때다.</summary>
    public enum MonsterBody : byte { Free, Held, Swing, Tired }

    public enum HospitalNoise : byte { Run, Fuse, Locker, Search, Swing, Help, SetTrap, Trapped }

    public enum TrapState : byte { Armed, Shut, Used }

    public struct HospitalTrap
    {
        public Vector2 Position;
        public TrapState State;
    }

    /// <summary>처형 한 번. 괴물이 선 곳과 방향, 던져져 떨어질 곳. 모두의 화면에서 같은 장면이 되도록 미리 정한다.</summary>
    public struct HospitalGrab
    {
        public int Victim;
        public Vector2 Position, Landing;
        public float Yaw;
    }

    /// <summary>병동 안의 한 사람. 괴물도 한 사람이다.</summary>
    public sealed class HospitalPerson
    {
        public Vector2 Position;
        public float Yaw, Pitch;
        public bool IsLit = true;
        /// <summary>숨은 사물함 번호. 밖이면 -1이다.</summary>
        public int Locker = -1;
        public PersonState State;
        /// <summary>막 일으켜진 동안에는 다시 붙잡히지 않는다.</summary>
        public float SafeLeft;
        /// <summary>함정에 묶여 있는 시간과, 괴물에게 벽 너머로도 보이는 시간</summary>
        public float BindLeft, SeenLeft;
        /// <summary>다친 사람이 일어나기까지 구해 준 정도(0~1)</summary>
        public float Help;
        /// <summary>E를 누르고 있다. 다친 사람 곁이면 구해 준다.</summary>
        public bool IsHelping;

        // 그 사람의 컴퓨터가 마지막으로 알려 온 위치
        internal Vector2 Reported;
        internal float Pace, StepLeft, GroanLeft;
        public bool IsMoving => Pace > 0.4f;
        public bool IsRunning => Pace > HospitalRules.WalkSpeed * 1.25f;
    }

    /// <summary>
    /// 괴물 한 명과 나머지의 탈출 규칙. 온라인에서는 방장만, 혼자 할 때는 그 컴퓨터가 돌린다. 화면이나 소리는 모른다.
    /// 사람은 퓨즈를 모두 모아 전기를 켜고 두 출구 중 하나로 나간다. 괴물은 팔을 휘둘러 붙잡고, 사물함을 뒤지고, 함정을 놓는다.
    /// 붙잡히면 패대기쳐진 뒤 다쳐서 기어다닌다. 다른 사람이 곁에서 일으켜 주면 다시 뛸 수 있다. 모두 다치면 끝난다.
    /// </summary>
    public sealed class HospitalRules
    {
        public const float BodyRadius = 0.3f, EyeHeight = 1.55f, MonsterEyeHeight = 2.05f;
        public const float WalkSpeed = 3f, RunSpeed = 5.2f, CrawlSpeed = 0.85f, SwingSpeed = 4.9f, TiredSpeed = 2.4f;
        /// <summary>쉬지 않고 뛸 수 있는 시간, 초당 회복, 바닥났다가 다시 뛸 수 있게 되는 양</summary>
        public const float StaminaSeconds = 6f, StaminaRecovery = 0.7f, StaminaNeeded = 1.4f;
        /// <summary>팔을 휘두르는 시간, 헛친 뒤 느려지는 시간, 닿는 거리와 각도(한쪽)</summary>
        public const float SwingSeconds = 0.5f, TiredSeconds = 0.75f, SwingReach = 1.65f, SwingAngle = 62f;
        public const float SearchSeconds = 0.9f, SafeSeconds = 3f;
        /// <summary>처형 전체 길이와, 손에서 놓여 날아가기 시작하는 때</summary>
        public const float GrabSeconds = 3.7f, ReleaseAt = 2.75f;
        /// <summary>일으키는 데 걸리는 시간, 닿는 거리, 그 소리가 괴물에게 들리는 거리</summary>
        public const float HelpSeconds = 2.5f, HelpDistance = 1.35f, HelpHeard = 18f;
        public const float TrapCooldown = 30f, TrapSetSeconds = 0.55f, TrapRadius = 0.5f, BindSeconds = 4f, SeenSeconds = 7f;
        public const int MaxTraps = 4;
        private const float HitFrom = 0.14f, HitUntil = 0.4f, PickupDistance = 0.95f, ExitDistance = 1.2f, LockerDistance = 1.25f, PaceSeconds = 0.25f, GroanSeconds = 0.75f;

        private readonly HospitalPlan plan;
        private readonly HospitalPerson[] people;
        private readonly List<Vector2> fuses = new(), trial = new();
        private readonly List<HospitalTrap> traps = new();
        private float left, step;

        public HospitalPlan Plan => plan;
        public IReadOnlyList<HospitalPerson> People => people;
        public int MonsterSeat { get; }
        /// <summary>한 명만 쫓을 때는 숨 돌릴 틈이 없으므로 조금 느리다.</summary>
        public float MonsterSpeed => people.Length <= 2 ? 3.5f : 3.8f;
        public HospitalPerson Monster => people[MonsterSeat];
        public IReadOnlyList<Vector2> Fuses => fuses;
        public IReadOnlyList<HospitalTrap> Traps => traps;
        public float TimeLeft { get; private set; }
        public int Collected { get; private set; }
        public bool HasPower => Collected == (1 << fuses.Count) - 1;
        public bool IsOver { get; private set; }
        public MonsterBody Body { get; private set; } = MonsterBody.Held;
        /// <summary>다시 함정을 놓을 수 있을 때까지 남은 시간</summary>
        public float TrapWait { get; private set; }
        public HospitalGrab Grab { get; private set; } = new() { Victim = -1 };

        /// <summary>소리가 났다. (낸 사람, 위치, 종류)</summary>
        public event Action<int, Vector2, HospitalNoise> Heard;
        /// <summary>붙잡혔다. 곧바로 처형이 시작된다.</summary>
        public event Action<HospitalGrab> Caught;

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
                people[i] = new HospitalPerson { Position = at, Reported = at, Yaw = spot.Yaw };
            }
            PickFuses(FuseCount(count - 1), random);
        }

        /// <summary>탈출하는 사람 수만큼. 혼자여도 둘은 찾아야 한다.</summary>
        public static int FuseCount(int survivors) => Mathf.Clamp(survivors, 2, 4);

        /// <summary>괴물이 풀려날 때까지의 시간</summary>
        public static float HeadStart(int people) => people <= 2 ? 9f : 6f;

        /// <summary>전기가 돌아오면 괴물이 눈이 부셔 잠깐 굳는다. 혼자 쫓길 때는 길다.</summary>
        public static float SurgeSeconds(int people) => people <= 2 ? 6f : 1.5f;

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

        /// <summary>곁에 쓰러져 있어 일으켜 줄 수 있는 사람. 없으면 -1이다.</summary>
        public int HelpTarget(int seat)
        {
            if (!IsActive(seat) || people[seat].Locker >= 0 || people[seat].BindLeft > 0f) return -1;
            int best = -1;
            float least = HelpDistance;
            for (int i = 0; i < people.Length; i++)
            {
                float distance = Vector2.Distance(people[seat].Position, people[i].Position);
                if (people[i].State != PersonState.Down || distance >= least || !plan.CanSee(people[seat].Position, people[i].Position)) continue;
                least = distance;
                best = i;
            }
            return best;
        }

        // ---------- 각자의 컴퓨터가 알려 온 것 ----------

        public void Report(int seat, Vector2 position, float yaw, float pitch, bool isLit, bool isHelping)
        {
            HospitalPerson person = people[seat];
            person.Reported = position;
            person.Yaw = yaw;
            person.Pitch = pitch;
            person.IsLit = isLit;
            person.IsHelping = isHelping;
        }

        public float SpeedLimit(int seat)
        {
            HospitalPerson person = people[seat];
            if (seat != MonsterSeat) return person.State == PersonState.Down ? CrawlSpeed : person.BindLeft > 0f || (person.IsHelping && HelpTarget(seat) >= 0) ? 0f : RunSpeed;
            return Body switch { MonsterBody.Held => 0f, MonsterBody.Swing => SwingSpeed, MonsterBody.Tired => TiredSpeed, _ => MonsterSpeed };
        }

        /// <summary>E. 사람은 숨거나 나오고, 괴물은 앞의 사물함을 연다. 무언가 일어났으면 true.</summary>
        public bool Use(int seat)
        {
            HospitalPerson person = people[seat];
            // 쓰러진 사람 곁에서는 E가 일으키기다.
            if (IsOver || person.State != PersonState.Active || person.BindLeft > 0f || HelpTarget(seat) >= 0) return false;
            IReadOnlyList<HospitalPlan.Item> lockers = plan.Of("locker");
            int near = person.Locker >= 0 ? person.Locker : NearestLocker(plan, person.Position);
            if (near < 0) return false;

            if (seat == MonsterSeat)
            {
                if (Body is MonsterBody.Held or MonsterBody.Swing) return false;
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

        /// <summary>팔을 휘두른다. 걸음은 멈추지 않는다.</summary>
        public bool Swing()
        {
            if (IsOver || Body != MonsterBody.Free) return false;
            Body = MonsterBody.Swing;
            left = SwingSeconds;
            Heard?.Invoke(MonsterSeat, Monster.Position, HospitalNoise.Swing);
            return true;
        }

        /// <summary>발밑에 함정을 놓는다.</summary>
        public bool SetTrap()
        {
            if (IsOver || Body is MonsterBody.Held or MonsterBody.Swing || TrapWait > 0f || traps.Count >= MaxTraps) return false;
            traps.Add(new HospitalTrap { Position = plan.Move(Monster.Position, Facing(Monster.Yaw) * 0.6f, BodyRadius) });
            TrapWait = TrapCooldown;
            Hold(TrapSetSeconds);
            Heard?.Invoke(MonsterSeat, Monster.Position, HospitalNoise.SetTrap);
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
            TimeLeft = Mathf.Max(0f, TimeLeft - dt);
            TrapWait = Mathf.Max(0f, TrapWait - dt);
            left -= dt;
            if (Grab.Victim >= 0 && left <= 0f) EndGrab();
            if (left <= 0f && Body != MonsterBody.Free)
            {
                left = TiredSeconds;
                Body = Body == MonsterBody.Swing ? MonsterBody.Tired : MonsterBody.Free;
            }

            for (int i = 0; i < people.Length; i++)
            {
                HospitalPerson person = people[i];
                person.SafeLeft = Mathf.Max(0f, person.SafeLeft - dt);
                person.BindLeft = Mathf.Max(0f, person.BindLeft - dt);
                person.SeenLeft = Mathf.Max(0f, person.SeenLeft - dt);
                Move(i, dt);
            }
            for (int i = 0; i < people.Length; i++)
            {
                if (i == MonsterSeat || people[i].Locker >= 0) continue;
                // 다친 사람도 기어서 나갈 수 있다.
                if (people[i].State is PersonState.Active or PersonState.Down && HasPower && IsAtExit(people[i].Position)) people[i].State = PersonState.Escaped;
                if (!IsActive(i)) continue;
                PickUp(i);
                StepOnTrap(i);
                if (CanHit(people[i])) Catch(i);
            }
            Help(dt);

            // 뛸 수 있는 사람이 하나도 없으면 구해 줄 사람도 없다.
            bool isAnyone = false;
            for (int i = 0; i < people.Length; i++) isAnyone |= IsActive(i);
            if (Grab.Victim >= 0 || (isAnyone && TimeLeft > 0f)) return;
            IsOver = true;
        }

        private bool CanHit(HospitalPerson person)
        {
            if (Body != MonsterBody.Swing || SwingSeconds - left is < HitFrom or > HitUntil || person.SafeLeft > 0f) return false;
            Vector2 way = person.Position - Monster.Position;
            return way.magnitude < SwingReach && (way.magnitude < 0.6f || Vector2.Angle(Facing(Monster.Yaw), way) < SwingAngle) && plan.CanSee(Monster.Position, person.Position);
        }

        private void StepOnTrap(int seat)
        {
            for (int i = 0; i < traps.Count; i++)
            {
                HospitalTrap trap = traps[i];
                if (trap.State != TrapState.Armed || people[seat].SafeLeft > 0f || Vector2.Distance(trap.Position, people[seat].Position) > TrapRadius) continue;
                trap.State = TrapState.Shut;
                traps[i] = trap;
                people[seat].Position = people[seat].Reported = trap.Position;
                people[seat].BindLeft = BindSeconds;
                people[seat].SeenLeft = SeenSeconds;
                people[seat].Pace = 0f;
                Heard?.Invoke(seat, trap.Position, HospitalNoise.Trapped);
                return;
            }
        }

        // 다친 사람을 일으킨다. 여럿이 도우면 빨라지고, 손을 떼면 천천히 되돌아간다. 하는 동안 신음과 붕대 소리가 난다.
        private void Help(float dt)
        {
            foreach (HospitalPerson person in people) if (person.State == PersonState.Down) person.Help = Mathf.Max(0f, person.Help - dt * 0.25f);
            for (int i = 0; i < people.Length; i++)
            {
                if (!people[i].IsHelping) continue;
                int target = HelpTarget(i);
                if (target < 0) continue;
                HospitalPerson hurt = people[target];
                hurt.Help += dt * (1f / HelpSeconds + 0.25f);
                hurt.GroanLeft -= dt;
                if (hurt.GroanLeft <= 0f)
                {
                    hurt.GroanLeft = GroanSeconds;
                    Heard?.Invoke(target, hurt.Position, HospitalNoise.Help);
                }
                if (hurt.Help < 1f) continue;
                hurt.State = PersonState.Active;
                hurt.SafeLeft = SafeSeconds;
                hurt.Help = 0f;
            }
        }

        // 알려 온 위치 쪽으로, 낼 수 있는 빠르기까지만 옮긴다. 벽 속이나 먼 곳을 알려 와도 갈 수 없다.
        private void Move(int seat, float dt)
        {
            HospitalPerson person = people[seat];
            if (person.State is PersonState.Held or PersonState.Escaped || person.Locker >= 0) return;
            Vector2 before = person.Position;
            float reach = SpeedLimit(seat) * 1.12f * dt;
            person.Position = plan.Move(before, Vector2.ClampMagnitude(person.Reported - before, reach), BodyRadius);
            float moved = Vector2.Distance(before, person.Position);
            // 위치는 띄엄띄엄 오므로 0.25초쯤의 평균으로 걷는지 뛰는지 안다.
            person.Pace += moved / PaceSeconds - person.Pace * dt / PaceSeconds;
            if (seat == MonsterSeat || person.State != PersonState.Active || !person.IsRunning) return;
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
            person.State = PersonState.Held;
            person.BindLeft = person.Help = person.GroanLeft = 0f;
            person.Pace = 0f;
            Vector2 at = Monster.Position, way = person.Position - at;
            float yaw = way.sqrMagnitude > 0.01f ? Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg : Monster.Yaw;
            Vector2 landing = LandingFrom(at, ref yaw);
            Grab = new HospitalGrab { Victim = seat, Position = at, Yaw = yaw, Landing = landing };
            Hold(GrabSeconds);
            Monster.Yaw = yaw;
            Caught?.Invoke(Grab);
        }

        // 던질 자리. 앞이 막혀 있으면 트인 쪽으로 돌아선다.
        private Vector2 LandingFrom(Vector2 at, ref float yaw)
        {
            float best = yaw, longest = 0f;
            for (int i = 0; i < 16; i++)
            {
                float turn = yaw + (i + 1) / 2 * (i % 2 == 0 ? 22.5f : -22.5f), clear = 0f;
                while (clear < 3.2f && plan.CanWalk(at, at + Facing(turn) * (clear + 0.2f))) clear += 0.2f;
                if (clear <= longest + 0.3f) continue;
                longest = clear;
                best = turn;
                if (clear > 2.8f) break;
            }
            yaw = best;
            return plan.Move(at, Facing(best) * longest, BodyRadius);
        }

        private void EndGrab()
        {
            HospitalPerson person = people[Grab.Victim];
            person.State = PersonState.Down;
            person.Position = person.Reported = Grab.Landing;
            Grab = new HospitalGrab { Victim = -1 };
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
