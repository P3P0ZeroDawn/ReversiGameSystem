using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Data.Entity;
using System.Data.Entity.Core;
using System.Data.SqlClient;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.Domain.Matches;
using ReversiGameSystem.Server.Persistence.Model;
using ApplicationMatchParticipant = ReversiGameSystem.Server.Application.Matches.MatchParticipant;
using PersistentMatchParticipant = ReversiGameSystem.Server.Persistence.Model.MatchParticipant;

namespace ReversiGameSystem.Server.Persistence.Matches;

public sealed class MatchRepository : IMatchRepository, IGameplayRepository
{
    private const string SystemDisplayName = "System";
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const string ActiveAccountStatusCode = "ACTIVE";
    private const string RegisteredParticipantType = "REGISTERED";
    private const string WhitePieceColorCode = "WHITE";
    private const string BlackPieceColorCode = "BLACK";
    private const string AcceptedFriendshipStatusCode = "ACCEPTED";
    private const int CreatorSeatNumber = 1;
    private const int WaitingParticipantCount = 1;
    private const byte OpponentSeatNumber = 2;
    private const int MatchCodeLength = 6;

    private const string SynchronizationFailureMessage =
        "Match {MatchId} could not be persisted. Its state remains pending for retry.";
    private readonly ILogger<MatchRepository> _logger;

    public MatchRepository(ILogger<MatchRepository> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public MatchResult<Match> StartSystemMatch(MatchPlayer player, long matchId, DateTime now)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        using DbContextTransaction transaction =
            context.Database.BeginTransaction(IsolationLevel.Serializable);
        MatchDatabase.AcquireTransactionLock(context, MatchDatabase.LobbyLockResource);
        if (!IsPlayerActive(context, player))
        {
            return new MatchResult<Match>(MatchStatus.InactiveAccount);
        }

        GameMatch? match = context.GameMatch.Include(candidate => candidate.MatchParticipant1)
            .SingleOrDefault(candidate => candidate.matchId == matchId);
        if (match == null)
        {
            return new MatchResult<Match>(MatchStatus.MatchNotFound);
        }
        if (!match.MatchParticipant1.Any(participant =>
            IsParticipant(player, matchId, participant) && participant.isCreator))
        {
            return new MatchResult<Match>(MatchStatus.Unauthorized);
        }
        if (match.statusCode != MatchDatabase.WaitingStatusCode
            || match.MatchParticipant1.Count != WaitingParticipantCount)
        {
            return new MatchResult<Match>(MatchStatus.MatchNotWaiting);
        }

        match.MatchParticipant1.Add(new PersistentMatchParticipant
        {
            seatNumber = OpponentSeatNumber,
            participantTypeCode = MatchDatabase.SystemParticipantTypeCode,
            displayNameSnapshot = SystemDisplayName,
            pieceColorCode = WhitePieceColorCode,
            joinedAtUtc = now
        });
        match.statusCode = MatchDatabase.InProgressStatusCode;
        match.countsTowardStatistics = false;
        match.startedAtUtc = now;
        match.currentTurnSeatNumber = CreatorSeatNumber;
        match.turnStartedAtUtc = now;
        context.SaveChanges();
        Match started = MatchDatabase.Map(match);
        transaction.Commit();
        return new MatchResult<Match>(started);
    }

    public MatchStatus EvaluateLobbyAccess(long accountId)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        if (!IsActiveAccount(context, accountId))
        {
            return MatchStatus.InactiveAccount;
        }

