using System;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    public enum BombPassPhase
    {
        Idle,
        Countdown,
        Playing,
        RoundInterval,
        Finished
    }

    public enum BombPassDeathEffectType
    {
        HeadPop = 0,
        RocketLaunch = 1,
        DrillSink = 2,
        BurnGif = 3,
        SplitScreenDuel = 4
    }

    public enum BombPassDeathAudioCue
    {
        HeadPopExplode,
        RocketChargeStart,
        RocketLaunch,
        RocketFireworkExplode,
        DrillSpinStart,
        DrillHop,
        DrillSink,
        BurnGifAppear,
        BurnDissolveStart,
        SplitZoomIn,
        SplitSweatSplash,
        SplitThumbTrigger,
        SplitBodyCrack,
        SplitCartoonExplode,
        DeathSequenceEnded
    }

    [Serializable]
    public struct BombPassConfig
    {
        public float CountdownDuration;
        public float BombDuration;
        public float RoundIntervalDuration;
        public float PassCooldown;

        public static BombPassConfig CreateDefault()
        {
            return new BombPassConfig
            {
                CountdownDuration = 3f,
                BombDuration = 10f,
                RoundIntervalDuration = 1.5f,
                PassCooldown = 0.4f
            };
        }
    }

    /// <summary>말이 움직이는 방식. 다른 컴퓨터에도 이 값으로 보낸다.</summary>
    public enum BombPassGait : byte { Idle, Walk, Run, Tired }

    public readonly struct BombPassRankingEntry
    {
        public int ParticipantId { get; }
        public string DisplayName { get; }
        public int Rank { get; }
        public int EliminatedRound { get; }
        public bool IsWinner => Rank == 1;

        public BombPassRankingEntry(int participantId, string displayName, int rank, int eliminatedRound)
        {
            ParticipantId = participantId;
            DisplayName = displayName;
            Rank = rank;
            EliminatedRound = eliminatedRound;
        }
    }

    public struct BombPassTickResult
    {
        public bool PhaseChanged;
        public bool HasElimination;
        public int EliminatedParticipantId;
        public int EliminatedRank;
        public bool BombHolderChanged;
        public int CurrentBombHolderId;
        public bool MatchFinished;
    }
}
