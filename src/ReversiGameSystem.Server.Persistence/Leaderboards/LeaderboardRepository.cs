using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ReversiGameSystem.Server.Application.Leaderboards;
using ReversiGameSystem.Server.Persistence.Matches;
using ReversiGameSystem.Server.Persistence.Model;

namespace ReversiGameSystem.Server.Persistence.Leaderboards;

public sealed class LeaderboardRepository : ILeaderboardRepository
{
    private const string ActiveAccountStatusCode = "ACTIVE";
    private const string WinResultCode = "WIN";

    private readonly Action<InvalidDataException>? _reportExclusion;

    public LeaderboardRepository(Action<InvalidDataException>? reportExclusion = null)
    {
        _reportExclusion = reportExclusion;
    }

    public LeaderboardPlayersResult GetLeaderboardPlayers()
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        List<LeaderboardAccount> accounts = LoadActiveAccounts(context);
        (Model.MatchParticipant[] Participants, bool HasExcludedMatches) valid =
            MatchDatabase.LoadStatisticalParticipants(context, _reportExclusion);
        List<PlayerResultCount> resultCounts = LoadMatchResultCounts(valid.Participants);
        return new LeaderboardPlayersResult(
            CreatePlayers(accounts, resultCounts), valid.HasExcludedMatches);
    }

    private static List<LeaderboardAccount> LoadActiveAccounts(
        ReversiGameSystemEntities context)
    {
        return context.Account
            .AsNoTracking()
            .Where(account => account.statusCode == ActiveAccountStatusCode)
            .Select(account => new LeaderboardAccount
            {
                AccountId = account.accountId,
                Username = account.username,
                ProfileImageUri = account.profileImageUri
            })
            .ToList();
    }

    private static List<PlayerResultCount> LoadMatchResultCounts(
        IEnumerable<Model.MatchParticipant> participants)
    {
        return participants
            .Where(participant => participant.accountId.HasValue)
            .GroupBy(participant => new
            {
                AccountId = participant.accountId ?? 0L,
                participant.resultCode
            })
            .Select(group => new PlayerResultCount
            {
                AccountId = group.Key.AccountId,
                ResultCode = group.Key.resultCode,
                Count = group.Count()
            })
            .ToList();
    }

    private static IReadOnlyList<LeaderboardPlayer> CreatePlayers(
        IEnumerable<LeaderboardAccount> accounts,
        IReadOnlyCollection<PlayerResultCount> resultCounts)
    {
        return accounts
            .Select(account => CreatePlayer(account, resultCounts))
            .ToList();
    }

    private static LeaderboardPlayer CreatePlayer(
        LeaderboardAccount account,
        IEnumerable<PlayerResultCount> resultCounts)
    {
        List<PlayerResultCount> accountCounts = resultCounts
            .Where(item => item.AccountId == account.AccountId)
            .ToList();
        int matchesPlayed = accountCounts.Sum(item => item.Count);
        int wins = accountCounts
            .Where(item => item.ResultCode == WinResultCode)
            .Sum(item => item.Count);

        return new LeaderboardPlayer(
            account.AccountId,
            account.Username,
            account.ProfileImageUri,
            matchesPlayed,
            wins);
    }

    private sealed class LeaderboardAccount
    {
        public long AccountId { get; set; }

        public string Username { get; set; } = string.Empty;

        public string? ProfileImageUri { get; set; }
    }

    private sealed class PlayerResultCount
    {
        public long AccountId { get; set; }

        public string ResultCode { get; set; } = string.Empty;

        public int Count { get; set; }
    }
}
