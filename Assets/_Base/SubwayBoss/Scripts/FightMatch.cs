using System;
using System.Collections.Generic;
using System.Linq;

namespace HaemulBibim.SubwayBoss
{
    /// <summary>전투의 진행을 화면에 전한다. 혼자 할 때는 게임이 바로 받고, 온라인에서는 보드 연결부가 모두에게 보낸다.</summary>
    public interface IFightStage
    {
        void Snapshot(BossState boss, HeroState[] heroes);
        void Fired(Shot shot);
        /// <summary>보스의 공격에 맞았다.</summary>
        void HeroHurt(int seat, float damage, Impact impact);
        /// <summary>보스를 때렸다. 자세가 무너진 동안의 치명타면 isCritical</summary>
        void BossHurt(int seat, float damage, bool isCritical);
        void HeroFell(int seat);
        void HeroRescued(int seat, int rescuer);
        void Finished(bool won);
    }

    /// <summary>
    /// 방장이 돌리는 전투. 참가자는 누른 것만 보내고 위치, 피해, 보스의 행동은 모두 여기서 정한다.
    /// 참가자의 화면은 조금 늦으므로, 맞았는지는 그 사람이 누를 때 보던 보스의 자세(Seen)로 가린다.
    /// </summary>
    public sealed class FightMatch
    {
        /// <summary>이보다 늦게 본 것은 인정하지 않는다(틱)</summary>
        public const int MaxLate = 20;
        private const int SnapshotEvery = 2, WaitTicks = 20, FirstWaitTicks = 150, MaxLead = 12, Frames = 64;
        private const int RescueTicks = 130;
        private const float RescueReach = 1.7f, RescueHealth = 50f, RageAt = 0.55f, CriticalScale = 1.8f;
        private static readonly float[] HealthScale = { 1f, 1.85f, 2.65f, 3.5f };

        private sealed class Seat
        {
            public readonly Queue<HeroInput> Inputs = new();
            public HeroState State;
            public int Expected, Waited, Seen, HitSerial = -1, HitMask;
            public readonly HashSet<int> Shots = new();
            public float Threat;
            public FightBot Bot;
        }

        private readonly Seat[] seats;
        private readonly IFightStage stage;
        private readonly Random random;
        private readonly BossState[] frames = new BossState[Frames];
        private readonly List<Shot> shots = new();
        private int limit;
        private readonly float postureMax;
        private BossState boss;
        private int tick, restTicks, sameMoves, nextShot, gatherLevel, leaps, dying = -1;
        private float left, circling = 1f;
        private BossMove last;

        public bool IsOver { get; private set; }
        public bool IsWon { get; private set; }
        public int Tick => tick;
        public BossState Boss => boss;
        public IReadOnlyList<Shot> Shots => shots;
        public int Count => seats.Length;
        public HeroState Hero(int seat) => seats[seat].State;

        public FightMatch(IFightStage stage, int players, int seed, float seconds)
        {
            this.stage = stage;
            random = new Random(seed);
            limit = (int)(seconds * BossMoves.TicksPerSecond);
            seats = Enumerable.Range(0, players).Select(i => new Seat { State = StartOf(i, players) }).ToArray();
            boss = StartBoss(players);
            postureMax = 85f * HealthScale[players - 1];
            restTicks = 40;
            for (int i = 0; i < Frames; i++) frames[i] = boss;
        }

        public static HeroState StartOf(int seat, int players) =>
            HeroRules.Start((seat - (players - 1) * 0.5f) * 1.7f, -7.5f, 0f, players == 1 ? 5 : players == 2 ? 4 : 3);

        public static BossState StartBoss(int players)
        {
            float health = 600f * HealthScale[players - 1];
            return new BossState { Z = 4.5f, Yaw = MathF.PI, Health = health, MaxHealth = health, Held = -1, Target = -1 };
        }

        public void AddBot(int seat, float skill, int seed) => seats[seat].Bot = new FightBot(skill, seed);

        /// <summary>first는 inputs[0]이 몇 번째 틱의 입력인지다. 이미 지나간 것은 버린다.</summary>
        public void Feed(int seat, int first, HeroInput[] inputs)
        {
            if (IsOver || seat < 0 || seat >= seats.Length || inputs == null || inputs.Length > 60) return;
            Seat target = seats[seat];
            for (int i = 0; i < inputs.Length; i++)
            {
                if (first + i != target.Expected) continue;
                target.Expected++;
                target.Inputs.Enqueue(inputs[i]);
            }
        }

