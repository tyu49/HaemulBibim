using System;

namespace HaemulBibim.TurnFlow
{
    /// <summary>
    /// 서버 주도 턴 진행 상태 머신(FSM) 단계
    /// </summary>
    public enum TurnPhase : byte
    {
        WaitingToStart = 0,
        TurnStart = 1,
        WaitForRoll = 2,
        ResolvingMove = 3,
        WaitForEndTurn = 4,
        RoundBonus = 5,
        GameOver = 6
    }

    /// <summary>
    /// 보드판 각 칸의 효과 유형
    /// </summary>
    public enum TileEffectType : byte
    {
        Normal = 0,
        BonusCoin = 1,
        Trap = 2,
        Boost = 3,
        MiniGameHook = 4
    }

    /// <summary>
    /// 게임 룰 기본 설정값 (순수 C# 설정 구조체)
    /// </summary>
    [Serializable]
    public struct TurnConfig
    {
        public int BoardSize;
        public int MaxRounds;
        public int TargetScore;
        public int LapBonusScore;
        public int RoundBonusScore;
        public float TurnStartBannerSeconds;
        public float RollTimeLimitSeconds;
        public float MoveAnimSafetyTimeoutSeconds;
        public float EndTurnTimeLimitSeconds;
        public float RoundBonusDisplaySeconds;

        public static TurnConfig CreateDefault()
        {
            return new TurnConfig
            {
                BoardSize = 16,
                MaxRounds = 5,
                TargetScore = 150,
                LapBonusScore = 25,
                RoundBonusScore = 10,
                TurnStartBannerSeconds = 1.1f,
                RollTimeLimitSeconds = 20f,
                MoveAnimSafetyTimeoutSeconds = 3.5f,
                EndTurnTimeLimitSeconds = 10f,
                RoundBonusDisplaySeconds = 1.8f
            };
        }
    }

    /// <summary>
    /// 주사위 굴림 및 이동 결과(서버 계산 후 전파용)
    /// </summary>
    public struct TurnStepResult
    {
        public ulong ActorClientId;
        public int DiceValue;
        public int FromTile;
        public int ToTile;
        public int LapsAdded;
        public int ScoreDelta;
        public int NewScore;
        public TileEffectType TileEffect;
        public bool ReachedTargetScore;
        public string SummaryText;
    }

    /// <summary>
    /// 순수 C# 규칙 엔진 내부 플레이어 데이터
    /// </summary>
    public sealed class TurnRulesPlayer
    {
        public ulong ClientId { get; }
        public string DisplayName { get; set; }
        public int TileIndex { get; set; }
        public int Score { get; set; }
        public int LapCount { get; set; }
        public byte ColorIndex { get; }
        public bool HasRolledThisTurn { get; set; }

        public TurnRulesPlayer(ulong clientId, string displayName, byte colorIndex)
        {
            ClientId = clientId;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? $"Player {clientId + 1}" : displayName;
            ColorIndex = colorIndex;
            TileIndex = 0;
            Score = 0;
            LapCount = 0;
            HasRolledThisTurn = false;
        }
    }
}
