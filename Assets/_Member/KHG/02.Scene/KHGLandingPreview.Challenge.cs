using System;
using System.Collections.Generic;

public sealed partial class KHGLandingPreview
{
    public const int ChallengeWinnerReward = 30; // Wallet unit: 10,000 won.
    public const int ChallengeLoserPenalty = 5;

    sealed class ChallengeMatch
    {
        public ulong Challenger, Opponent;
        public ShopItem Ticket;
        public List<ShopItem> OriginalBag;
    }

    readonly Dictionary<string, ChallengeMatch> challengeMatches = new();

    // Future minigame integration: register on the server when a duel is ready to start.
    // Registration reserves the ticket; cancellation does not spend it.
    public bool TryRegisterChallenge(ulong challenger, ulong opponent, out string matchId)
    {
        matchId = null;
        if (!IsServer || !IsSpawned || !status || !status.IsSpawned || !CanUseItems(challenger) ||
            challenger == opponent || !IsChallengeParticipant(challenger) || !IsChallengeParticipant(opponent)) return false;
        foreach (var match in challengeMatches.Values)
            if (match.Challenger == challenger || match.Opponent == challenger ||
                match.Challenger == opponent || match.Opponent == opponent) return false;
        var bag = Bag(challenger);
        var ticket = bag.Find(item => item != null && item.Id == "12");
        if (ticket == null) return false;
        matchId = Guid.NewGuid().ToString("N");
        challengeMatches.Add(matchId, new ChallengeMatch {
            Challenger = challenger, Opponent = opponent, Ticket = ticket, OriginalBag = bag
        });
        return true;
    }

    // Server-side minigame completion calls this. Never accept a winner reported by a client RPC.
    // Winner always receives exactly 30; loser loses exactly 5. No lottery/multiplier effects.
    public bool TryResolveChallenge(string matchId, ulong winner)
    {
        if (!IsServer || !IsSpawned || !status || !status.IsSpawned || string.IsNullOrEmpty(matchId) ||
            !challengeMatches.TryGetValue(matchId, out var match) ||
            (winner != match.Challenger && winner != match.Opponent)) return false;
        ulong loser = winner == match.Challenger ? match.Opponent : match.Challenger;
        if (!IsChallengeParticipant(winner) || !IsChallengeParticipant(loser) ||
            !inventory.TryGetValue(match.Challenger, out var bag) ||
            !ReferenceEquals(bag, match.OriginalBag) || !bag.Contains(match.Ticket)) return false;

        // Remove before payout: duplicate completion calls cannot grant the reward twice.
        challengeMatches.Remove(matchId);
        bag.Remove(match.Ticket);
        status.AddMoney(winner, ChallengeWinnerReward);
        status.AddMoney(loser, -ChallengeLoserPenalty);
        ShowInformation(winner, "도전장", "1대1 미니게임에서 승리했습니다! 30만 원을 받았습니다.");
        ShowInformation(loser, "도전장", "1대1 미니게임에서 패배했습니다. 5만 원을 잃었습니다.");
        return true;
    }

    public bool TryCancelChallenge(string matchId)
    {
        return IsServer && !string.IsNullOrEmpty(matchId) && challengeMatches.Remove(matchId);
    }

    bool IsChallengeParticipant(ulong actor)
    {
        if (!NetworkManager.ConnectedClients.ContainsKey(actor) || LifeOf(actor).Bankrupt || LifeOf(actor).Finished) return false;
        foreach (var player in turns.Players)
            if (player.ClientId == actor) return turns.IsPlaying(player);
        return false;
    }

    void OnDisable()
    {
        // A stopped scene cannot leave a reserved ticket or old result behind.
        challengeMatches.Clear();
    }
}
