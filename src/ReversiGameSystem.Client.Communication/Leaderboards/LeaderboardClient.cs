using System;
using System.ServiceModel;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Infrastructure;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Leaderboards;

internal sealed class LeaderboardClient
{
    private LeaderboardEntry[] _entries = Array.Empty<LeaderboardEntry>();
    private readonly ILogger<LeaderboardClient> _logger;
    private readonly Func<Proxy.LeaderboardServiceClient> _createClient;

    internal LeaderboardClient(ILogger<LeaderboardClient> logger)
        : this(logger, ServerConnectionFactory.CreateLeaderboardClient)
    {
    }

    internal LeaderboardClient(
        ILogger<LeaderboardClient> logger,
        Func<Proxy.LeaderboardServiceClient> createClient)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _createClient = createClient ?? throw new ArgumentNullException(nameof(createClient));
    }

    internal bool HasExcludedMatches { get; private set; }

    internal LeaderboardEntry[] ReadLeaderboard()
    {
        return (LeaderboardEntry[])_entries.Clone();
    }

    internal async Task<LeaderboardStatus> LoadLeaderboard(int maximumEntries)
    {
        Proxy.LeaderboardResult result;
        try
        {
            result = await SendLeaderboardOperation(
                client => client.GetLeaderboardAsync(maximumEntries));
        }
        catch (FaultException<Proxy.LeaderboardFault> fault)
            when (fault.Detail.Reason == Proxy.LeaderboardFailure.InvalidMaximumEntries)
        {
            return LeaderboardStatus.InvalidMaximumEntries;
        }
        catch (CommunicationException exception) when (RemoteCall.IsConnectionFailure(exception))
        {
            return LeaderboardStatus.ServiceUnavailable;
        }
        catch (TimeoutException)
        {
            return LeaderboardStatus.ServiceUnavailable;
        }
        Proxy.LeaderboardEntry[] remoteEntries = result.Entries;
        LeaderboardEntry[] entries = new LeaderboardEntry[remoteEntries.Length];
        for (int index = 0; index < remoteEntries.Length; index++)
        {
            Proxy.LeaderboardEntry remoteEntry = remoteEntries[index];
            entries[index] = new LeaderboardEntry(
                new PlayerAccount(remoteEntry.Account.AccountId,
                    remoteEntry.Account.Username, remoteEntry.HasProfileImage),
                remoteEntry.Position,
                remoteEntry.Wins);
        }

        _entries = entries;
        HasExcludedMatches = result.HasExcludedMatches;
        return LeaderboardStatus.Success;
    }

    private Task<TResult> SendLeaderboardOperation<TResult>(
        Func<Proxy.LeaderboardServiceClient, Task<TResult>> operation)
    {
        Proxy.LeaderboardServiceClient client = _createClient();
        return RemoteCall.SendServiceCall(client, () => operation(client), _logger);
    }
}
