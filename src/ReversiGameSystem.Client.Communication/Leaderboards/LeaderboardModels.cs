using System;
using ReversiGameSystem.Friendships;

namespace ReversiGameSystem.Leaderboards;

internal enum LeaderboardStatus
{
    Success,
    Inactive,
    Busy,
    InvalidMaximumEntries,
    ServiceUnavailable
}

internal sealed class LeaderboardEntry
{
    internal LeaderboardEntry(PlayerAccount account, int position, int wins)
    {
        Account = account ?? throw new ArgumentNullException(nameof(account));
        Position = position;
        Wins = wins;
    }

    internal PlayerAccount Account { get; }

    internal int Position { get; }

    internal int Wins { get; }
}