        /// <summary>실제로 흐른 시간만큼 돌린다.</summary>
        public void Advance(float seconds)
        {
            left += Math.Min(seconds, 0.5f) * BossMoves.TicksPerSecond;
            for (; left >= 1f && !IsOver; left--) Step();
        }

        public void Step()
        {
            tick++;
            StepBoss();
            boss.Tick = tick;
            frames[tick % Frames] = boss;
            shots.RemoveAll(shot => shot.IsOver(tick - MaxLate));
            for (int i = 0; i < seats.Length; i++) StepSeat(i);
            // 컷신 동안에는 남은 시간도 일으키던 것도 멈춘다.
            if (boss.Move == BossMove.Rage) limit++;
            else Rescue();
            if (tick % SnapshotEvery == 0) stage.Snapshot(boss, Array.ConvertAll(seats, seat => seat.State));

            if (dying >= 0)
            {
                if (tick - dying >= 150) End(true);
            }
            else if (seats.All(seat => !seat.State.IsUp) || tick >= limit) End(false);
        }

        private void End(bool won)
        {
            IsOver = true;
            IsWon = won;
            stage.Snapshot(boss, Array.ConvertAll(seats, seat => seat.State));
            stage.Finished(won);
        }

        // ---------- 사람 ----------

        private void StepSeat(int index)
        {
            Seat seat = seats[index];
            if (seat.Bot != null)
            {
                Run(index, seat.Bot.Think(this, index, frames[Math.Max(0, tick - FightBot.Delay) % Frames]));
                return;
            }
            // 밀린 입력은 조금씩 더 돌려 따라잡는다. 흐른 시간보다 앞서갈 수는 없다.
            int count = seat.Inputs.Count > 25 ? 4 : seat.Inputs.Count > 5 ? 2 : 1;
            for (; count > 0 && seat.Inputs.Count > 0 && seat.State.Tick < tick + MaxLead; count--)
            {
                seat.Waited = 0;
                Run(index, seat.Inputs.Dequeue());
            }
            if (count == 0 || seat.Inputs.Count > 0 || seat.State.Tick >= tick) return;

            // 입력이 끊긴 사람은 잠깐 기다렸다가 손을 뗀 것으로 본다.
            if (++seat.Waited <= (seat.State.Tick == 0 ? FirstWaitTicks : WaitTicks)) return;
            Run(index, new HeroInput { Seen = tick - WaitTicks });
            seat.Expected = seat.State.Tick;
        }

        private void Run(int index, HeroInput input)
        {
            Seat seat = seats[index];
            int seen = Math.Min(tick, Math.Max(Math.Max(seat.Seen, tick - MaxLate), input.Seen));
            BossState view = frames[seen % Frames];
            HeroRules.Step(ref seat.State, input, view.X, view.Z);
            if (seat.State.Act == HeroAct.Held) CarryHeld(index);
            if (HeroRules.IsHitting(seat.State, out float damage, out float posture)) Strike(index, view, damage, posture);
            for (int t = seat.Seen + 1; t <= seen; t++) Defend(index, frames[t % Frames], t);
            seat.Seen = seen;
        }

        /// <summary>휘두른 봉이 보스의 몸에 닿는지. 내 화면에서 먼저 불꽃을 튀길 때도 같은 것으로 가린다.</summary>
        public static bool Touches(in HeroState hero, in BossState boss)
        {
            if (BossMoves.IsAloft(boss)) return false;
            float dx = boss.X - hero.X, dz = boss.Z - hero.Z, away = MathF.Sqrt(dx * dx + dz * dz);
            float reach = (hero.Act == HeroAct.Heavy ? 2.1f : 1.9f) + BossMoves.BossRadius;
            return away <= reach && MathF.Abs(HeroRules.Wrap(MathF.Atan2(dx, dz) - hero.Yaw)) <= 1.25f;
        }

