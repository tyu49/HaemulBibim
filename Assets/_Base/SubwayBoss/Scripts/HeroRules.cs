using System;

namespace HaemulBibim.SubwayBoss
{
    public enum HeroEvent : byte { Roll, Swing, Charged, Drink, Drank, Tired }

    /// <summary>
    /// 한 사람의 이동, 구르기, 공격, 스태미나. 상태와 입력이 같으면 어디서 돌려도 결과가 같아서
    /// 내 화면은 기다리지 않고 먼저 움직이고, 방장의 상태가 오면 그 뒤의 입력만 다시 돌려 맞춘다.
    /// </summary>
    public static class HeroRules
    {
        public const float MaxHealth = 100f, MaxStamina = 100f, FlaskHeal = 55f;
        public const float WalkSpeed = 3.7f, RunSpeed = 5.8f;
        public const int RollTicks = 32, RollSafe = 20, StaggerTicks = 26, KnockedTicks = 62, DrinkTicks = 62, SipTick = 38;
        public const int HeavyMin = 16, HeavyMax = 52, HeavySwing = 8, HeavyTicks = 38, QueueTicks = 16;
        public const float RollCost = 22f, HeavyCost = 26f, RollDistance = 4.1f;
        private const float RunCost = 13f, Recover = 46f;
        private const int BreathTicks = 26;

        // 공격마다: 닿는 틱, 다음 행동으로 넘어갈 수 있는 틱, 전체 틱, 스태미나, 앞으로 내딛는 빠르기
        private static readonly (int hit, int cancel, int total, float cost, float lunge)[] Lights = { (13, 21, 34, 15f, 3.2f), (12, 20, 34, 15f, 3.2f), (17, 28, 44, 20f, 4.6f) };

        public static HeroState Start(float x, float z, float yaw, int flasks) =>
            new() { X = x, Z = z, Yaw = yaw, Health = MaxHealth, Stamina = MaxStamina, Flasks = (byte)flasks };

        public static bool IsLight(HeroAct act) => act is HeroAct.Light1 or HeroAct.Light2 or HeroAct.Light3;
        public static int LightTicks(HeroAct act) => Lights[act - HeroAct.Light1].total;

        /// <summary>구르는 앞부분, 넘어진 동안, 일어난 직후에는 맞지 않는다.</summary>
        public static bool IsSafe(in HeroState hero) => hero.Guard > 0 || hero.Act == HeroAct.Roll && hero.ActTick <= RollSafe || hero.Act is HeroAct.Knocked or HeroAct.Held or HeroAct.Downed;

        /// <summary>이 틱에 무기가 닿으면 준 피해와 자세 피해를 돌려준다.</summary>
        public static bool IsHitting(in HeroState hero, out float damage, out float posture)
        {
            damage = posture = 0f;
            if (IsLight(hero.Act) && hero.ActTick == Lights[hero.Act - HeroAct.Light1].hit)
            {
                damage = hero.Act == HeroAct.Light3 ? 15f : 10f;
                posture = hero.Act == HeroAct.Light3 ? 9f : 5f;
                return true;
            }
            if (hero.Act != HeroAct.Heavy || !hero.IsReleased || hero.ActTick != HeavySwing) return false;
            float power = (float)(hero.Charge - HeavyMin) / (HeavyMax - HeavyMin);
            damage = 20f + 24f * power;
            posture = 14f + 22f * power;
            return true;
        }

