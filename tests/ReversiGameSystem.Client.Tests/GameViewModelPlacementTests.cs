using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Features.Gameplay;
using ReversiGameSystem.Game;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class GameViewModelPlacementTests
{
    private const long MatchId = 41;
    private static readonly TimeSpan PendingRequestTimeout = TimeSpan.FromSeconds(5);
    private GameplayClientTransportTests.GameplayHost _host = null!;
    private GameplayClient _gameplay = null!;
    private MatchChatClient _chat = null!;
    private GameViewModel _viewModel = null!;

    public TestContext TestContext { get; set; } = null!;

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

    [TestMethod]
    public async Task PlacePiece_ServerFailure_DisablesMovesUntilStateRefresh()
    {
        _host.Service.FailPlacement = true;
        bool canPlaceAfterFailure = true;
        try
        {
            await _viewModel.PlacePiece(new BoardPosition(2, 3));
        }
        catch (System.ServiceModel.FaultException<Proxy.ServiceFault>)
        {
            canPlaceAfterFailure = _viewModel.CanPlacePiece;
        }
        Assert.IsFalse(canPlaceAfterFailure);
    }

    [TestMethod]
    public async Task RefreshAfterUncertainOperation_ConfirmedState_EnablesValidMoves()
    {
        await _viewModel.RefreshAfterUncertainOperation();

        Assert.IsTrue(_viewModel.CanPlacePiece);
    }

    [TestMethod]
    public async Task RefreshAfterUncertainOperation_ServerFailure_KeepsMovesDisabled()
    {
        _host.Service.FailStateRead = true;
        bool canPlaceAfterFailure = true;
        try
        {
            await _viewModel.RefreshAfterUncertainOperation();
        }
        catch (System.ServiceModel.FaultException<Proxy.ServiceFault>)
        {
            canPlaceAfterFailure = _viewModel.CanPlacePiece;
        }
        Assert.IsFalse(canPlaceAfterFailure);
    }

    [TestMethod]
    public async Task ForfeitMatch_ServerFailure_KeepsLastBoard()
    {
        _host.Service.FailForfeit = true;
        MatchStateSnapshot previous = _viewModel.State;
        MatchStateSnapshot? boardAfterFailure = null;
        try
        {
            await _viewModel.ForfeitMatch();
        }
        catch (System.ServiceModel.FaultException<Proxy.ServiceFault>)
        {
            boardAfterFailure = _viewModel.State;
        }
        Assert.AreSame(previous, boardAfterFailure);
    }

    [TestMethod]
    public async Task RefreshExpiredTurn_BeforeDeadline_DoesNotQueryState()
    {
        int expectedReads = _host.Service.StateReads;
        DateTime started = _viewModel.State.TurnStartedAtUtc!.Value;

        await _viewModel.RefreshExpiredTurn(started);

        Assert.AreEqual(expectedReads, _host.Service.StateReads);
    }

    [TestMethod]
    public async Task RefreshExpiredTurn_DeadlinePassed_QueriesConfirmedState()
    {
        int expectedReads = _host.Service.StateReads + 1;
        DateTime deadline = _viewModel.State.TurnStartedAtUtc!.Value
            .AddSeconds(_viewModel.Information.TurnDurationSeconds);

        await _viewModel.RefreshExpiredTurn(deadline);

        Assert.AreEqual(expectedReads, _host.Service.StateReads);
    }

    [TestMethod]
    public async Task RefreshExpiredTurn_StateReceived_ReportsConfirmedTurn()
    {
        DateTime deadline = _viewModel.State.TurnStartedAtUtc!.Value
            .AddSeconds(_viewModel.Information.TurnDurationSeconds);

        await _viewModel.RefreshExpiredTurn(deadline);

        Assert.AreEqual(LocalizationManager.Instance["Game_UpdatedBoardMessageReady"],
            _viewModel.StatusText);
    }

    [TestMethod]
    [DataRow(Proxy.MatchFailure.StaleMatchStateVersion)]
    [DataRow(Proxy.MatchFailure.NotPlayersTurn)]
    public async Task PlacePiece_TurnAlreadyAdvanced_ExplainsUpdatedBoard(
        Proxy.MatchFailure rejection)
    {
        _host.Service.PlacementRejection = rejection;

        await _viewModel.PlacePiece(new BoardPosition(2, 3));

        Assert.AreEqual(LocalizationManager.Instance["Game_UpdatedBoardMessageReady"],
            _viewModel.StatusText);
    }

    [TestMethod]
    public async Task RefreshExpiredTurn_OpponentTurn_DoesNotInviteAnotherMove()
    {
        DateTime deadline = _viewModel.State.TurnStartedAtUtc!.Value
            .AddSeconds(_viewModel.Information.TurnDurationSeconds);
        _host.Service.CurrentTurnSeatNumber = GameViewModel.OpponentSeat;
        await _viewModel.RefreshExpiredTurn(deadline);
        _gameplay.OnMatchStateChanged(new Proxy.MatchStateSnapshot
        {
            MatchId = MatchId,
            MatchStateVersion = _viewModel.State.Version + 1,
            State = Proxy.MatchState.InProgress,
            CurrentTurnSeatNumber = GameViewModel.OpponentSeat,
            Board = CreateInitialBoard()
        });

        Assert.AreEqual(LocalizationManager.Instance["Game_UpdatedBoardMessageOpponent"],
            _viewModel.StatusText);
    }

    [TestMethod]
    public async Task PlacePiece_AfterTurnRefresh_ClearsPreviousRecoveryNotice()
    {
        DateTime deadline = _viewModel.State.TurnStartedAtUtc!.Value
            .AddSeconds(_viewModel.Information.TurnDurationSeconds);
        await _viewModel.RefreshExpiredTurn(deadline);

        await _viewModel.PlacePiece(new BoardPosition(2, 3));

        Assert.AreEqual(string.Empty, _viewModel.StatusText);
    }

    [TestMethod]
    public async Task RefreshExpiredTurn_QueryPending_DoesNotOverlapRequests()
    {
        _host.Service._delayStateRead = true;
        int expectedReads = _host.Service.StateReads + 1;
        DateTime deadline = _viewModel.State.TurnStartedAtUtc!.Value
            .AddSeconds(_viewModel.Information.TurnDurationSeconds);
        Task<MatchStatus> pending = _viewModel.RefreshExpiredTurn(deadline);
        try
        {
            if (!_host.Service.StateReadStarted.Wait(PendingRequestTimeout,
                TestContext.CancellationToken))
            {
                throw new TimeoutException("The expired turn check did not start.");
            }
            await _viewModel.RefreshExpiredTurn(deadline);

            Assert.AreEqual(expectedReads, _host.Service.StateReads);
        }
        finally
        {
            _host.Service.ContinueStateRead.Set();
            await pending;
        }
    }

    [TestMethod]
    public async Task PlacePiece_ReplyPending_ShowsPreviewBeforeSendingNotice()
    {
        _host.Service._delayStateRead = true;
        BoardPosition position = new BoardPosition(2, 3);
        Task<MatchStatus> pending = _viewModel.PlacePiece(position);
        try
        {
            Assert.AreEqual((Position: (BoardPosition?)position, Text: string.Empty),
                (Position: _viewModel.PendingPosition, Text: _viewModel.StatusText));
        }
        finally
        {
            _host.Service.ContinueStateRead.Set();
            await pending;
        }
    }

    [TestMethod]
    public async Task PlacePiece_ReplyPending_ShowsSendingFeedback()
    {
        _host.Service._delayStateRead = true;
        Task<MatchStatus> pending = _viewModel.PlacePiece(new BoardPosition(2, 3));
        try
        {
            if (!_host.Service.StateReadStarted.Wait(PendingRequestTimeout,
                TestContext.CancellationToken))
            {
                throw new TimeoutException("The pending move did not reach the service.");
            }
            await Task.Delay(TimeSpan.FromMilliseconds(600), TestContext.CancellationToken);
            Assert.AreEqual(LocalizationManager.Instance["Game_SendingMoveMessage"],
                _viewModel.StatusText);
        }
        finally
        {
            _host.Service.ContinueStateRead.Set();
            await pending;
        }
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
