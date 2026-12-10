using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Game;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class ReversiBoardTests
{
    [TestMethod]
    public void CreateInitial_StandardBoard_HasStandardFourCenterDiscs()
    {
        ReversiBoard board = ReversiBoard.CreateInitial();

        Assert.AreEqual(DiscColor.White, board[3, 3]);
        Assert.AreEqual(DiscColor.Black, board[3, 4]);
        Assert.AreEqual(DiscColor.Black, board[4, 3]);
        Assert.AreEqual(DiscColor.White, board[4, 4]);
    }

    [TestMethod]
    public void CreateInitial_StandardBoard_HasTwoDiscsOfEachColor()
    {
        ReversiBoard board = ReversiBoard.CreateInitial();

        Assert.AreEqual(2, board.Count(DiscColor.Black));
        Assert.AreEqual(2, board.Count(DiscColor.White));
        Assert.AreEqual(60, board.Count(DiscColor.Empty));
    }

    [TestMethod]
    public void GetValidMoves_InitialBlackTurn_ReturnsFourPositions()
    {
        ReversiBoard board = ReversiBoard.CreateInitial();

        IReadOnlyList<BoardPosition> moves = board.GetValidMoves(DiscColor.Black);

        Assert.HasCount(4, moves);
        Assert.IsTrue(Contains(moves, new BoardPosition(2, 3)));
        Assert.IsTrue(Contains(moves, new BoardPosition(3, 2)));
        Assert.IsTrue(Contains(moves, new BoardPosition(4, 5)));
        Assert.IsTrue(Contains(moves, new BoardPosition(5, 4)));
    }

    [TestMethod]
    public void FromRows_ValidSnapshot_ParsesEveryCell()
    {
        ReversiBoard board = ReversiBoard.FromRows(
            "B.......", ".W......", "........", "........",
            "........", "........", "........", ".......B");

        Assert.AreEqual(2, board.Count(DiscColor.Black));
        Assert.AreEqual(1, board.Count(DiscColor.White));
        Assert.AreEqual(61, board.Count(DiscColor.Empty));
    }

    [TestMethod]
    public void FromRows_InvalidCell_ThrowsArgumentException()
    {
        bool threw = false;
        try
        {
            ReversiBoard.FromRows(
                "X.......", "........", "........", "........",
                "........", "........", "........", "........");
        }
        catch (ArgumentException)
        {
            threw = true;
        }

        Assert.IsTrue(threw);
    }

    private static bool Contains(
        IReadOnlyList<BoardPosition> positions,
        BoardPosition expected)
    {
        foreach (BoardPosition position in positions)
        {
            if (position.Equals(expected))
            {
                return true;
            }
        }

        return false;
    }
}
