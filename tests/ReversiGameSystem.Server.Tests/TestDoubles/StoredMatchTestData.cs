using System;
using System.Collections.Generic;
using System.Linq;
using ReversiGameSystem.Server.Domain.Matches;
using ReversiGameSystem.Server.Persistence.Model;

namespace ReversiGameSystem.Server.Tests.TestDoubles;

internal static class StoredMatchTestData
{
    private const int MaximumAttempts = 1000;
    private const int SecondsPerMove = 1;

    internal static GameMatch CreateFinished(string firstResult = "WIN")
    {
        for (int attempt = 0; attempt < MaximumAttempts; attempt++)
        {
            GameMatch match = PlayMatch(attempt);
            if (match.MatchParticipant1.Single(player => player.seatNumber == 1).resultCode
                == firstResult)
            {
                return match;
            }
        }
        throw new InvalidOperationException("No matching deterministic test game was found.");
    }

    private static GameMatch PlayMatch(int seed)
    {
        Random random = new Random(seed);
        DateTime startedUtc = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        int[] board = ReversiEngine.CreateInitialBoard();
        GameMatch match = new GameMatch
        {
            matchCode = "VALIDSEED", statusCode = "FINISHED", countsTowardStatistics = true,
            turnDurationSeconds = 40, createdAtUtc = startedUtc, startedAtUtc = startedUtc
        };
        int seat = ReversiEngine.Black;
        while (ReversiEngine.HasValidMoves(board, ReversiEngine.Black)
            || ReversiEngine.HasValidMoves(board, ReversiEngine.White))
        {
            if (!ReversiEngine.HasValidMoves(board, seat))
            {
                seat = 3 - seat;
            }
            List<int> positions = Enumerable.Range(0, ReversiEngine.CellCount)
                .Where(position => ReversiEngine.IsLegalMove(board,
                    position / ReversiEngine.BoardSize, position % ReversiEngine.BoardSize, seat))
                .ToList();
            int selected = positions[random.Next(positions.Count)];
            ReversiEngine.ApplyMove(board, selected / ReversiEngine.BoardSize,
                selected % ReversiEngine.BoardSize, seat);
            int number = match.GameMove.Count + 1;
            match.GameMove.Add(new GameMove
            {
                moveNumber = number, seatNumber = (byte)seat,
                rowIndex = (byte)(selected / ReversiEngine.BoardSize),
                columnIndex = (byte)(selected % ReversiEngine.BoardSize), moveSourceCode = "MANUAL",
                playedAtUtc = startedUtc.AddSeconds(number * SecondsPerMove)
            });
            seat = 3 - seat;
        }
        match.endedAtUtc = startedUtc.AddSeconds(match.GameMove.Count * SecondsPerMove);
        match.endReasonCode = board.Contains(ReversiEngine.Empty) ? "NO_LEGAL_MOVES" : "BOARD_FULL";
        for (byte playerSeat = 1; playerSeat <= 2; playerSeat++)
        {
            int own = board.Count(cell => cell == playerSeat);
            int opponent = board.Count(cell => cell == 3 - playerSeat);
            match.MatchParticipant1.Add(new MatchParticipant
            {
                seatNumber = playerSeat, accountId = playerSeat, participantTypeCode = "REGISTERED",
                displayNameSnapshot = "TestPlayer" + playerSeat, isCreator = playerSeat == 1,
                joinedAtUtc = startedUtc, finalPieceCount = (byte)own,
                resultCode = own.CompareTo(opponent) switch
                {
                    0 => "DRAW",
                    > 0 => "WIN",
                    _ => "LOSS"
                }
            });
        }
        return match;
    }

    internal static void CompleteFixture(GameMatch target, string firstResult)
    {
        GameMatch completed = CreateFinished(firstResult);
        target.createdAtUtc = completed.createdAtUtc;
        target.startedAtUtc = completed.startedAtUtc;
        target.endedAtUtc = completed.endedAtUtc;
        target.endReasonCode = completed.endReasonCode;
        foreach (GameMove move in completed.GameMove)
        {
            target.GameMove.Add(move);
        }
        foreach (MatchParticipant player in target.MatchParticipant1)
        {
            MatchParticipant expected = completed.MatchParticipant1.Single(
                candidate => candidate.seatNumber == player.seatNumber);
            player.finalPieceCount = expected.finalPieceCount;
            player.resultCode = expected.resultCode;
        }
    }
}