        private void Strike(int index, in BossState view, float damage, float posture)
        {
            if (!Touches(seats[index].State, view)) return;
            if (dying >= 0 || boss.Move == BossMove.Rage) return;
            bool isCritical = boss.Move == BossMove.Broken;
            if (isCritical) damage *= CriticalScale;
            boss.Health = MathF.Max(0f, boss.Health - damage);
            seats[index].Threat += damage;
            stage.BossHurt(index, damage, isCritical);
            if (boss.Health <= 0f)
            {
                Release(false);
                Begin(BossMove.Dead);
                dying = tick;
                return;
            }
            if (isCritical) return;
            boss.Posture += posture;
            if (boss.Posture < postureMax) return;
            boss.Posture = 0f;
            Release(false);
            Begin(BossMove.Broken);
        }

        private void Defend(int index, in BossState view, int when)
        {
            Seat seat = seats[index];
            if (dying >= 0 || boss.Move == BossMove.Rage || !seat.State.IsUp) return;
            if (seat.HitSerial != view.Serial) (seat.HitSerial, seat.HitMask) = (view.Serial, 0);
            Strike[] strikes = BossMoves.Of(view.Move).Strikes;
            for (int i = 0; i < strikes.Length; i++)
            {
                if ((seat.HitMask & 1 << i) != 0 || !BossMoves.IsLive(strikes[i], view.MoveTick) || !BossMoves.Reaches(strikes[i], view, seat.State.X, seat.State.Z)) continue;
                if (HeroRules.IsSafe(seat.State)) continue;
                seat.HitMask |= 1 << i;
                Hurt(index, strikes[i].Damage, strikes[i].Impact, view.X, view.Z);
            }
            foreach (Shot shot in shots)
            {
                if (HeroRules.IsSafe(seat.State) || seat.Shots.Contains(shot.Id) || !shot.Touches(when, seat.State.X, seat.State.Z)) continue;
                seat.Shots.Add(shot.Id);
                Hurt(index, shot.Damage, shot.Kind == ShotKind.Ring ? Impact.Knock : Impact.Stagger, shot.X, shot.Z);
            }
        }

