using System;
using System.Collections.Generic;
using System.Linq;

namespace ReversiGameSystem.Server.Application.Leaderboards;

public sealed class LeaderboardApplicationService
{
    public const int MaximumAllowedEntries = 100;

    private readonly ILeaderboardRepository _leaderboardRepository;

    public LeaderboardApplicationService(ILeaderboardRepository leaderboardRepository)
    {
        _leaderboardRepository = leaderboardRepository
            ?? throw new ArgumentNullException(nameof(leaderboardRepository));
    }

    public LeaderboardResult GetLeaderboard(int maximumEntries)
    {
        if (maximumEntries < 1 || maximumEntries > MaximumAllowedEntries)
        {
            return new LeaderboardResult(LeaderboardStatus.InvalidMaximumEntries);
        }

        LeaderboardPlayersResult result = _leaderboardRepository.GetLeaderboardPlayers();
        List<LeaderboardPlayer> rankedPlayers = result.Players
            .OrderByDescending(player => player.Wins)
            .ThenByDescending(CalculateWinRate)
            .ThenBy(player => player.Username, StringComparer.OrdinalIgnoreCase)
            .Take(maximumEntries)
            .ToList();

        return new LeaderboardResult(CreateEntries(rankedPlayers), result.HasExcludedMatches);
    }

    private static IReadOnlyList<LeaderboardEntry> CreateEntries(
        IReadOnlyList<LeaderboardPlayer> players)
    {
        List<LeaderboardEntry> entries = new List<LeaderboardEntry>();
        for (int index = 0; index < players.Count; index++)
        {
            LeaderboardPlayer player = players[index];
            entries.Add(new LeaderboardEntry(
                index + 1,
                player.AccountId,
                player.Username,
                player.ProfileImageUri,
                player.MatchesPlayed,
                player.Wins,
                CalculateWinRate(player)));
        }

        return entries;
    }

    private static double CalculateWinRate(LeaderboardPlayer player)
    {
        double winRate = 0d;
        if (player.MatchesPlayed > 0)
        {
            winRate = (double)player.Wins / player.MatchesPlayed;
        }

        return winRate;
    }
}
