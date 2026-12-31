using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.Domain.Matches;
using ReversiGameSystem.Server.Persistence.Model;
using MatchParticipant = ReversiGameSystem.Server.Persistence.Model.MatchParticipant;

namespace ReversiGameSystem.Server.Persistence.Matches;

internal static class StoredMatchValidator
{
    private const int ParticipantCount = 2;
    private const string RegisteredType = "REGISTERED";
    private const string WinResult = "WIN";
    private const string LossResult = "LOSS";
    private const string DrawResult = "DRAW";

    private static readonly object ValidationFailureMarker = new object();

    internal static (int[] Board, MatchMove[] Moves) ValidateAndReconstruct(GameMatch match)
    {
        if (match.statusCode is MatchDatabase.WaitingStatusCode
            or MatchDatabase.CancelledStatusCode)
        {
            return (ReversiEngine.CreateInitialBoard(), Array.Empty<MatchMove>());
        }
        ValidateParticipants(match);
        Require(IsNotBefore(match.startedAtUtc, match.createdAtUtc),
            match, StoredMatchFailureReason.InvalidDates);
        (int[] Board, MatchMove[] Moves) replay = Reconstruct(match);
        ValidateConclusion(match, replay.Board);
        return replay;
    }

    private static void ValidateParticipants(GameMatch match)
    {
        MatchParticipant[] players = match.MatchParticipant1.OrderBy(player => player.seatNumber)
            .ToArray();
        Require(players.Length == ParticipantCount
            && players[0].seatNumber == ReversiEngine.Black
            && players[1].seatNumber == ReversiEngine.White,
            match, StoredMatchFailureReason.InvalidParticipants);
        Require(players.All(player => player.participantTypeCode == RegisteredType
            ? player.accountId.HasValue && player.accountId > 0
            : player.participantTypeCode is MatchDatabase.GuestParticipantTypeCode
                or MatchDatabase.SystemParticipantTypeCode && !player.accountId.HasValue),
            match, StoredMatchFailureReason.InvalidParticipants);
        Require(players.Count(player => player.isCreator) == 1
            && players[0].isCreator,
            match, StoredMatchFailureReason.InvalidParticipants);
    }

    private static (int[] Board, MatchMove[] Moves) Reconstruct(GameMatch match)
    {
        int[] board = ReversiEngine.CreateInitialBoard();
        List<MatchMove> moves = new List<MatchMove>();
        int expectedSeat = ReversiEngine.Black;
        DateTime previousAt = match.startedAtUtc!.Value;
        foreach (GameMove movement in match.GameMove.OrderBy(move => move.moveNumber))
        {
            Require(movement.moveNumber == moves.Count + 1,
                match, StoredMatchFailureReason.NonConsecutiveMoveNumber);
            ValidateMove(match, movement, board, expectedSeat);
            Require(IsNotBefore(movement.playedAtUtc, previousAt)
                && (!match.endedAtUtc.HasValue
                    || IsNotBefore(match.endedAtUtc, movement.playedAtUtc)),
                match, StoredMatchFailureReason.InvalidDates);
            int[] flipped = ReversiEngine.ApplyMove(board,
                movement.rowIndex, movement.columnIndex, movement.seatNumber);
            moves.Add(new MatchMove
            {
                MoveNumber = movement.moveNumber,
                SeatNumber = movement.seatNumber,
                Row = movement.rowIndex,
                Column = movement.columnIndex,
                PlayedAtUtc = DateTime.SpecifyKind(movement.playedAtUtc, DateTimeKind.Utc),
                FlippedPieceCount = flipped.Length,
                Origin = MatchDatabase.MoveOrigin(movement.moveSourceCode)
            });
            expectedSeat = ParticipantCount + 1 - movement.seatNumber;
            previousAt = movement.playedAtUtc;
        }
        return (board, moves.ToArray());
    }

    private static void ValidateMove(GameMatch match, GameMove movement,
        int[] board, int expectedSeat)
    {
        bool correctTurn = movement.seatNumber == expectedSeat
            || !ReversiEngine.HasValidMoves(board, expectedSeat);
        Require(correctTurn, match, StoredMatchFailureReason.InvalidTurn);
        Require(ReversiEngine.IsLegalMove(board,
            movement.rowIndex, movement.columnIndex, movement.seatNumber),
            match, StoredMatchFailureReason.IllegalMove);
        MatchParticipant player = match.MatchParticipant1.Single(
            participant => participant.seatNumber == movement.seatNumber);
        bool system = player.participantTypeCode == MatchDatabase.SystemParticipantTypeCode;
        Require(system ? movement.moveSourceCode == "SYSTEM"
            : movement.moveSourceCode is "MANUAL" or "TIMEOUT_AUTOMATIC",
            match, StoredMatchFailureReason.InvalidMoveSource);
    }

    private static void ValidateConclusion(GameMatch match, int[] board)
    {
        if (!MatchDatabase.IsConcludedStatusCode(match.statusCode))
        {
            return;
        }
        Require(IsNotBefore(match.endedAtUtc, match.startedAtUtc)
            && !match.currentTurnSeatNumber.HasValue && !match.turnStartedAtUtc.HasValue,
            match, StoredMatchFailureReason.InvalidConclusion);
        if (match.statusCode == MatchDatabase.InconclusiveStatusCode)
        {
            Require(match.endReasonCode == MatchEndReasons.ConnectionLost
                && !match.countsTowardStatistics
                && match.MatchParticipant1.All(player => player.resultCode == null
                    && !player.finalPieceCount.HasValue),
                match, StoredMatchFailureReason.InvalidConclusion);
            return;
        }
        ValidateFinishedMatch(match, board);
        Require(!match.countsTowardStatistics
            || match.MatchParticipant1.All(player => player.participantTypeCode == RegisteredType),
            match, StoredMatchFailureReason.InvalidStatisticsEligibility);
    }