        public static void Step(ref HeroState hero, HeroInput input, float bossX, float bossZ, Action<HeroEvent> happened = null)
        {
            hero.Tick++;
            hero.ActTick++;
            if (hero.Guard > 0) hero.Guard--;
            Remember(ref hero, input);

            float speed = 0f, way = input.Way > 0 ? HeroInput.Unpack(input.Way) : hero.Yaw;
            float moveX = 0f, moveZ = 0f;
            bool isRunning = false;
            switch (hero.Act)
            {
                case HeroAct.Free:
                    if (TryAct(ref hero, input, happened)) break;
                    if (input.Has(HeroKeys.Revive)) { Begin(ref hero, HeroAct.Revive); break; }
                    if (input.Way == 0 && !input.Has(HeroKeys.Lock)) break;
                    isRunning = input.Way > 0 && input.Has(HeroKeys.Run) && hero.Stamina > 0f;
                    speed = input.Way == 0 ? 0f : isRunning ? RunSpeed : WalkSpeed;
                    // 락온 중에는 보스를 바라본 채 옆걸음질한다. 달릴 때만 가는 쪽을 본다.
                    hero.Yaw = Turn(hero.Yaw, input.Has(HeroKeys.Lock) && !isRunning && input.Aim > 0 ? HeroInput.Unpack(input.Aim) : way, 14f * BossMoves.Step);
                    break;
                case HeroAct.Roll:
                    float roll = hero.ActTick / (float)RollTicks;
                    // 처음에 확 나가고 끝에서 잦아든다. 적분하면 RollDistance다.
                    float push = RollDistance * 2f * (1f - roll) / (RollTicks * BossMoves.Step);
                    moveX = hero.PushX * push;
                    moveZ = hero.PushZ * push;
                    if (hero.ActTick >= RollTicks - 5 && TryAct(ref hero, input, happened)) break;
                    if (hero.ActTick >= RollTicks) Begin(ref hero, HeroAct.Free);
                    break;
                case HeroAct.Light1:
                case HeroAct.Light2:
                case HeroAct.Light3:
                    (int hit, int cancel, int total, float _, float lunge) = Lights[hero.Act - HeroAct.Light1];
                    if (hero.ActTick < hit) Aim(ref hero, input, 9f);
                    if (hero.ActTick > hit - 8 && hero.ActTick <= hit) (moveX, moveZ) = (MathF.Sin(hero.Yaw) * lunge, MathF.Cos(hero.Yaw) * lunge);
                    if (hero.ActTick >= cancel && TryAct(ref hero, input, happened)) break;
                    if (hero.ActTick >= total) Begin(ref hero, HeroAct.Free);
                    break;
                case HeroAct.Heavy:
                    StepHeavy(ref hero, input, ref moveX, ref moveZ, happened);
                    break;
                case HeroAct.Drink:
                    if (input.Way > 0) speed = 1.3f;
                    if (hero.ActTick == SipTick)
                    {
                        hero.Flasks--;
                        hero.Health = MathF.Min(MaxHealth, hero.Health + FlaskHeal);
                        happened?.Invoke(HeroEvent.Drank);
                    }
                    if (hero.ActTick >= SipTick + 8 && TryAct(ref hero, input, happened)) break;
                    if (hero.ActTick >= DrinkTicks) Begin(ref hero, HeroAct.Free);
                    break;
                case HeroAct.Revive:
                    if (TryAct(ref hero, input, happened)) break;
                    if (!input.Has(HeroKeys.Revive)) Begin(ref hero, HeroAct.Free);
                    break;
                case HeroAct.Stagger:
                    Slide(ref hero, ref moveX, ref moveZ);
                    if (hero.ActTick >= StaggerTicks) Begin(ref hero, HeroAct.Free);
                    break;
                case HeroAct.Knocked:
                    Slide(ref hero, ref moveX, ref moveZ);
                    // 다 일어나기 전에 굴러서 빠져나올 수 있다.
                    if (hero.ActTick >= KnockedTicks - 16 && hero.Queued == HeroKeys.Roll && TryAct(ref hero, input, happened)) break;
                    if (hero.ActTick < KnockedTicks) break;
                    Begin(ref hero, HeroAct.Free);
                    hero.Guard = 22;
                    break;
            }

            if (speed > 0f) (moveX, moveZ) = (MathF.Sin(way) * speed, MathF.Cos(way) * speed);
            hero.Speed = speed;
            hero.X += moveX * BossMoves.Step;
            hero.Z += moveZ * BossMoves.Step;
            KeepInside(ref hero, bossX, bossZ);
            Breathe(ref hero, isRunning, happened);
        }

