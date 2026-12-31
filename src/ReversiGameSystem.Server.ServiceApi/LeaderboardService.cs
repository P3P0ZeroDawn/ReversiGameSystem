using System;
using System.Collections.Generic;
using System.Linq;
using System.ServiceModel;
using ReversiGameSystem.Server.Application.Leaderboards;
using ReversiGameSystem.Server.Contracts.Common;
using ReversiGameSystem.Server.Contracts.Faults;
using ReversiGameSystem.Server.Contracts.Services;
using ApplicationEntry = ReversiGameSystem.Server.Application.Leaderboards.LeaderboardEntry;
using ContractEntry = ReversiGameSystem.Server.Contracts.Leaderboards.LeaderboardEntry;
using ContractResult = ReversiGameSystem.Server.Contracts.Leaderboards.LeaderboardResult;

namespace ReversiGameSystem.Server.ServiceApi;

/// <summary>Exposes server-calculated global standings to registered users and guests.</summary>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.Single,
    ConcurrencyMode = ConcurrencyMode.Multiple, UseSynchronizationContext = false)]
public sealed class LeaderboardService : ILeaderboardService
{
    private readonly LeaderboardApplicationService _applicationService;

    /// <summary>Initializes the leaderboard boundary.</summary>
    /// <param name="applicationService">The leaderboard application service.</param>
    /// <exception cref="ArgumentNullException">A required dependency is absent.</exception>
    public LeaderboardService(LeaderboardApplicationService applicationService)
    {
        _applicationService = applicationService
            ?? throw new ArgumentNullException(nameof(applicationService));
    }

    /// <summary>
    /// Returns the top global leaderboard entries up to the requested limit.
    /// </summary>
    /// <param name="maximumEntries">The maximum number of leaderboard entries to return.</param>
    /// <returns>The ordered entries and an indicator of excluded inconsistent matches.</returns>
    /// <exception cref="FaultException{LeaderboardFault}">
    /// A declared leaderboard rejection occurred.
    /// </exception>
    /// <exception cref="FaultException{ServiceFault}">
    /// A controlled technical failure prevented the server from completing the operation.
    /// </exception>
    public ContractResult GetLeaderboard(int maximumEntries)
    {
        LeaderboardResult result = _applicationService.GetLeaderboard(maximumEntries);
        ThrowFaultIfFailed(result.Status);

        IReadOnlyList<ApplicationEntry> entries = result.Entries
            ?? throw new InvalidOperationException(
                "A successful leaderboard result must contain entries.");

        return new ContractResult
        {
            Entries = entries.Select(MapEntry).ToArray(),
            HasExcludedMatches = result.HasExcludedMatches
        };
    }

    private static void ThrowFaultIfFailed(LeaderboardStatus status)
    {
        if (status == LeaderboardStatus.Success)
        {
            return;
        }

        if (status == LeaderboardStatus.InvalidMaximumEntries)
        {
            throw new FaultException<LeaderboardFault>(new LeaderboardFault
            {
                Reason = LeaderboardFailure.InvalidMaximumEntries
            }, "The leaderboard request was rejected.");
        }

        throw new ArgumentOutOfRangeException(
            nameof(status),
            status,
            "Unsupported leaderboard status.");
    }

    private static ContractEntry MapEntry(ApplicationEntry entry)
    {
        return new ContractEntry
        {
            Position = entry.Position,
            Account = new AccountReference
            {
                AccountId = entry.AccountId,
                Username = entry.Username
            },
            HasProfileImage = !string.IsNullOrWhiteSpace(entry.ProfileImageUri),
            MatchesPlayed = entry.MatchesPlayed,
            Wins = entry.Wins,
            WinRate = entry.WinRate
        };
    }
}