        return MatchStatus.Success;
    }

    public static int CancelInterruptedMatches()
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        using DbContextTransaction transaction =
            context.Database.BeginTransaction(IsolationLevel.Serializable);
        MatchDatabase.AcquireTransactionLock(context, MatchDatabase.LobbyLockResource);
        int cancelled = context.Database.ExecuteSqlCommand(
            "UPDATE dbo.GameMatch SET statusCode = @cancelled, endedAtUtc = SYSUTCDATETIME(), "
            + "endReasonCode = NULL, currentTurnSeatNumber = NULL, turnStartedAtUtc = NULL, "
            + "countsTowardStatistics = 0 WHERE statusCode IN (@waiting, @inProgress);",
            new SqlParameter("@cancelled", MatchDatabase.CancelledStatusCode),
            new SqlParameter("@waiting", MatchDatabase.WaitingStatusCode),
            new SqlParameter("@inProgress", MatchDatabase.InProgressStatusCode));
        transaction.Commit();
        return cancelled;
    }

    public MatchResult<Match> CreateMatch(
        MatchPlayer player,
        MatchSettings settings,
        DateTime now)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        using DbContextTransaction transaction =
            context.Database.BeginTransaction(IsolationLevel.Serializable);
        MatchDatabase.AcquireTransactionLock(context, MatchDatabase.LobbyLockResource);
        if (!IsPlayerActive(context, player))
        {
            return new MatchResult<Match>(MatchStatus.InactiveAccount);
        }

        string code;
        do
        {
            code = GenerateMatchCode();
        }
        while (context.GameMatch.Any(match => match.matchCode == code));
        GameMatch match = new GameMatch
        {
            matchCode = code,
            statusCode = MatchDatabase.WaitingStatusCode,
            turnDurationSeconds = (short)settings.TurnDurationSeconds,
            countsTowardStatistics = settings.CountsTowardStatistics && !player.IsGuest,
            createdAtUtc = now
        };
        match.MatchParticipant1.Add(CreateParticipant(player, 1, now));
        context.GameMatch.Add(match);
        context.SaveChanges();
        Match result = MatchDatabase.Map(match);
        transaction.Commit();
        return new MatchResult<Match>(result);
    }

    public MatchResult<MatchInvitationPreparation> PreparePrivateInvitation(
        AuthenticatedSession player,
        long friendAccountId,
        MatchSettings settings,
        DateTime now)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        using DbContextTransaction transaction =
            context.Database.BeginTransaction(IsolationLevel.Serializable);
        MatchDatabase.AcquireTransactionLock(context, MatchDatabase.LobbyLockResource);
        if (!IsActiveAccount(context, player.AccountId))
        {
            return new MatchResult<MatchInvitationPreparation>(MatchStatus.InactiveAccount);
        }

        Account? friend = context.Account.SingleOrDefault(
            candidate => candidate.accountId == friendAccountId);
        if (friend == null || friend.statusCode != ActiveAccountStatusCode)
        {
            return new MatchResult<MatchInvitationPreparation>(
                MatchStatus.FriendAccountUnavailable);
        }

        long minId = Math.Min(player.AccountId, friendAccountId);
        long maxId = Math.Max(player.AccountId, friendAccountId);
        bool areFriends = context.Friendship.Any(candidate =>
            candidate.accountIdA == minId
            && candidate.accountIdB == maxId
            && candidate.statusCode == AcceptedFriendshipStatusCode
            && candidate.endedAtUtc == null);
        if (!areFriends)
        {
            return new MatchResult<MatchInvitationPreparation>(MatchStatus.FriendshipNotFound);
        }

        string code;
        do
        {
            code = GenerateMatchCode();
        }
        while (context.GameMatch.Any(match => match.matchCode == code));

        GameMatch match = new GameMatch
        {
            matchCode = code,
            statusCode = MatchDatabase.WaitingStatusCode,
            turnDurationSeconds = (short)settings.TurnDurationSeconds,
            countsTowardStatistics = settings.CountsTowardStatistics,
            createdAtUtc = now
        };
        match.MatchParticipant1.Add(CreateParticipant(new MatchPlayer(player), 1, now));
        context.GameMatch.Add(match);
        context.SaveChanges();

        context.Database.ExecuteSqlCommand(
            "UPDATE dbo.GameMatch SET isPrivate = 1, invitedAccountId = @friendAccountId "
            + "WHERE matchId = @matchId",
            new SqlParameter("@friendAccountId", friendAccountId),
            new SqlParameter("@matchId", match.matchId));

        Match result = MatchDatabase.Map(match);
        result.IsPrivate = true;
        transaction.Commit();
        MatchInvitationPreparation preparation = new MatchInvitationPreparation(
            result,
            friend.emailAddress);
        return new MatchResult<MatchInvitationPreparation>(preparation);
    }

    public MatchResult<Match> MarkInvitationDelivered(long accountId, long matchId, DateTime now)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        using DbContextTransaction transaction =
            context.Database.BeginTransaction(IsolationLevel.Serializable);
        MatchDatabase.AcquireTransactionLock(context, MatchDatabase.LobbyLockResource);
        if (!IsActiveAccount(context, accountId))
        {
            return new MatchResult<Match>(MatchStatus.InactiveAccount);
        }

        PersistentMatchParticipant? player = context.MatchParticipant.SingleOrDefault(candidate =>
            candidate.matchId == matchId && candidate.accountId == accountId
            && candidate.participantTypeCode == RegisteredParticipantType);
        if (player == null || !player.isCreator)
        {
            return new MatchResult<Match>(MatchStatus.Unauthorized);
        }

        GameMatch? match = context.GameMatch
            .Include(candidate => candidate.MatchParticipant1)
            .Include(candidate => candidate.GameMove)
            .SingleOrDefault(candidate => candidate.matchId == matchId);
        if (match == null)
        {
            return new MatchResult<Match>(MatchStatus.MatchNotFound);
        }

        if (match.statusCode != MatchDatabase.WaitingStatusCode)
        {
            return new MatchResult<Match>(MatchStatus.MatchNotWaiting);
        }

        MatchPrivacyRow? privacy = LoadMatchPrivacy(context, matchId);

        if (privacy == null || !privacy.IsPrivate || privacy.InvitedAccountId == null)
        {
            return new MatchResult<Match>(MatchStatus.MatchNotWaiting);
        }

        if (!IsActiveAccount(context, privacy.InvitedAccountId.Value))
        {
            return new MatchResult<Match>(MatchStatus.InactiveAccount);
        }

        context.Database.ExecuteSqlCommand(
            "UPDATE dbo.GameMatch SET invitationConfirmedAtUtc = @now "
            + "WHERE matchId = @matchId AND statusCode = 'WAITING'",
            new SqlParameter("@now", now),
            new SqlParameter("@matchId", matchId));

        Match result = MatchDatabase.Map(match);
        result.IsPrivate = true;
        transaction.Commit();
        return new MatchResult<Match>(result);
    }

    public MatchResult<Match[]> GetAvailableMatches(MatchPlayer player)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        if (!IsPlayerActive(context, player))
        {
            return new MatchResult<Match[]>(MatchStatus.InactiveAccount);
        }

        long[] publicMatchIds = context.Database.SqlQuery<long>(
            "SELECT matchId FROM dbo.GameMatch "
            + "WHERE isPrivate = 0 AND statusCode = 'WAITING'").ToArray();
        if (publicMatchIds.Length == 0)
        {
            return new MatchResult<Match[]>(Array.Empty<Match>());
        }

        Match[] matches = context.GameMatch
            .AsNoTracking()
            .Include(match => match.MatchParticipant1)
            .Where(match => publicMatchIds.Contains(match.matchId)
                && match.statusCode == MatchDatabase.WaitingStatusCode
                    && match.MatchParticipant1.Count == 1
                && match.MatchParticipant1.All(participant =>
                    participant.participantTypeCode == MatchDatabase.GuestParticipantTypeCode
                    || participant.Account.statusCode == ActiveAccountStatusCode)
                && (!player.AccountId.HasValue
                    || !match.MatchParticipant1.Any(participant =>
                        participant.accountId == player.AccountId)))
            .OrderBy(match => match.matchId).ToArray().Select(MatchDatabase.Map)
            .Where(match => !match.Participants.Any(participant =>
                player.IsParticipant(match.Id, participant))).ToArray();

        return new MatchResult<Match[]>(matches);
    }

    public MatchResult<Match> JoinMatch(MatchPlayer player, string code, DateTime now)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        using DbContextTransaction transaction =
            context.Database.BeginTransaction(IsolationLevel.Serializable);
        MatchDatabase.AcquireTransactionLock(context, MatchDatabase.LobbyLockResource);
        if (!IsPlayerActive(context, player))
        {
            return new MatchResult<Match>(MatchStatus.InactiveAccount);
        }

        GameMatch? match = context.GameMatch.Include(candidate => candidate.MatchParticipant1)
            .SingleOrDefault(candidate =>
                candidate.matchCode == code
                    && candidate.statusCode == MatchDatabase.WaitingStatusCode);
        if (match == null || match.MatchParticipant1.Count != WaitingParticipantCount)
        {
            return new MatchResult<Match>(MatchStatus.MatchCodeUnavailable);
        }

        MatchPrivacyRow? privacy = LoadMatchPrivacy(context, match.matchId);

        if (privacy != null && privacy.IsPrivate && privacy.InvitationConfirmedAtUtc == null)
        {
            return new MatchResult<Match>(MatchStatus.MatchCodeUnavailable);
        }

        if (match.MatchParticipant1.Any(participant =>
            IsParticipant(player, match.matchId, participant)))
        {
            return new MatchResult<Match>(MatchStatus.CannotJoinOwnMatch);
        }

        if (privacy != null && privacy.IsPrivate && privacy.InvitedAccountId != player.AccountId)
        {
            return new MatchResult<Match>(MatchStatus.Unauthorized);
        }

        PersistentMatchParticipant creator = match.MatchParticipant1.Single();
        if (creator.participantTypeCode == RegisteredParticipantType
            && (!creator.accountId.HasValue || !IsActiveAccount(context, creator.accountId.Value)))
        {
            return new MatchResult<Match>(MatchStatus.InactiveAccount);
        }

        match.MatchParticipant1.Add(CreateParticipant(player, 2, now));
        match.countsTowardStatistics =
            !player.IsGuest && creator.participantTypeCode == RegisteredParticipantType;
        match.statusCode = MatchDatabase.InProgressStatusCode;
        match.startedAtUtc = now;
        match.currentTurnSeatNumber = CreatorSeatNumber;
        match.turnStartedAtUtc = now;
        context.SaveChanges();
        Match result = MatchDatabase.Map(match);
        if (privacy != null && privacy.IsPrivate)
        {
            result.IsPrivate = true;
        }

        transaction.Commit();
        return new MatchResult<Match>(result);
    }

    public MatchResult<Match> LoadParticipantMatch(MatchPlayer player, long matchId)
    {
        return LoadMatch(player, matchId);
    }

    public MatchResult<Match> LoadMatch(long matchId)
    {
        return LoadMatch(null, matchId);
    }

    private static MatchResult<Match> LoadMatch(MatchPlayer? player, long matchId)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        if (player != null)
        {
            if (!IsPlayerActive(context, player))
            {
                return new MatchResult<Match>(MatchStatus.InactiveAccount);
            }
            if (FindPlayerParticipant(context, player, matchId) == null)
            {
                return new MatchResult<Match>(MatchStatus.Unauthorized);
            }
        }

        GameMatch? match = context.GameMatch
            .AsNoTracking()
            .Include(candidate => candidate.MatchParticipant1)
            .Include(candidate => candidate.GameMove)
            .SingleOrDefault(candidate => candidate.matchId == matchId);
        if (match == null)
        {
            return new MatchResult<Match>(MatchStatus.MatchNotFound);
        }

        return new MatchResult<Match>(MatchDatabase.Map(match));
    }

    public bool SynchronizeMatch(Match match)
    {
        if (match == null)
        {
            throw new ArgumentNullException(nameof(match));
        }

        bool synchronized;
        try
        {
            SynchronizeMatchState(match);
            synchronized = true;
        }
        catch (DbException exception)
        {
            _logger.LogWarning(exception, SynchronizationFailureMessage, match.Id);
            synchronized = false;
        }
        catch (EntityException exception)
        {
            _logger.LogWarning(exception, SynchronizationFailureMessage, match.Id);
            synchronized = false;
        }
        catch (TimeoutException exception)
        {
            _logger.LogWarning(exception, SynchronizationFailureMessage, match.Id);
            synchronized = false;
        }

        return synchronized;
    }

    private static void SynchronizeMatchState(Match match)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        using DbContextTransaction transaction =
            context.Database.BeginTransaction(IsolationLevel.Serializable);
        MatchDatabase.AcquireTransactionLock(context, MatchDatabase.MatchLockResource(match.Id));

        GameMatch? persistentMatch = context.GameMatch
            .Include(candidate => candidate.MatchParticipant1)
            .Include(candidate => candidate.GameMove)
            .SingleOrDefault(candidate => candidate.matchId == match.Id);
        if (persistentMatch == null)
        {
            throw new InvalidOperationException("The active match does not exist in persistence.");
        }

        int persistentVersion = persistentMatch.GameMove.Count == 0
            ? 0
            : persistentMatch.GameMove.Max(move => move.moveNumber);
        bool snapshotConcluded = MatchDatabase.IsConcludedState(match.State);
        bool persistenceConcluded = MatchDatabase.IsConcludedStatusCode(
            persistentMatch.statusCode);

        if (match.MatchStateVersion < persistentVersion
            || (persistenceConcluded && !snapshotConcluded))
        {
            transaction.Commit();
            return;
        }

        HashSet<int> persistentMoveNumbers = new HashSet<int>(
            persistentMatch.GameMove.Select(move => move.moveNumber));
        MatchMove[] missingMoves = match.Moves
            .Where(move => !persistentMoveNumbers.Contains(move.MoveNumber))
            .OrderBy(move => move.MoveNumber)
            .ToArray();
        for (int index = 0; index < missingMoves.Length; index++)
        {
            InsertMove(context, match.Id, missingMoves[index]);
        }

        if (snapshotConcluded)
        {
            ApplyConcludedState(context, match);
        }
        else if (string.Equals(match.State, MatchStates.InProgress, StringComparison.Ordinal))
        {
            ApplyActiveState(context, match);
        }
        else
        {
            throw new InvalidOperationException(
                "Only active or concluded matches can be synchronized.");
        }

        ApplyParticipantState(context, match);
        transaction.Commit();
    }

    private static void ApplyActiveState(ReversiGameSystemEntities context, Match match)
    {
        context.Database.ExecuteSqlCommand(
            "UPDATE dbo.GameMatch SET statusCode = @statusCode, "
            + "currentTurnSeatNumber = @currentTurnSeatNumber, "
            + "turnStartedAtUtc = @turnStartedAtUtc "
            + "WHERE matchId = @matchId",
            new SqlParameter("@statusCode", MatchDatabase.InProgressStatusCode),
            new SqlParameter("@currentTurnSeatNumber", SqlDbType.TinyInt)
            {
                Value = match.CurrentTurnSeatNumber.HasValue
                    ? (object)(byte)match.CurrentTurnSeatNumber.Value
                    : DBNull.Value
            },
            new SqlParameter("@turnStartedAtUtc", SqlDbType.DateTime2)
            {
                Value = match.TurnStartedAtUtc.HasValue
                    ? (object)match.TurnStartedAtUtc.Value
                    : DBNull.Value
            },
            new SqlParameter("@matchId", match.Id));
    }

    private static void ApplyConcludedState(ReversiGameSystemEntities context, Match match)
    {
        bool countsTowardStatistics = match.CountsTowardStatistics
            && string.Equals(match.State, MatchStates.Finished, StringComparison.Ordinal);
        context.Database.ExecuteSqlCommand(
            "UPDATE dbo.GameMatch SET statusCode = @statusCode, endReasonCode = @endReasonCode, "
            + "endedAtUtc = @endedAtUtc, countsTowardStatistics = @countsTowardStatistics, "
            + "currentTurnSeatNumber = NULL, turnStartedAtUtc = NULL "
            + "WHERE matchId = @matchId",
            new SqlParameter("@statusCode", MatchDatabase.MapStatusCode(match.State)),
            new SqlParameter("@endReasonCode", (object?)match.EndReason ?? DBNull.Value),
            new SqlParameter("@endedAtUtc", SqlDbType.DateTime2)
            {
                Value = match.EndedAtUtc.HasValue
                    ? (object)match.EndedAtUtc.Value
                    : DBNull.Value
            },
            new SqlParameter("@countsTowardStatistics", SqlDbType.Bit)
            {
                Value = countsTowardStatistics
            },
            new SqlParameter("@matchId", match.Id));
    }

    private static void ApplyParticipantState(
        ReversiGameSystemEntities context,
        Match match)
    {
        int blackPieceCount = match.Board.Count(cell => cell == ReversiEngine.Black);
        int whitePieceCount = match.Board.Count(cell => cell == ReversiEngine.White);

        for (int index = 0; index < match.Participants.Length; index++)
        {
            ApplicationMatchParticipant participant = match.Participants[index];

            if (string.Equals(match.State, MatchStates.Finished, StringComparison.Ordinal))
            {
                int finalPieceCount = participant.SeatNumber == 1
                    ? blackPieceCount
                    : whitePieceCount;
                string resultCode = DetermineParticipantResult(
                    participant.SeatNumber,
                    match.WinnerSeatNumber,
                    match.AbandoningSeatNumber);
                context.Database.ExecuteSqlCommand(
                    "UPDATE dbo.MatchParticipant SET consecutiveTimeoutCount = @timeoutCount, "
                    + "finalPieceCount = @finalPieceCount, resultCode = @resultCode "
                    + "WHERE matchId = @matchId AND seatNumber = @seatNumber",
                    CreateByteParameter("@timeoutCount", participant.ConsecutiveTimeoutCount),
                    CreateByteParameter("@finalPieceCount", finalPieceCount),
                    new SqlParameter("@resultCode", resultCode),
                    new SqlParameter("@matchId", match.Id),
                    CreateByteParameter("@seatNumber", participant.SeatNumber));
            }
            else
            {
                context.Database.ExecuteSqlCommand(
                    "UPDATE dbo.MatchParticipant SET consecutiveTimeoutCount = @timeoutCount "
                    + "WHERE matchId = @matchId AND seatNumber = @seatNumber",
                    CreateByteParameter("@timeoutCount", participant.ConsecutiveTimeoutCount),
                    new SqlParameter("@matchId", match.Id),
                    CreateByteParameter("@seatNumber", participant.SeatNumber));
            }
        }
    }

    private static SqlParameter CreateByteParameter(string name, int value)
    {
        return new SqlParameter(name, SqlDbType.TinyInt)
        {
            Value = (byte)value
        };
    }

    private static string DetermineParticipantResult(
        int seatNumber,
        int? winnerSeatNumber,
        int? abandoningSeatNumber)
    {
        string resultCode;
        if (abandoningSeatNumber == seatNumber)
        {
            resultCode = "LOSS";
        }
        else if (!winnerSeatNumber.HasValue)
        {
            resultCode = "DRAW";
        }
        else if (winnerSeatNumber == seatNumber)
        {
            resultCode = "WIN";
        }
        else
        {
            resultCode = "LOSS";
        }

        return resultCode;
    }

    public MatchResult<Match> ChangeTurnDuration(MatchPlayer player, long matchId, int seconds)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        using DbContextTransaction transaction =
            context.Database.BeginTransaction(IsolationLevel.Serializable);
        MatchDatabase.AcquireTransactionLock(context, MatchDatabase.LobbyLockResource);
        if (!IsPlayerActive(context, player))
        {
            return new MatchResult<Match>(MatchStatus.InactiveAccount);
        }

        PersistentMatchParticipant? creator = FindPlayerParticipant(context, player, matchId);
        if (creator == null || !creator.isCreator)
        {
            return new MatchResult<Match>(MatchStatus.Unauthorized);
        }

        GameMatch? match = context.GameMatch
            .Include(candidate => candidate.MatchParticipant1)
            .Include(candidate => candidate.GameMove)
            .SingleOrDefault(candidate => candidate.matchId == matchId);
        if (match == null)
        {
            return new MatchResult<Match>(MatchStatus.MatchNotFound);
        }

        if (match.statusCode != MatchDatabase.WaitingStatusCode)
        {
            return new MatchResult<Match>(MatchStatus.MatchNotWaiting);
        }

        match.turnDurationSeconds = (short)seconds;
        context.SaveChanges();
        Match result = MatchDatabase.Map(match);
        transaction.Commit();
        return new MatchResult<Match>(result);
    }

    public MatchStatus CancelMatch(MatchPlayer player, long matchId)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        using DbContextTransaction transaction =
            context.Database.BeginTransaction(IsolationLevel.Serializable);
        MatchDatabase.AcquireTransactionLock(context, MatchDatabase.LobbyLockResource);
        if (!IsPlayerActive(context, player))
        {
            return MatchStatus.InactiveAccount;
        }

        PersistentMatchParticipant? creator = FindPlayerParticipant(context, player, matchId);
        if (creator == null || !creator.isCreator)
        {
            return MatchStatus.Unauthorized;
        }

        GameMatch? match = context.GameMatch
            .Include(candidate => candidate.MatchParticipant1)
            .Include(candidate => candidate.GameMove)
            .SingleOrDefault(candidate => candidate.matchId == matchId);
        if (match == null)
        {
            return MatchStatus.MatchNotFound;
        }

        if (match.statusCode != MatchDatabase.WaitingStatusCode
            && match.statusCode != MatchDatabase.CancelledStatusCode)
        {
            return MatchStatus.MatchNotWaiting;
        }

        match.statusCode = MatchDatabase.CancelledStatusCode;
        context.SaveChanges();
        transaction.Commit();
        return MatchStatus.Success;
    }

    private static void InsertMove(
        ReversiGameSystemEntities context,
        long matchId,
        MatchMove move)
    {
        context.Database.ExecuteSqlCommand(
            "INSERT dbo.GameMove "
            + "(matchId, moveNumber, seatNumber, rowIndex, "
            + "columnIndex, moveSourceCode, playedAtUtc) "
            + "VALUES (@matchId, @moveNumber, @seatNumber, @rowIndex, @columnIndex, "
            + "@moveSourceCode, @playedAtUtc)",
            new SqlParameter("@matchId", matchId),
            new SqlParameter("@moveNumber", move.MoveNumber),
            new SqlParameter("@seatNumber", SqlDbType.TinyInt)
            {
                Value = (byte)move.SeatNumber
            },
            new SqlParameter("@rowIndex", SqlDbType.TinyInt)
            {
                Value = (byte)move.Row
            },
            new SqlParameter("@columnIndex", SqlDbType.TinyInt)
            {
                Value = (byte)move.Column
            },
            new SqlParameter("@moveSourceCode", MatchDatabase.MoveSourceCode(move.Origin)),
            new SqlParameter("@playedAtUtc", SqlDbType.DateTime2)
            {
                Value = move.PlayedAtUtc
            });
    }

    public MatchResult<Match[]> GetObservableMatches(long accountId)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        if (!IsActiveAccount(context, accountId))
        {
            return new MatchResult<Match[]>(MatchStatus.InactiveAccount);
        }

        GameMatch[] matches = context.GameMatch
            .AsNoTracking()
            .Include(candidate => candidate.MatchParticipant1)
            .Include(candidate => candidate.GameMove)
            .Where(candidate => candidate.statusCode == MatchDatabase.InProgressStatusCode)
            .OrderBy(candidate => candidate.matchId)
            .ToArray();
        Match[] snapshots = matches.Select(MatchDatabase.Map).ToArray();
        return new MatchResult<Match[]>(snapshots);
    }

    public MatchResult<Match[]> LoadMatchHistory(long accountId)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        if (!IsActiveAccount(context, accountId))
        {
            return new MatchResult<Match[]>(MatchStatus.InactiveAccount);
        }

        GameMatch[] matches = context.GameMatch
            .AsNoTracking()
            .Include(candidate => candidate.MatchParticipant1)
            .Include(candidate => candidate.GameMove)
            .Where(candidate => candidate.MatchParticipant1.Any(player =>
                player.accountId == accountId
                    && player.participantTypeCode == RegisteredParticipantType)
                && (candidate.statusCode == MatchDatabase.FinishedStatusCode
                    || candidate.statusCode == MatchDatabase.InconclusiveStatusCode))
            .OrderByDescending(candidate => candidate.createdAtUtc)
            .ToArray();

        List<Match> results = new List<Match>(matches.Length);
        for (int i = 0; i < matches.Length; i++)
        {
            results.Add(MatchDatabase.Map(matches[i]));
        }

        return new MatchResult<Match[]>(results.ToArray());
    }

    public MatchResult<Match> LoadMatchForObservation(long accountId, long matchId)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        if (accountId > 0 && !IsActiveAccount(context, accountId))
        {
            return new MatchResult<Match>(MatchStatus.InactiveAccount);
        }

        GameMatch? match = context.GameMatch
            .AsNoTracking()
            .Include(candidate => candidate.MatchParticipant1)
            .Include(candidate => candidate.GameMove)
            .SingleOrDefault(candidate => candidate.matchId == matchId);
        if (match == null)
        {
            return new MatchResult<Match>(MatchStatus.MatchNotFound);
        }

        if (match.statusCode != MatchDatabase.InProgressStatusCode)
        {
            return new MatchResult<Match>(MatchStatus.SpectatingUnavailable);
        }

        return new MatchResult<Match>(MatchDatabase.Map(match));
    }

    private static bool IsPlayerActive(ReversiGameSystemEntities context, MatchPlayer player)
    {
        return player.IsGuest
            || player.AccountId.HasValue && IsActiveAccount(context, player.AccountId.Value);
    }

    private static bool IsParticipant(MatchPlayer player, long matchId,
        PersistentMatchParticipant participant)
    {
        bool ownsSeat = player.AccountId.HasValue
            && participant.participantTypeCode == RegisteredParticipantType
            && participant.accountId == player.AccountId.Value;
        if (player.Guest != null)
        {
            ownsSeat = participant.participantTypeCode == MatchDatabase.GuestParticipantTypeCode
                && player.Guest.OwnsMatchSeat(matchId, participant.seatNumber);
        }
        return ownsSeat;
    }

    private static PersistentMatchParticipant? FindPlayerParticipant(
        ReversiGameSystemEntities context, MatchPlayer player, long matchId)
    {
        return context.MatchParticipant.Where(participant => participant.matchId == matchId)
            .ToArray().SingleOrDefault(participant => IsParticipant(player, matchId, participant));
    }

    private static bool IsActiveAccount(ReversiGameSystemEntities context, long accountId)
    {
        return context.Account.Any(account =>
            account.accountId == accountId && account.statusCode == ActiveAccountStatusCode);
    }

    private static MatchPrivacyRow? LoadMatchPrivacy(
        ReversiGameSystemEntities context,
        long matchId)
    {
        return context.Database.SqlQuery<MatchPrivacyRow>(
            "SELECT isPrivate AS IsPrivate, invitedAccountId AS InvitedAccountId, "
            + "invitationConfirmedAtUtc AS InvitationConfirmedAtUtc "
            + "FROM dbo.GameMatch WHERE matchId = @matchId",
            new SqlParameter("@matchId", matchId)).SingleOrDefault();
    }
    private static PersistentMatchParticipant CreateParticipant(
        MatchPlayer player,
        byte seat,
        DateTime now)
    {
        return new PersistentMatchParticipant
        {
            seatNumber = seat,
            accountId = player.AccountId,
            participantTypeCode =
                player.IsGuest ? MatchDatabase.GuestParticipantTypeCode : RegisteredParticipantType,
            displayNameSnapshot = player.DisplayName,
            pieceColorCode = seat == CreatorSeatNumber
                ? BlackPieceColorCode
                : WhitePieceColorCode,
            joinedAtUtc = now,
            isCreator = seat == CreatorSeatNumber
        };
    }

    private static string GenerateMatchCode()
    {
        byte[] random = new byte[MatchCodeLength];
        using (RandomNumberGenerator generator = RandomNumberGenerator.Create())
        {
            generator.GetBytes(random);
        }
        return new string(random.Select(value => Alphabet[value % Alphabet.Length]).ToArray());
    }

    [SuppressMessage(
        "Major Code Smell",
        "S1144:Unused private types or members should be removed",
        Justification = "Materialized by Entity Framework SqlQuery.")]
    private sealed class MatchPrivacyRow
    {
        public bool IsPrivate { get; set; }
        public long? InvitedAccountId { get; set; }
        public DateTime? InvitationConfirmedAtUtc { get; set; }
    }
}

