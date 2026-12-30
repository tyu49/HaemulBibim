using System;
using System.Collections.Generic;

namespace HaemulBibim.SubwayBoss
{
    /// <summary>혼자 해 볼 때 함께 싸우는 동료. 사람처럼 조금 늦게 보고, 실력만큼만 제때 구른다.</summary>
    public sealed class FightBot
    {
        /// <summary>보고 반응하기까지 늦는 틱</summary>
        public const int Delay = 5;

        private readonly Random random;
        private readonly float skill;
        private readonly Dictionary<int, int> plans = new();
        private int serial = -1, swings, nextThink;
        private float side = 1f;
        private bool isGreedy;

        /// <summary>skill은 0~1. 공격 하나를 제때 피할 확률과 비슷하다.</summary>
        public FightBot(float skill, int seed)
        {
            this.skill = skill;
            random = new Random(seed);
        }

        public HeroInput Think(FightMatch match, int seat, in BossState boss)
        {
            HeroState me = match.Hero(seat);
            var input = new HeroInput { Seen = boss.Tick };
            if (!me.IsUp || boss.Move == BossMove.Rage) return input;
            float dx = boss.X - me.X, dz = boss.Z - me.Z, away = MathF.Sqrt(dx * dx + dz * dz), toBoss = MathF.Atan2(dx, dz);
            input.Aim = HeroInput.Pack(toBoss);
            if (boss.Serial != serial)
            {
                serial = boss.Serial;
                plans.Clear();
                side = random.Next(2) == 0 ? 1f : -1f;
                isGreedy = random.NextDouble() > 0.45 + skill * 0.4;
            }

            if (Dodge(match, me, boss, away, ref input, toBoss)) return input;

            int strikes = BossMoves.Of(boss.Move).Strikes.Length;
            bool isOpen = boss.Move is BossMove.Rest && boss.MoveTick < 25 || boss.Move is BossMove.Broken or BossMove.Rings or BossMove.Beat or BossMove.Notes or BossMove.Gather ||
                strikes > 0 && boss.MoveTick > BossMoves.Of(boss.Move).Strikes[strikes - 1].To * BossMoves.TicksPerSecond;
            // 쓰러진 동료부터 살린다. 보스가 나를 노리지 않을 때만 다가간다.
            for (int i = 0; i < match.Count; i++)
            {
                HeroState other = match.Hero(i);
                if (other.IsUp || boss.Target == seat && !isOpen) continue;
                float ox = other.X - me.X, oz = other.Z - me.Z;
                if (ox * ox + oz * oz < 1.4f * 1.4f) input.Keys |= HeroKeys.Revive;
                else
                {
                    input.Way = HeroInput.Pack(MathF.Atan2(ox, oz));
                    input.Keys |= HeroKeys.Run;
                }
                return input;
            }
            if (me.Health < 45f && me.Flasks > 0 && (isOpen || away > 6f) && me.Act == HeroAct.Free)
            {
                input.Keys |= HeroKeys.Drink;
                return input;
            }

            const float Near = BossMoves.BossRadius + 1.35f;
            if (away > Near)
            {
                bool isWaiting = !isOpen && !isGreedy && away < 5.2f || me.Stamina < 30f;
                input.Way = HeroInput.Pack(isWaiting ? toBoss + 1.6f * side : toBoss);
                if (away > 6f && me.Stamina > 60f) input.Keys |= HeroKeys.Run;
                return input;
            }
            if (match.Tick < nextThink) return input;
            if ((isOpen || isGreedy) && me.Stamina > 38f && me.Act != HeroAct.Heavy)
            {
                input.Keys |= boss.Move == BossMove.Broken && me.Act == HeroAct.Free ? HeroKeys.Heavy : HeroKeys.Light;
                nextThink = match.Tick + 9;
                if (++swings % 3 == 0) nextThink += 14 + (int)(random.NextDouble() * 20 * (1.4 - skill));
            }
            else if (!isOpen) input.Way = HeroInput.Pack(toBoss + MathF.PI * 0.75f * side);
            // 모으는 중이면 끝까지 모은다.
            if (me.Act == HeroAct.Heavy && !me.IsReleased && me.Charge < HeroRules.HeavyMax) input.Keys |= HeroKeys.Heavy;
            return input;
        }

        private bool Dodge(FightMatch match, in HeroState me, in BossState boss, float away, ref HeroInput input, float toBoss)
        {
            Strike[] strikes = BossMoves.Of(boss.Move).Strikes;
            for (int i = 0; i < strikes.Length; i++)
            {
                float left = strikes[i].From * BossMoves.TicksPerSecond - boss.MoveTick;
                if (left is < 0f or > 24f || away > 8.5f) continue;
                if (!plans.TryGetValue(i, out int plan)) plans[i] = plan = Plan();
                if (plan < 0 || left > plan) continue;
                plans[i] = -1;
                input.Way = HeroInput.Pack(toBoss + side * (strikes[i].Shape == StrikeShape.Line ? 1.4f : 0.5f));
                input.Keys |= HeroKeys.Roll;
                return true;
            }
            foreach (Shot shot in match.Shots)
            {
                int key = 1000 + shot.Id;
                if (plans.TryGetValue(key, out int done) && done < 0) continue;
                if (!plans.ContainsKey(key)) plans[key] = done = Plan();
                if (!shot.Touches(boss.Tick + Math.Max(2, plans[key]), me.X, me.Z)) continue;
                plans[key] = -1;
                float way = shot.IsRing ? MathF.Atan2(shot.X - me.X, shot.Z - me.Z) : shot.Yaw + 1.57f * side;
                input.Way = HeroInput.Pack(way);
                input.Keys |= HeroKeys.Roll;
                return true;
            }
            return false;
        }

        // 닿기 몇 틱 전에 구를지. 실수하면 너무 일찍 구르거나 아예 놓친다.
        private int Plan() => random.NextDouble() < skill ? random.Next(3, 9) : random.NextDouble() < 0.5 ? 24 : -1;
    }
}