        private static void StepHeavy(ref HeroState hero, HeroInput input, ref float moveX, ref float moveZ, Action<HeroEvent> happened)
        {
            if (!hero.IsReleased)
            {
                Aim(ref hero, input, 9f);
                hero.Charge = hero.ActTick;
                if (hero.Queued == HeroKeys.Roll && TryAct(ref hero, input, happened)) return;
                if (hero.Charge == HeavyMax) happened?.Invoke(HeroEvent.Charged);
                bool isHeld = input.Has(HeroKeys.Heavy) && hero.Charge < HeavyMax + 25;
                if (isHeld || hero.Charge < HeavyMin) return;
                hero.Charge = Math.Min(hero.Charge, HeavyMax);
                hero.IsReleased = true;
                hero.ActTick = 0;
                hero.Queued = HeroKeys.None;
                happened?.Invoke(HeroEvent.Swing);
                return;
            }
            if (hero.ActTick <= HeavySwing) (moveX, moveZ) = (MathF.Sin(hero.Yaw) * 6f, MathF.Cos(hero.Yaw) * 6f);
            if (hero.ActTick >= HeavyTicks - 12 && TryAct(ref hero, input, happened)) return;
            if (hero.ActTick >= HeavyTicks) Begin(ref hero, HeroAct.Free);
        }

        // 바쁠 때 누른 것은 잠깐 기억했다가 할 수 있게 되는 순간 한다.
        private static void Remember(ref HeroState hero, HeroInput input)
        {
            if (hero.QueueLeft > 0 && --hero.QueueLeft == 0) hero.Queued = HeroKeys.None;
            HeroKeys pressed = input.Has(HeroKeys.Roll) ? HeroKeys.Roll : input.Has(HeroKeys.Light) ? HeroKeys.Light : input.Has(HeroKeys.Drink) ? HeroKeys.Drink : HeroKeys.None;
            if (pressed == HeroKeys.None && input.Has(HeroKeys.Heavy) && hero.Act != HeroAct.Heavy) pressed = HeroKeys.Heavy;
            if (pressed == HeroKeys.None || pressed == HeroKeys.Heavy && hero.Queued != HeroKeys.None && hero.Queued != HeroKeys.Heavy) return;
            hero.Queued = pressed;
            hero.QueuedWay = input.Way;
            hero.QueueLeft = QueueTicks;
        }

        private static bool TryAct(ref HeroState hero, HeroInput input, Action<HeroEvent> happened)
        {
            HeroKeys wanted = hero.Queued;
            if (wanted == HeroKeys.None) return false;
            // 스태미나는 조금이라도 있으면 쓸 수 있고, 모자란 만큼은 0에서 멈춘다.
            if (wanted != HeroKeys.Drink && hero.Stamina <= 0f)
            {
                hero.Queued = HeroKeys.None;
                happened?.Invoke(HeroEvent.Tired);
                return false;
            }
            HeroAct before = hero.Act;
            switch (wanted)
            {
                case HeroKeys.Roll:
                    byte go = input.Way > 0 ? input.Way : hero.QueuedWay;
                    float yaw = go > 0 ? HeroInput.Unpack(go) : hero.Yaw + MathF.PI;
                    (hero.PushX, hero.PushZ) = (MathF.Sin(yaw), MathF.Cos(yaw));
                    // 방향 없이 구르면 바라보는 채로 뒤로 물러난다.
                    if (go > 0) hero.Yaw = yaw;
                    Begin(ref hero, HeroAct.Roll);
                    Spend(ref hero, RollCost);
                    happened?.Invoke(HeroEvent.Roll);
                    return true;
                case HeroKeys.Light:
                    Begin(ref hero, before == HeroAct.Light1 ? HeroAct.Light2 : before == HeroAct.Light2 ? HeroAct.Light3 : HeroAct.Light1);
                    Spend(ref hero, Lights[hero.Act - HeroAct.Light1].cost);
                    Aim(ref hero, input, 1f / BossMoves.Step);
                    happened?.Invoke(HeroEvent.Swing);
                    return true;
                case HeroKeys.Heavy:
                    Begin(ref hero, HeroAct.Heavy);
                    Spend(ref hero, HeavyCost);
                    Aim(ref hero, input, 1f / BossMoves.Step);
                    return true;
                default:
                    if (hero.Flasks == 0)
                    {
                        hero.Queued = HeroKeys.None;
                        happened?.Invoke(HeroEvent.Tired);
                        return false;
                    }
                    Begin(ref hero, HeroAct.Drink);
                    happened?.Invoke(HeroEvent.Drink);
                    return true;
            }
        }

