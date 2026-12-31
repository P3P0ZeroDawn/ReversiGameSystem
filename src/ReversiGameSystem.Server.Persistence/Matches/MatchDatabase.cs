using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.Domain.Matches;
using ReversiGameSystem.Server.Persistence.Model;
using ApplicationMatchParticipant = ReversiGameSystem.Server.Application.Matches.MatchParticipant;
using PersistentMatchParticipant = ReversiGameSystem.Server.Persistence.Model.MatchParticipant;

namespace ReversiGameSystem.Server.Persistence.Matches;

internal static class MatchDatabase
{
    private const string ManualMoveSourceCode = "MANUAL";
    internal const string SystemParticipantTypeCode = "SYSTEM";
    internal const string GuestParticipantTypeCode = "GUEST";
    private const string SystemMoveSourceCode = "SYSTEM";
    private const string TimeoutMoveSourceCode = "TIMEOUT_AUTOMATIC";
    internal const string WaitingStatusCode = "WAITING";
    internal const string InProgressStatusCode = "IN_PROGRESS";
    internal const string FinishedStatusCode = "FINISHED";
    internal const string CancelledStatusCode = "CANCELLED";
    internal const string InconclusiveStatusCode = "INCONCLUSIVE";
    private const string WinnerResultCode = "WIN";
    private const string LossResultCode = "LOSS";

    internal const string LobbyLockResource = "lobby";
    private const int LockTimeoutMilliseconds = 10000;
    private const int LockUnavailableErrorNumber = 51000;
    private const int LockUnavailableErrorState = 1;
    private const string LockResourcePrefix = "Reversi:";

    internal static string MatchLockResource(long matchId)
    {
        return "match:" + matchId.ToString();
    }

    internal static void AcquireTransactionLock(
        ReversiGameSystemEntities context,
        string resource)
    {
        context.Database.ExecuteSqlCommand(
            "DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource=@resource, "
            + "@LockMode='Exclusive', @LockOwner='Transaction', "
            + "@LockTimeout=@lockTimeout; IF @result < 0 "
            + "THROW @errorNumber, 'Match operation lock unavailable.', @errorState;",
            new SqlParameter("@resource", LockResourcePrefix + resource),
            new SqlParameter("@lockTimeout", LockTimeoutMilliseconds),
            new SqlParameter("@errorNumber", LockUnavailableErrorNumber),
            new SqlParameter("@errorState", LockUnavailableErrorState));
    }

    internal static Match Map(GameMatch match)
    {
        Match mapped = new Match
        {
            Id = match.matchId,
            Code = match.statusCode == WaitingStatusCode ? match.matchCode : null,
            State = MapMatchState(match.statusCode),
            TurnDurationSeconds = match.turnDurationSeconds,
            CountsTowardStatistics = match.countsTowardStatistics,
            StartedAtUtc = SpecifyUtc(match.startedAtUtc),
            Participants = MapParticipants(match),
            EndReason = match.endReasonCode,
            EndedAtUtc = SpecifyUtc(match.endedAtUtc)
        };

        if (match.currentTurnSeatNumber.HasValue)
        {
            mapped.CurrentTurnSeatNumber = match.currentTurnSeatNumber.Value;
        }

        if (match.turnStartedAtUtc.HasValue)
        {
            mapped.TurnStartedAtUtc = DateTime.SpecifyKind(
                match.turnStartedAtUtc.Value,
                DateTimeKind.Utc);
        }

        MapParticipantsOutcome(mapped, match);
        ApplyReplayMoves(mapped, match);
        if (IsConcludedState(mapped.State) && mapped.EndReason is
            MatchEndReasons.Abandonment or MatchEndReasons.Inactivity
            or MatchEndReasons.ConnectionLost)
        {
            mapped.MatchStateVersion++;
        }
        return mapped;
    }

    internal static string MoveSourceCode(string origin)
    {
        string sourceCode = ManualMoveSourceCode;
        if (string.Equals(origin, MoveOrigins.Timeout, StringComparison.OrdinalIgnoreCase))
        {
            sourceCode = TimeoutMoveSourceCode;
        }
        else if (string.Equals(origin, MoveOrigins.System, StringComparison.OrdinalIgnoreCase))
        {
            sourceCode = SystemMoveSourceCode;
        }

        return sourceCode;
    }

    internal static string MoveOrigin(string sourceCode)
    {
        string origin = MoveOrigins.Player;
        if (string.Equals(sourceCode, TimeoutMoveSourceCode, StringComparison.OrdinalIgnoreCase))
        {
            origin = MoveOrigins.Timeout;
        }
        else if (string.Equals(
            sourceCode,
            SystemMoveSourceCode,
            StringComparison.OrdinalIgnoreCase))
        {
            origin = MoveOrigins.System;
        }

        return origin;
    }

    internal static bool IsConcludedState(string? state)
    {
        return string.Equals(state, MatchStates.Finished, StringComparison.Ordinal)
            || string.Equals(state, MatchStates.Inconclusive, StringComparison.Ordinal);
    }

