using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Persistence.Matches;
using ReversiGameSystem.Server.Persistence.Model;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests;

[TestClass]
public sealed class StoredMatchValidatorTests
{
    [TestMethod]
    [DataRow("WIN")]
    [DataRow("LOSS")]
    [DataRow("DRAW")]
    public void ValidateAndReconstruct_LegalFinishedMatch_AcceptsResult(string result)
    {
        GameMatch match = StoredMatchTestData.CreateFinished(result);

        int actualMoves = StoredMatchValidator.ValidateAndReconstruct(match).Moves.Length;

        Assert.AreEqual(match.GameMove.Count, actualMoves);
    }

    [TestMethod]
    [DataRow("Cause", StoredMatchFailureReason.InvalidConclusion)]
    [DataRow("EndDate", StoredMatchFailureReason.InvalidConclusion)]
    [DataRow("Occupied", StoredMatchFailureReason.IllegalMove)]
    [DataRow("Number", StoredMatchFailureReason.NonConsecutiveMoveNumber)]
    [DataRow("Winners", StoredMatchFailureReason.InvalidResults)]
    [DataRow("Count", StoredMatchFailureReason.InvalidPieceCounts)]
    public void ValidateAndReconstruct_CorruptedMatch_IdentifiesFailure(
        string corruption, StoredMatchFailureReason expectedReason)
    {
        GameMatch match = StoredMatchTestData.CreateFinished();
        Corrupt(match, corruption);

        InvalidDataException failure = Assert.Throws<InvalidDataException>(
            () => StoredMatchValidator.ValidateAndReconstruct(match));

        Assert.AreEqual(expectedReason, failure.Data[FailureContext.MatchDataFailureKey]);
    }

    [TestMethod]
    [DataRow("ABANDONMENT")]
    [DataRow("INACTIVITY")]
    [DataRow("CONNECTION_LOST")]
    public void ValidateAndReconstruct_InterruptedConclusion_AcceptsLegalPrefix(string reason)
    {
        GameMatch match = CreateInterrupted(reason);

        int actualMoves = StoredMatchValidator.ValidateAndReconstruct(match).Moves.Length;

        Assert.AreEqual(4, actualMoves);
    }

    [TestMethod]
    public void ValidateAndReconstruct_InconclusiveWithStatistics_RejectsConclusion()
    {
        GameMatch match = CreateInterrupted("CONNECTION_LOST");
        match.countsTowardStatistics = true;

        Assert.Throws<InvalidDataException>(
            () => StoredMatchValidator.ValidateAndReconstruct(match));
    }

    [TestMethod]
    public void ValidateAndReconstruct_InactivityWithoutTimeouts_RejectsConclusion()
    {
        GameMatch match = CreateInterrupted("INACTIVITY");
        foreach (GameMove move in match.GameMove)
        {
            move.moveSourceCode = "MANUAL";
        }

        Assert.Throws<InvalidDataException>(
            () => StoredMatchValidator.ValidateAndReconstruct(match));
    }

    private static void Corrupt(GameMatch match, string corruption)
    {
        switch (corruption)
        {
            case "Cause":
                match.endReasonCode = null!;
                break;
            case "EndDate":
                match.endedAtUtc = null;
                break;
            case "Occupied":
                GameMove first = match.GameMove.Single(move => move.moveNumber == 1);
                first.rowIndex = 3;
                first.columnIndex = 3;
                break;
            case "Number":
                match.GameMove.Single(move => move.moveNumber == 1).moveNumber = 1001;
                break;
            case "Winners":
                foreach (MatchParticipant player in match.MatchParticipant1)
                {
                    player.resultCode = "WIN";
                }
                break;
            case "Count":
                MatchParticipant participant = match.MatchParticipant1.First();
                participant.finalPieceCount = participant.finalPieceCount == 0 ? (byte)1 : (byte)0;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(corruption));
        }
    }

    private static GameMatch CreateInterrupted(string reason)
    {
        GameMatch match = StoredMatchTestData.CreateFinished();
        match.GameMove = match.GameMove.OrderBy(move => move.moveNumber).Take(4).ToArray();
        int[] board = ReversiGameSystem.Server.Domain.Matches.ReversiEngine.CreateInitialBoard();
        foreach (GameMove move in match.GameMove)
        {
            ReversiGameSystem.Server.Domain.Matches.ReversiEngine.ApplyMove(board, move.rowIndex,
                move.columnIndex, move.seatNumber);
            if (reason == "INACTIVITY" && move.seatNumber == 1)
            {
                move.moveSourceCode = "TIMEOUT_AUTOMATIC";
            }
        }
        match.endReasonCode = reason;
        match.endedAtUtc = match.GameMove.Max(move => move.playedAtUtc).AddSeconds(40);
        match.statusCode = reason == "CONNECTION_LOST" ? "INCONCLUSIVE" : "FINISHED";
        match.countsTowardStatistics = reason != "CONNECTION_LOST";
        foreach (MatchParticipant player in match.MatchParticipant1)
        {
            string result = player.seatNumber == 1 ? "LOSS" : "WIN";
            player.resultCode = reason == "CONNECTION_LOST" ? null! : result;
            player.finalPieceCount = reason == "CONNECTION_LOST" ? null
                : (byte?)board.Count(cell => cell == player.seatNumber);
            player.consecutiveTimeoutCount = (byte)(reason == "INACTIVITY"
                && player.seatNumber == 1 ? 3 : 0);
        }
        return match;
    }
}