        /// <summary>다른 행동으로 바꾼다. 미리 눌러 둔 것은 지운다.</summary>
        public static void Begin(ref HeroState hero, HeroAct act)
        {
            bool isIdle = act == HeroAct.Free;
            hero.Act = act;
            hero.ActTick = 0;
            hero.Charge = 0;
            hero.IsReleased = false;
            if (!isIdle) hero.Queued = HeroKeys.None;
        }

        private static void Spend(ref HeroState hero, float cost)
        {
            hero.Stamina = MathF.Max(0f, hero.Stamina - cost);
            hero.Breath = BreathTicks;
        }

        private static void Breathe(ref HeroState hero, bool isRunning, Action<HeroEvent> happened)
        {
            if (isRunning)
            {
                hero.Stamina = MathF.Max(0f, hero.Stamina - RunCost * BossMoves.Step);
                hero.Breath = hero.Stamina <= 0f ? 45f : 8f;
                if (hero.Stamina <= 0f) happened?.Invoke(HeroEvent.Tired);
            }
            else if (hero.Breath > 0f) hero.Breath--;
            else if (hero.Act is HeroAct.Free or HeroAct.Drink or HeroAct.Revive or HeroAct.Stagger or HeroAct.Knocked || hero.Act != HeroAct.Heavy && hero.ActTick > 20)
                hero.Stamina = MathF.Min(MaxStamina, hero.Stamina + Recover * BossMoves.Step);
        }

        private static void Slide(ref HeroState hero, ref float x, ref float z)
        {
            float left = MathF.Max(0f, 1f - hero.ActTick / 20f);
            x = hero.PushX * left;
            z = hero.PushZ * left;
        }

        private static void Aim(ref HeroState hero, HeroInput input, float rate)
        {
            if (input.Aim > 0) hero.Yaw = Turn(hero.Yaw, HeroInput.Unpack(input.Aim), rate * BossMoves.Step * MathF.PI);
        }

        private static void KeepInside(ref HeroState hero, float bossX, float bossZ)
        {
            if (hero.Act == HeroAct.Held) return;
            float dx = hero.X - bossX, dz = hero.Z - bossZ, away = MathF.Sqrt(dx * dx + dz * dz);
            const float Gap = BossMoves.BossRadius + BossMoves.PlayerRadius;
            // 구르는 동안에는 보스의 다리 사이로 빠져나갈 수 있다.
            if (hero.Act is not (HeroAct.Roll or HeroAct.Downed) && away < Gap)
            {
                if (away < 0.001f) (dx, dz, away) = (0f, 1f, 1f);
                float out_ = MathF.Min(Gap - away, 6f * BossMoves.Step);
                hero.X += dx / away * out_;
                hero.Z += dz / away * out_;
            }
            Clamp(ref hero);
        }

        /// <summary>싸움터 밖으로 나가지 않게 한다.</summary>
        public static void Clamp(ref HeroState hero)
        {
            float far = MathF.Sqrt(hero.X * hero.X + hero.Z * hero.Z), edge = BossMoves.Arena - BossMoves.PlayerRadius;
            if (far <= edge) return;
            hero.X *= edge / far;
            hero.Z *= edge / far;
        }

        public static float Turn(float from, float to, float most)
        {
            float gap = Wrap(to - from);
            return Wrap(from + Math.Clamp(gap, -most, most));
        }

        public static float Wrap(float angle) => angle - BossMoves.Tau * MathF.Round(angle / BossMoves.Tau);
    }
}