        private void Hurt(int index, float damage, Impact impact, float fromX, float fromZ)
        {
            ref HeroState hero = ref seats[index].State;
            if (impact == Impact.Grab)
            {
                // 이미 다른 동작으로 넘어갔거나 누군가를 잡고 있으면 놓친 것이다.
                if (boss.Move != BossMove.Grab || boss.Held >= 0) return;
                HeroRules.Begin(ref hero, HeroAct.Held);
                Begin(BossMove.Beat);
                boss.Held = (sbyte)index;
                stage.HeroHurt(index, 0f, impact);
                return;
            }
            float dx = hero.X - fromX, dz = hero.Z - fromZ, away = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dz * dz)), push = impact == Impact.Knock ? 11f : 4.5f;
            hero.Health = MathF.Max(0f, hero.Health - damage);
            (hero.PushX, hero.PushZ) = (dx / away * push, dz / away * push);
            if (impact == Impact.Knock) hero.Yaw = MathF.Atan2(-dx, -dz);
            stage.HeroHurt(index, damage, impact);
            if (hero.Health > 0f)
            {
                HeroRules.Begin(ref hero, impact == Impact.Knock ? HeroAct.Knocked : HeroAct.Stagger);
                if (impact == Impact.Stagger) hero.Guard = 14;
                return;
            }
            HeroRules.Begin(ref hero, HeroAct.Downed);
            hero.Rescue = 0;
            seats[index].Threat = 0f;
            stage.HeroFell(index);
        }

        private void CarryHeld(int index)
        {
            ref HeroState hero = ref seats[index].State;
            if (boss.Held != index)
            {
                HeroRules.Begin(ref hero, HeroAct.Free);
                return;
            }
            hero.X = boss.X + MathF.Sin(boss.Yaw) * 1.5f;
            hero.Z = boss.Z + MathF.Cos(boss.Yaw) * 1.5f;
            HeroRules.Clamp(ref hero);
            hero.Yaw = HeroRules.Wrap(boss.Yaw + MathF.PI);
        }

        private void Release(bool thrown)
        {
            int index = boss.Held;
            boss.Held = -1;
            if (index < 0 || seats[index].State.Act != HeroAct.Held) return;
            HeroRules.Begin(ref seats[index].State, HeroAct.Free);
            if (thrown) Hurt(index, 46f, Impact.Knock, boss.X, boss.Z);
        }

        private void Rescue()
        {
            for (int i = 0; i < seats.Length; i++)
            {
                if (seats[i].State.IsUp) continue;
                int helper = -1;
                for (int j = 0; j < seats.Length; j++)
                    if (seats[j].State.Act == HeroAct.Revive && Away(seats[i].State, seats[j].State.X, seats[j].State.Z) < RescueReach) helper = j;
                ref HeroState hero = ref seats[i].State;
                hero.Rescue = Math.Max(0, hero.Rescue + (helper >= 0 ? 1 : -1));
                if (hero.Rescue < RescueTicks) continue;
                HeroRules.Begin(ref hero, HeroAct.Free);
                hero.Rescue = 0;
                hero.Health = RescueHealth;
                hero.Stamina = HeroRules.MaxStamina;
                hero.Guard = 60;
                stage.HeroRescued(i, helper);
            }
        }

        public static float RescueShare(in HeroState hero) => hero.Rescue / (float)RescueTicks;

        // ---------- 보스 ----------

        private void Begin(BossMove move)
        {
            boss.Move = move;
            boss.MoveTick = 0;
            boss.Serial++;
            // 컷신이 시작되면 날아가던 것도 사라진다.
            if (move == BossMove.Rage) shots.Clear();
        }

        private void StepBoss()
        {
            boss.MoveTick++;
            if (dying >= 0) return;
            boss.Posture = MathF.Max(0f, boss.Posture - postureMax * 0.02f * BossMoves.Step);
            if (boss.Target < 0 || !IsTarget(boss.Target)) boss.Target = (sbyte)PickTarget();
            if (boss.Move == BossMove.Rest)
            {
                Prowl();
                return;
            }

            MoveData data = BossMoves.Of(boss.Move);
            float time = boss.MoveTick * BossMoves.Step;
            // 컷신의 카메라가 벽에 막히지 않도록 가운데를 본다.
            if (boss.Move == BossMove.Rage && time < 0.8f) boss.Yaw = HeroRules.Turn(boss.Yaw, MathF.Atan2(-boss.X, -boss.Z), 6f * BossMoves.Step);
            foreach (Dash turn in data.Turns)
                if (boss.Target >= 0 && time > turn.From && time <= turn.To) Face(boss.Target, turn.Speed);
            foreach (Dash dash in data.Dashes)
                if (time > dash.From && time <= dash.To) Advance(boss.Yaw, dash.Speed, dash.Speed > 0f && boss.Move != BossMove.Spin);
            for (int i = 0; i < data.Shots.Length; i++)
                if (boss.MoveTick == (int)MathF.Round(data.Shots[i] * BossMoves.TicksPerSecond)) Fire(i);
            if (boss.Move == BossMove.Beat && boss.MoveTick == 100) Release(true);
            if (boss.Move == BossMove.Gather && time >= BossMoves.GatherSeconds[gatherLevel])
            {
                // 여럿이 둘러싸고 있으면 사방으로, 아니면 앞으로 쏟아 낸다.
                Begin(random.NextDouble() < (Closest() < 4f ? 0.7 : 0.4) ? BossMove.Burst : BossMove.Fan);
                return;
            }
            // 화가 나면 내려찍은 자리에서 다시 뛰어오른다.
            if (leaps > 0 && boss.Move is (BossMove.Slam or BossMove.Leap) && time >= data.Strikes[0].To + 0.42f)
            {
                leaps--;
                boss.Target = (sbyte)PickTarget();
                Begin(BossMove.Leap);
                return;
            }
            if (boss.MoveTick < data.Ticks) return;

            if (boss.Move == BossMove.Rage) boss.IsRaged = true;
            if (!boss.IsRaged && boss.Health < boss.MaxHealth * RageAt)
            {
                Begin(BossMove.Rage);
                return;
            }
            // 화가 나면 연격이 끝나는가 싶을 때 한 번 더 이어진다.
            if (boss.IsRaged && boss.Move == BossMove.Combo && random.NextDouble() < 0.5)
            {
                Begin(Closest() < 4.2f ? BossMove.Cyclone : BossMove.Thrust);
                return;
            }
            float rest = boss.Move == BossMove.Rage ? 0.9f : boss.Move == BossMove.Broken ? 0.35f : (float)(0.75 + random.NextDouble() * 0.65) * (1f - 0.09f * (seats.Length - 1)) * (boss.IsRaged ? 0.75f : 1f) + data.Rest;
            restTicks = Math.Max(3, (int)(rest * BossMoves.TicksPerSecond));
            if (random.NextDouble() < 0.55) boss.Target = (sbyte)PickTarget();
            circling = random.Next(2) == 0 ? 1f : -1f;
            Begin(BossMove.Rest);
        }

        // 다음 공격까지 노려보며 다가가거나 옆으로 돈다.
        private void Prowl()
        {
            if (boss.Target < 0) return;
            HeroState target = seats[boss.Target].State;
            Face(boss.Target, 260f);
            float away = Away(target, boss.X, boss.Z), pace = boss.IsRaged ? 4.2f : 3f;
            if (away > 3.4f) Advance(boss.Yaw, pace, true);
            else Advance(boss.Yaw + MathF.PI * 0.5f * circling, pace * 0.45f, false);

            // 회복하려는 사람을 보면 바로 덤빈다.
            for (int i = 0; i < seats.Length; i++)
            {
                HeroState hero = seats[i].State;
                if (hero.Act != HeroAct.Drink || hero.ActTick != 6 || boss.MoveTick < 6 || random.NextDouble() > 0.7) continue;
                boss.Target = (sbyte)i;
                Use(Away(hero, boss.X, boss.Z) < 9f ? BossMove.Thrust : BossMove.Notes);
                return;
            }
            if (boss.MoveTick >= restTicks) Use(Choose(away));
        }

        private void Use(BossMove move)
        {
            sameMoves = move == last ? sameMoves + 1 : 0;
            last = move;
            gatherLevel = random.Next(3);
            leaps = boss.IsRaged && move == BossMove.Slam ? random.Next(1, 3) : 0;
            Begin(move);
        }

        private BossMove Choose(float away)
        {
            if (!boss.IsRaged && boss.Health < boss.MaxHealth * RageAt) return BossMove.Rage;
            int near = 0, behind = 0;
            foreach (Seat seat in seats)
            {
                HeroState hero = seat.State;
                if (!hero.IsUp || Away(hero, boss.X, boss.Z) > 4f) continue;
                near++;
                if (MathF.Abs(HeroRules.Wrap(MathF.Atan2(hero.X - boss.X, hero.Z - boss.Z) - boss.Yaw)) > 1.6f) behind++;
            }
            var odds = new (BossMove move, float weight)[]
            {
                (BossMove.Combo, away < 5f ? 3.2f : 0.3f),
                (BossMove.Slam, away < 8f ? 2.4f : 1.4f),
                (BossMove.Gather, away > 3.5f ? 2.2f : 1.2f),
                (BossMove.Flurry, boss.IsRaged && away < 6f ? 3f : 0f),
                (BossMove.Thrust, away > 3.5f ? 2.6f : 0.7f),
                (BossMove.Notes, away > 5f ? 2.2f : 0.8f),
                (BossMove.Spin, boss.IsRaged ? 0f : near >= 2 ? 1.2f + near * 0.8f + behind : behind * 2.5f),
                (BossMove.Cyclone, boss.IsRaged ? 1.4f + near * 0.7f : 0f),
                (BossMove.Rings, boss.IsRaged ? 1.7f : 0f),
                (BossMove.Grab, boss.IsRaged && away < 6f ? 1.6f : 0f)
            };
            float total = 0f;
            for (int i = 0; i < odds.Length; i++)
            {
                if (odds[i].move == last) odds[i].weight *= sameMoves > 0 ? 0f : 0.35f;
                total += odds[i].weight;
            }
            float roll = (float)random.NextDouble() * total;
            foreach ((BossMove move, float weight) in odds)
                if ((roll -= weight) < 0f) return move;
            return BossMove.Combo;
        }

        private void Fire(int index)
        {
            switch (boss.Move)
            {
                case BossMove.Rings:
                    Launch(ShotKind.Ring, boss.Yaw);
                    return;
                case BossMove.Slam or BossMove.Leap or BossMove.Flurry:
                    Strike blow = BossMoves.Of(boss.Move).Strikes[^1];
                    Launch(ShotKind.Wave, boss.Yaw, ahead: blow.Ahead);
                    return;
                case BossMove.Fan:
                    // 홀수 번째는 반 칸 비껴 쏘아 앞에서 비었던 자리를 메운다.
                    int fan = 5 + gatherLevel + (boss.IsRaged ? 1 : 0);
                    Launch(ShotKind.Fan, boss.Yaw + (index % 2 == 0 ? 0f : 0.5f * 1.9f / (fan - 1)), fan, 1.9f);
                    return;
                case BossMove.Burst:
                    int around = 11 + gatherLevel * 2 + (boss.IsRaged ? 2 : 0);
                    Launch(ShotKind.Fan, boss.Yaw + index * 0.5f * BossMoves.Tau / around, around, BossMoves.Tau);
                    if (boss.IsRaged && index == 3) Launch(ShotKind.Ring, boss.Yaw);
                    return;
            }

            // 여럿이면 음표마다 다른 사람을 노린다.
            int target = boss.Target;
            for (int i = 1; index > 0 && i <= seats.Length; i++)
            {
                int next = (boss.Target + index + i - 1 + seats.Length) % seats.Length;
                if (!IsTarget(next)) continue;
                target = next;
                break;
            }
            float yaw = target >= 0 ? MathF.Atan2(seats[target].State.X - boss.X, seats[target].State.Z - boss.Z) : boss.Yaw;
            // 화가 나면 마지막은 양옆으로 하나씩 더 나간다.
            bool isWide = boss.IsRaged && index == 2;
            Launch(ShotKind.Note, yaw, isWide ? 3 : 1, 0.64f);
        }

        private void Launch(ShotKind kind, float yaw, int count = 1, float spread = 0f, float ahead = 0f)
        {
            var shot = new Shot { Id = nextShot + 1, Tick = tick, Kind = kind, X = boss.X + MathF.Sin(boss.Yaw) * ahead, Z = boss.Z + MathF.Cos(boss.Yaw) * ahead, Yaw = yaw, Count = (byte)count, Spread = spread };
            nextShot += count;
            shots.AddRange(shot.Split());
            stage.Fired(shot);
        }

        private void Face(int seat, float degrees)
        {
            HeroState hero = seats[seat].State;
            boss.Yaw = HeroRules.Turn(boss.Yaw, MathF.Atan2(hero.X - boss.X, hero.Z - boss.Z), degrees / 57.29578f * BossMoves.Step);
        }

        private void Advance(float yaw, float speed, bool stopsAtTarget)
        {
            float x = MathF.Sin(yaw), z = MathF.Cos(yaw);
            // 노린 사람을 지나치지 않게 코앞에서 멈춘다. 찌르기만 뚫고 지나간다.
            if (stopsAtTarget && boss.Move is not (BossMove.Thrust or BossMove.Grab) && boss.Target >= 0)
            {
                HeroState hero = seats[boss.Target].State;
                float ahead = (hero.X - boss.X) * x + (hero.Z - boss.Z) * z;
                if (ahead < 1.9f && ahead > 0f) return;
            }
            boss.X += x * speed * BossMoves.Step;
            boss.Z += z * speed * BossMoves.Step;
            float far = MathF.Sqrt(boss.X * boss.X + boss.Z * boss.Z), edge = BossMoves.Arena - BossMoves.BossRadius;
            if (far <= edge) return;
            boss.X *= edge / far;
            boss.Z *= edge / far;
        }

        public bool IsTarget(int seat) => seats[seat].State.Act is not (HeroAct.Downed or HeroAct.Held);

        // 가깝고 많이 때린 사람을 더 자주 노린다.
        private int PickTarget()
        {
            float total = 0f, damage = 1f + seats.Sum(seat => seat.Threat);
            var weights = new float[seats.Length];
            for (int i = 0; i < seats.Length; i++)
            {
                if (IsTarget(i)) weights[i] = 0.35f + seats[i].Threat / damage + 1.6f / (1f + Away(seats[i].State, boss.X, boss.Z) * 0.5f);
                total += weights[i];
                seats[i].Threat *= 0.7f;
            }
            float roll = (float)random.NextDouble() * total;
            for (int i = 0; i < seats.Length; i++)
                if (weights[i] > 0f && (roll -= weights[i]) <= 0f) return i;
            return Array.FindIndex(seats, seat => seat.State.Act is not (HeroAct.Downed or HeroAct.Held));
        }

        private float Closest() => seats.Where(seat => seat.State.IsUp).Select(seat => Away(seat.State, boss.X, boss.Z)).DefaultIfEmpty(99f).Min();

        private static float Away(in HeroState hero, float x, float z) => MathF.Sqrt((hero.X - x) * (hero.X - x) + (hero.Z - z) * (hero.Z - z));
    }
}