    private static void ValidateFinishedMatch(GameMatch match, int[] board)
    {
        int blackCount = board.Count(cell => cell == ReversiEngine.Black);
        int whiteCount = board.Count(cell => cell == ReversiEngine.White);
        Require(match.MatchParticipant1.All(player => player.finalPieceCount
            == (player.seatNumber == ReversiEngine.Black ? blackCount : whiteCount)),
            match, StoredMatchFailureReason.InvalidPieceCounts);
        switch (match.endReasonCode)
        {
            case MatchEndReasons.BoardFull:
                Require(!board.Contains(ReversiEngine.Empty),
                    match, StoredMatchFailureReason.InvalidConclusion);
                ValidateScoredResult(match, blackCount, whiteCount);
                break;
            case MatchEndReasons.NoLegalMoves:
                Require(board.Contains(ReversiEngine.Empty)
                    && !ReversiEngine.HasValidMoves(board, ReversiEngine.Black)
                    && !ReversiEngine.HasValidMoves(board, ReversiEngine.White),
                    match, StoredMatchFailureReason.InvalidConclusion);
                ValidateScoredResult(match, blackCount, whiteCount);
                break;
            case MatchEndReasons.Abandonment:
                ValidateForfeitResult(match, board);
                break;
            case MatchEndReasons.Inactivity:
                ValidateForfeitResult(match, board);
                ValidateInactivity(match);
                break;
            default:
                throw CreateFailure(match, StoredMatchFailureReason.InvalidConclusion);
        }
    }

    private static void ValidateScoredResult(GameMatch match, int blackCount, int whiteCount)
    {
        foreach (MatchParticipant player in match.MatchParticipant1)
        {
            int ownCount = player.seatNumber == ReversiEngine.Black ? blackCount : whiteCount;
            int opponentCount = player.seatNumber == ReversiEngine.Black ? whiteCount : blackCount;
            string expectedResult = ownCount.CompareTo(opponentCount) switch
            {
                0 => DrawResult,
                > 0 => WinResult,
                _ => LossResult
            };
            Require(player.resultCode == expectedResult,
                match, StoredMatchFailureReason.InvalidResults);
        }
    }

    private static void ValidateForfeitResult(GameMatch match, int[] board)
    {
        Require(ReversiEngine.HasValidMoves(board, ReversiEngine.Black)
            || ReversiEngine.HasValidMoves(board, ReversiEngine.White),
            match, StoredMatchFailureReason.InvalidConclusion);
        Require(match.MatchParticipant1.Count(player => player.resultCode == WinResult) == 1
            && match.MatchParticipant1.Count(player => player.resultCode == LossResult) == 1,
            match, StoredMatchFailureReason.InvalidResults);
    }

    private static void ValidateInactivity(GameMatch match)
    {
        MatchParticipant loser = match.MatchParticipant1.Single(
            player => player.resultCode == LossResult);
        Require(loser.consecutiveTimeoutCount == GameplayMatchRules.MaximumConsecutiveTimeouts,
            match, StoredMatchFailureReason.InvalidInactivity);
        GameMove[] lastTurns = match.GameMove.Where(move => move.seatNumber == loser.seatNumber)
            .OrderByDescending(move => move.moveNumber)
            .TakeWhile(move => move.moveSourceCode == "TIMEOUT_AUTOMATIC").ToArray();
        Require(lastTurns.Length == GameplayMatchRules.MaximumConsecutiveTimeouts - 1,
            match, StoredMatchFailureReason.InvalidInactivity);
    }

    private static bool IsNotBefore(DateTime? timestamp, DateTime? previous)
    {
        return timestamp.HasValue && previous.HasValue
            && DatabaseMilliseconds(timestamp.Value) >= DatabaseMilliseconds(previous.Value);
    }

    private static long DatabaseMilliseconds(DateTime timestamp)
    {
        return (timestamp.Ticks + TimeSpan.TicksPerMillisecond / 2)
            / TimeSpan.TicksPerMillisecond;
    }

    private static void Require(bool condition, GameMatch match, StoredMatchFailureReason reason)
    {
        if (!condition)
        {
            throw CreateFailure(match, reason);
        }
    }

    internal static bool IsValidationFailure(InvalidDataException failure)
    {
        return failure.Data.Contains(ValidationFailureMarker);
    }

    private static InvalidDataException CreateFailure(
        GameMatch match, StoredMatchFailureReason reason)
    {
        InvalidDataException failure = new InvalidDataException(
            "Stored match data is inconsistent.");
        failure.Data[ValidationFailureMarker] = true;
        FailureContext.SetDiagnosticValueIfWritable(
            failure, FailureContext.MatchIdKey, match.matchId);
        FailureContext.SetDiagnosticValueIfWritable(
            failure, FailureContext.MatchDataFailureKey, reason);
        return failure;
    }
}