    internal static bool IsConcludedStatusCode(string? statusCode)
    {
        return string.Equals(statusCode, FinishedStatusCode, StringComparison.Ordinal)
            || string.Equals(statusCode, InconclusiveStatusCode, StringComparison.Ordinal);
    }

    internal static string MapStatusCode(string state)
    {
        switch (state)
        {
            case MatchStates.Waiting:
                return WaitingStatusCode;
            case MatchStates.InProgress:
                return InProgressStatusCode;
            case MatchStates.Cancelled:
                return CancelledStatusCode;
            case MatchStates.Inconclusive:
                return InconclusiveStatusCode;
            default:
                return FinishedStatusCode;
        }
    }

    private static string MapMatchState(string statusCode)
    {
        switch (statusCode)
        {
            case WaitingStatusCode:
                return MatchStates.Waiting;
            case InProgressStatusCode:
                return MatchStates.InProgress;
            case CancelledStatusCode:
                return MatchStates.Cancelled;
            case InconclusiveStatusCode:
                return MatchStates.Inconclusive;
            default:
                return MatchStates.Finished;
        }
    }

    private static DateTime? SpecifyUtc(DateTime? timestamp)
    {
        return timestamp.HasValue
            ? DateTime.SpecifyKind(timestamp.Value, DateTimeKind.Utc)
            : (DateTime?)null;
    }

    private static ApplicationMatchParticipant[] MapParticipants(GameMatch match)
    {
        return match.MatchParticipant1
            .OrderBy(player => player.seatNumber)
            .Select(player => new ApplicationMatchParticipant
            {
                SeatNumber = player.seatNumber,
                AccountId = player.accountId ?? 0,
                IsSystem = player.participantTypeCode == SystemParticipantTypeCode,
                IsGuest = player.participantTypeCode == GuestParticipantTypeCode,
                DisplayName = player.displayNameSnapshot,
                ConsecutiveTimeoutCount = player.consecutiveTimeoutCount
            })
            .ToArray();
    }

    private static void MapParticipantsOutcome(Match mapped, GameMatch match)
    {
        PersistentMatchParticipant? winner = match.MatchParticipant1
            .FirstOrDefault(player => player.resultCode == WinnerResultCode);
        if (winner != null)
        {
            mapped.WinnerSeatNumber = winner.seatNumber;
        }

        if (string.Equals(match.endReasonCode, MatchEndReasons.Abandonment,
            StringComparison.Ordinal))
        {
            PersistentMatchParticipant? abandoner = match.MatchParticipant1
                .FirstOrDefault(player => player.resultCode == LossResultCode);
            if (abandoner != null)
            {
                mapped.AbandoningSeatNumber = abandoner.seatNumber;
            }
        }
    }

    private static void ApplyReplayMoves(Match mapped, GameMatch match)
    {
        (int[] Board, MatchMove[] Moves) replay =
            StoredMatchValidator.ValidateAndReconstruct(match);
        mapped.Board = replay.Board;
        mapped.Moves = replay.Moves.ToList();
        mapped.MatchStateVersion = replay.Moves.Length;
        mapped.LastMove = replay.Moves.LastOrDefault();
    }

    internal static (Model.MatchParticipant[] Participants, bool HasExcludedMatches)
        LoadStatisticalParticipants(ReversiGameSystemEntities context,
            Action<InvalidDataException>? reportExclusion, long? accountId = null)
    {
        GameMatch[] matches = context.GameMatch.AsNoTracking()
            .Include(match => match.MatchParticipant1)
            .Include(match => match.GameMove)
            .Where(match => match.countsTowardStatistics
                && (match.statusCode == FinishedStatusCode
                    || match.statusCode == InconclusiveStatusCode)
                && (!accountId.HasValue || match.MatchParticipant1.Any(
                    player => player.accountId == accountId.Value)))
            .ToArray();
        (Match[] Matches, bool HasExcludedMatches) valid =
            MapValidMatches(matches, reportExclusion);
        HashSet<long> validIds = new HashSet<long>(valid.Matches.Select(match => match.Id));
        Model.MatchParticipant[] participants = matches
            .Where(match => validIds.Contains(match.matchId))
            .SelectMany(match => match.MatchParticipant1).ToArray();
        return (participants, valid.HasExcludedMatches);
    }

    internal static (Match[] Matches, bool HasExcludedMatches) MapValidMatches(
        IEnumerable<GameMatch> matches, Action<InvalidDataException>? reportExclusion)
    {
        List<Match> validMatches = new List<Match>();
        bool hasExcludedMatches = false;
        foreach (GameMatch match in matches)
        {
            try
            {
                validMatches.Add(Map(match));
            }
            catch (InvalidDataException failure)
                when (StoredMatchValidator.IsValidationFailure(failure))
            {
                hasExcludedMatches = true;
                reportExclusion?.Invoke(failure);
            }
        }
        return (validMatches.ToArray(), hasExcludedMatches);
    }
}
