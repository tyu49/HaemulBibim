using System;
using System.Collections.Generic;

namespace HaemulBibim.TurnFlow
{
    /// <summary>
    /// Layer 1: Unity/NGO에 의존하지 않는 순수 C# 턴 규칙 엔진.
    /// 네트워크 없이도 단위 테스트가 가능하도록 설계되었습니다.
    /// </summary>
    public sealed class TurnRulesEngine
    {
        private readonly TurnConfig _config;
        private readonly List<TurnRulesPlayer> _players = new List<TurnRulesPlayer>();
        private readonly TileEffectType[] _boardTiles;
        private Random _rng;

        public TurnConfig Config => _config;
        public IReadOnlyList<TurnRulesPlayer> Players => _players;
        public int CurrentRound { get; private set; }
        public int CurrentTurnIndex { get; private set; }
        public bool IsInitialized => _players.Count > 0;

        public TurnRulesPlayer ActivePlayer =>
            (_players.Count > 0 && CurrentTurnIndex >= 0 && CurrentTurnIndex < _players.Count)
                ? _players[CurrentTurnIndex]
                : null;

        public TurnRulesEngine(TurnConfig config)
        {
            _config = config;
            if (_config.BoardSize < 8)
            {
                _config.BoardSize = 16;
            }

            _boardTiles = BuildDefaultBoard(_config.BoardSize);
            _rng = new Random();
            CurrentRound = 1;
            CurrentTurnIndex = 0;
        }

        private static TileEffectType[] BuildDefaultBoard(int size)
        {
            var tiles = new TileEffectType[size];
            for (int i = 0; i < size; i++)
            {
                if (i == 0)
                {
                    tiles[i] = TileEffectType.Normal; // 시작 칸
                }
                else if (i % 4 == 0)
                {
                    tiles[i] = TileEffectType.MiniGameHook; // 코너 이벤트/미니게임 포인트
                }
                else if (i % 5 == 2)
                {
                    tiles[i] = TileEffectType.BonusCoin;
                }
                else if (i % 6 == 3)
                {
                    tiles[i] = TileEffectType.Trap;
                }
                else if (i % 7 == 5)
                {
                    tiles[i] = TileEffectType.Boost;
                }
                else
                {
                    tiles[i] = TileEffectType.Normal;
                }
            }
            return tiles;
        }

        public TileEffectType GetTileEffect(int tileIndex)
        {
            int wrapped = ((tileIndex % _boardTiles.Length) + _boardTiles.Length) % _boardTiles.Length;
            return _boardTiles[wrapped];
        }

        public void InitializeMatch(IReadOnlyList<(ulong clientId, string displayName)> participants, int randomSeed, bool shuffleOrder = false)
        {
            _players.Clear();
            _rng = new Random(randomSeed);
            CurrentRound = 1;
            CurrentTurnIndex = 0;

            var ordered = new List<(ulong clientId, string displayName)>(participants);
            if (shuffleOrder && ordered.Count > 1)
            {
                for (int i = ordered.Count - 1; i > 0; i--)
                {
                    int j = _rng.Next(0, i + 1);
                    var tmp = ordered[i];
                    ordered[i] = ordered[j];
                    ordered[j] = tmp;
                }
            }

            for (int i = 0; i < ordered.Count; i++)
            {
                _players.Add(new TurnRulesPlayer(ordered[i].clientId, ordered[i].displayName, (byte)(i % 4)));
            }
        }

        public bool CanRoll(ulong clientId, TurnPhase phase)
        {
            if (phase != TurnPhase.WaitForRoll || ActivePlayer == null)
            {
                return false;
            }

            return ActivePlayer.ClientId == clientId && !ActivePlayer.HasRolledThisTurn;
        }

        public bool CanEndTurn(ulong clientId, TurnPhase phase)
        {
            if (phase != TurnPhase.WaitForEndTurn || ActivePlayer == null)
            {
                return false;
            }

            return ActivePlayer.ClientId == clientId;
        }

