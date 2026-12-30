using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.NightSlap
{
    public sealed class NightSlapMatchRules
    {
        public const int MinPlayers = 2;
        public const int MaxPlayers = 4;
        public const int InvalidSlotId = -1;

        private readonly NightSlapConfig config;
        private readonly Dictionary<int, int> attacksUsedThisTurn = new Dictionary<int, int>();
        private readonly Dictionary<int, float> nextAttackTime = new Dictionary<int, float>();
        private readonly List<int> knockedOutOrder = new List<int>();
        private readonly HashSet<int> knockedOutSet = new HashSet<int>();

        private float elapsedMatchTime;
        private int totalPlayers;

        public NightSlapPhase Phase { get; private set; } = NightSlapPhase.Idle;
        public int CurrentTurn { get; private set; }
        public float PhaseRemainingTime { get; private set; }
        public int AliveCount => Mathf.Max(0, totalPlayers - knockedOutSet.Count);
        public bool CanActNow => Phase == NightSlapPhase.LightsOff || Phase == NightSlapPhase.Deathmatch;
        public bool IsLightOn => Phase == NightSlapPhase.LightsOn || Phase == NightSlapPhase.Deathmatch || Phase == NightSlapPhase.Idle;

        public NightSlapMatchRules(NightSlapConfig config)
        {
            this.config = config;
        }

        public void StartMatch(int playerCount = MinPlayers)
        {
            totalPlayers = Mathf.Clamp(playerCount, MinPlayers, MaxPlayers);
            attacksUsedThisTurn.Clear();
            nextAttackTime.Clear();
            knockedOutOrder.Clear();
            knockedOutSet.Clear();
            elapsedMatchTime = 0f;
            CurrentTurn = 1;
            Phase = NightSlapPhase.LightsOn;
            PhaseRemainingTime = Mathf.Max(0.1f, config.LightsOnDuration);
        }

        public NightSlapTickResult Tick(float deltaTime)
        {
            if (Phase == NightSlapPhase.Idle || Phase == NightSlapPhase.Ended)
                return new NightSlapTickResult(false, Phase, CurrentTurn);

            elapsedMatchTime += deltaTime;

            if (Phase == NightSlapPhase.Deathmatch)
                return new NightSlapTickResult(false, Phase, CurrentTurn);

            PhaseRemainingTime -= deltaTime;
            if (PhaseRemainingTime > 0f)
                return new NightSlapTickResult(false, Phase, CurrentTurn);

            if (Phase == NightSlapPhase.LightsOn)
            {
                Phase = NightSlapPhase.LightsOff;
                PhaseRemainingTime = Mathf.Max(0.1f, config.LightsOffDuration);
                attacksUsedThisTurn.Clear();
                return new NightSlapTickResult(true, Phase, CurrentTurn);
            }

            if (Phase == NightSlapPhase.LightsOff)
            {
                if (CurrentTurn >= Mathf.Max(1, config.MaxLightTurns))
                {
                    Phase = NightSlapPhase.Deathmatch;
                    PhaseRemainingTime = 0f;
                    attacksUsedThisTurn.Clear();
                    return new NightSlapTickResult(true, Phase, CurrentTurn);
                }

                CurrentTurn++;
                Phase = NightSlapPhase.LightsOn;
                PhaseRemainingTime = Mathf.Max(0.1f, config.LightsOnDuration);
                attacksUsedThisTurn.Clear();
                return new NightSlapTickResult(true, Phase, CurrentTurn);
            }

            return new NightSlapTickResult(false, Phase, CurrentTurn);
        }

        public bool TryConsumeAttack(int slotId)
        {
            if (!CanActNow || knockedOutSet.Contains(slotId))
                return false;

            if (Phase == NightSlapPhase.LightsOff)
            {
                int maxAttacks = Mathf.Max(1, config.MaxAttacksPerLightsOffTurn);
                attacksUsedThisTurn.TryGetValue(slotId, out int used);
                if (used >= maxAttacks)
                    return false;

                attacksUsedThisTurn[slotId] = used + 1;
                return true;
            }

            if (Phase == NightSlapPhase.Deathmatch)
            {
                if (nextAttackTime.TryGetValue(slotId, out float allowedAt) && elapsedMatchTime < allowedAt)
                    return false;

                nextAttackTime[slotId] = elapsedMatchTime + Mathf.Max(0.1f, config.DeathmatchAttackCooldown);
                return true;
            }

            return false;
        }

        public bool IsKnockedOut(int slotId) => knockedOutSet.Contains(slotId);

        public bool RecordKnockOut(int slotId)
        {
            if (slotId < 0 || slotId >= totalPlayers || knockedOutSet.Contains(slotId))
                return false;

            knockedOutSet.Add(slotId);
            knockedOutOrder.Add(slotId);
            return true;
        }

        public int[] BuildRanks()
        {
            int[] ranks = new int[totalPlayers];
            int rank = 1;

            for (int i = 0; i < totalPlayers; i++)
            {
                if (!knockedOutSet.Contains(i))
                    ranks[i] = rank;
            }

            int survivors = totalPlayers - knockedOutSet.Count;
            rank = survivors + 1;

            for (int i = knockedOutOrder.Count - 1; i >= 0; i--)
            {
                ranks[knockedOutOrder[i]] = rank;
                rank++;
            }

            return ranks;
        }

        public void ForceEnd()
        {
            Phase = NightSlapPhase.Ended;
            PhaseRemainingTime = 0f;
        }
    }
}
