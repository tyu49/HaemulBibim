using System;

namespace HaemulBibim.Tyu.MiniGame.NightSlap
{
    public enum NightSlapPhase
    {
        Idle = 0,
        LightsOn = 1,
        LightsOff = 2,
        Deathmatch = 3,
        Ended = 4
    }

    [Serializable]
    public struct NightSlapConfig
    {
        public int MaxLightTurns;
        public float LightsOnDuration;
        public float LightsOffDuration;
        public int MaxAttacksPerLightsOffTurn;
        public float DeathmatchAttackCooldown;
    }

    public readonly struct NightSlapTickResult
    {
        public readonly bool PhaseChanged;
        public readonly NightSlapPhase CurrentPhase;
        public readonly int CurrentTurn;

        public NightSlapTickResult(bool phaseChanged, NightSlapPhase currentPhase, int currentTurn)
        {
            PhaseChanged = phaseChanged;
            CurrentPhase = currentPhase;
            CurrentTurn = currentTurn;
        }
    }
}
