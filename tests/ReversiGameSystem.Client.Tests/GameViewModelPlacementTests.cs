using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Gameplay;
using ReversiGameSystem.Game;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class GameViewModelPlacementTests
{
    private const long MatchId = 41;
    private GameplayClientTransportTests.GameplayHost _host = null!;
    private GameplayClient _gameplay = null!;
    private MatchChatClient _chat = null!;
    private GameViewModel _viewModel = null!;

    [TestInitialize]
    public void InitializeMatch()
    {
        _host = new GameplayClientTransportTests.GameplayHost();
        _host.Service.AssignedSeatNumber = GameViewModel.CreatorSeat;
        _host.Service.CurrentTurnSeatNumber = GameViewModel.CreatorSeat;
        _host.Service.Board = CreateInitialBoard();
        _gameplay = _host.CreateClient();
        _chat = MatchClientsTests.CreateChat("unused");
        _viewModel = new GameViewModel(
            _gameplay, _chat, MatchId, true, new SynchronizationContext());
        _viewModel.ActivateMatch().GetAwaiter().GetResult();
    }

    [TestCleanup]
    public void DisposeMatch()
    {
        _viewModel.DeactivateMatch().GetAwaiter().GetResult();
        _chat.Dispose();
        _gameplay.Dispose();
        _host.Dispose();
    }

    [TestMethod]
    [DataRow(0, 0)]
    [DataRow(3, 3)]
    [DataRow(-1, 0)]
    [DataRow(ReversiBoard.Size, 0)]
    public async Task PlacePiece_InvalidPosition_DoesNotSendRequest(int row, int column)
    {
        BoardPosition position = new BoardPosition(row, column);

        await _viewModel.PlacePiece(position);
        int actualRequests = _host.Service.PlacementCalls;

        Assert.AreEqual(0, actualRequests);
    }

    [TestMethod]
    public async Task PlacePiece_InvalidPosition_ReturnsInvalidPosition()
    {
        BoardPosition position = new BoardPosition(0, 0);

        MatchStatus actualStatus = await _viewModel.PlacePiece(position);

        Assert.AreEqual(MatchStatus.InvalidPosition, actualStatus);
    }

    [TestMethod]
    public async Task PlacePiece_ValidPosition_SendsOneRequest()
    {
        BoardPosition position = new BoardPosition(2, 3);

        await _viewModel.PlacePiece(position);
        int actualRequests = _host.Service.PlacementCalls;

        Assert.AreEqual(1, actualRequests);
    }

    [TestMethod]
    public async Task PlacePiece_ValidPosition_SendsConfirmedVersion()
    {
        BoardPosition position = new BoardPosition(2, 3);
        long expectedVersion = _host.Service.MatchStateVersion;

        await _viewModel.PlacePiece(position);
        Proxy.PiecePlacement placement = _host.Service.Placement
            ?? throw new InvalidOperationException("The service did not receive a placement.");

        Assert.AreEqual(expectedVersion, placement.ExpectedMatchStateVersion);
    }

    [TestMethod]
    public async Task PlacePiece_OpponentTurn_DoesNotSendRequest()
    {
        Proxy.MatchStateSnapshot state = _host.Service.GetMatchState(string.Empty, MatchId);
        state.MatchStateVersion++;
        state.CurrentTurnSeatNumber = GameViewModel.OpponentSeat;
        _gameplay.OnMatchStateChanged(state);

        await _viewModel.PlacePiece(new BoardPosition(2, 3));
        int actualRequests = _host.Service.PlacementCalls;

        Assert.AreEqual(0, actualRequests);
    }

    private static Proxy.BoardCellState[] CreateInitialBoard()
    {
        ReversiBoard initialBoard = ReversiBoard.CreateInitial();
        Proxy.BoardCellState[] cells =
            new Proxy.BoardCellState[ReversiBoard.Size * ReversiBoard.Size];
        for (int row = 0; row < ReversiBoard.Size; row++)
        {
            for (int column = 0; column < ReversiBoard.Size; column++)
            {
                cells[row * ReversiBoard.Size + column] = initialBoard[row, column] switch
                {
                    DiscColor.Black => Proxy.BoardCellState.Black,
                    DiscColor.White => Proxy.BoardCellState.White,
                    _ => Proxy.BoardCellState.Empty
                };
            }
        }
        return cells;
    }
}