        public bool ExecuteRoll(ulong clientId, out TurnStepResult result)
        {
            result = default;
            var actor = ActivePlayer;
            if (actor == null || actor.ClientId != clientId || actor.HasRolledThisTurn)
            {
                return false;
            }

            actor.HasRolledThisTurn = true;

            int dice = _rng.Next(1, 7);
            int fromTile = actor.TileIndex;
            int rawTarget = fromTile + dice;
            int lapsAdded = rawTarget / _config.BoardSize;
            int toTile = rawTarget % _config.BoardSize;

            int scoreDelta = dice * 5;
            if (lapsAdded > 0)
            {
                actor.LapCount += lapsAdded;
                scoreDelta += lapsAdded * _config.LapBonusScore;
            }

            TileEffectType effect = GetTileEffect(toTile);
            string effectText = string.Empty;

            switch (effect)
            {
                case TileEffectType.BonusCoin:
                    scoreDelta += 30;
                    effectText = " [보너스 +30]";
                    break;
                case TileEffectType.Trap:
                    scoreDelta -= 15;
                    effectText = " [함정 -15]";
                    break;
                case TileEffectType.Boost:
                    int boostedRaw = toTile + 2;
                    if (boostedRaw >= _config.BoardSize)
                    {
                        lapsAdded += 1;
                        actor.LapCount += 1;
                        scoreDelta += _config.LapBonusScore;
                    }
                    toTile = boostedRaw % _config.BoardSize;
                    scoreDelta += 10;
                    effectText = " [부스트 +2칸]";
                    break;
                case TileEffectType.MiniGameHook:
                    scoreDelta += 20;
                    effectText = " [이벤트 칸 +20]";
                    break;
                default:
                    effectText = string.Empty;
                    break;
            }

            actor.TileIndex = toTile;
            actor.Score = Math.Max(0, actor.Score + scoreDelta);

            string lapText = lapsAdded > 0 ? $" (완주 +{lapsAdded * _config.LapBonusScore})" : string.Empty;
            bool reachedWin = _config.TargetScore > 0 && actor.Score >= _config.TargetScore;

            result = new TurnStepResult
            {
                ActorClientId = actor.ClientId,
                DiceValue = dice,
                FromTile = fromTile,
                ToTile = toTile,
                LapsAdded = lapsAdded,
                ScoreDelta = scoreDelta,
                NewScore = actor.Score,
                TileEffect = effect,
                ReachedTargetScore = reachedWin,
                SummaryText = $"{actor.DisplayName}: 주사위 {dice} -> {toTile}번 칸{lapText}{effectText} (총 {actor.Score}점)"
            };

            return true;
        }

        public void ApplyRoundBonusAll(out int bonusPerPlayer)
        {
            bonusPerPlayer = _config.RoundBonusScore;
            for (int i = 0; i < _players.Count; i++)
            {
                _players[i].Score += bonusPerPlayer;
            }
        }

        /// <summary>
        /// 현재 턴을 마치고 다음 플레이어 또는 라운드로 전진합니다.
        /// </summary>
        public void AdvanceTurn(out bool roundCompleted, out bool matchFinished, out ulong winnerClientId)
        {
            roundCompleted = false;
            matchFinished = false;
            winnerClientId = 0;

            if (_players.Count == 0)
            {
                matchFinished = true;
                return;
            }

            if (ActivePlayer != null)
            {
                ActivePlayer.HasRolledThisTurn = false;
            }

            CurrentTurnIndex++;
            if (CurrentTurnIndex >= _players.Count)
            {
                CurrentTurnIndex = 0;
                roundCompleted = true;

                if (CurrentRound >= _config.MaxRounds)
                {
                    matchFinished = true;
                    winnerClientId = GetLeaderClientId();
                    return;
                }

                CurrentRound++;
            }

            if (ActivePlayer != null)
            {
                ActivePlayer.HasRolledThisTurn = false;
            }
        }

        public ulong GetLeaderClientId()
        {
            if (_players.Count == 0)
            {
                return 0;
            }

            TurnRulesPlayer best = _players[0];
            for (int i = 1; i < _players.Count; i++)
            {
                if (_players[i].Score > best.Score ||
                    (_players[i].Score == best.Score && _players[i].LapCount > best.LapCount))
                {
                    best = _players[i];
                }
            }
            return best.ClientId;
        }

        public TurnRulesPlayer FindPlayer(ulong clientId)
        {
            for (int i = 0; i < _players.Count; i++)
            {
                if (_players[i].ClientId == clientId)
                {
                    return _players[i];
                }
            }
            return null;
        }
    }
}
