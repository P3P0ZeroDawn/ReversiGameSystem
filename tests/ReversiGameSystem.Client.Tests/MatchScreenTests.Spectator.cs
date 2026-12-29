using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class MatchScreenTests
{
    private const long ObservedMatchId = 19;
    private const long UpdatedObserverVersion = 2;
    private const string ObserverSessionToken = "observer-test-session";

    [TestMethod]
    [DataRow("blackPlayerTextBlock", "MatchInformation_BlackPlayerFormat", "Creator")]
    [DataRow("whitePlayerTextBlock", "MatchInformation_WhitePlayerFormat", "Opponent")]
    public void Spectator_InitialLoad_ShowsConfirmedPlayer(
        string controlName, string resourceKey, string playerName)
    {
        void VerifyPlayer(MatchInformationPage page, ObservableGameplayServiceStub _)
        {
            string expectedText = string.Format(
                LocalizationManager.Instance[resourceKey], playerName);
            string actualText = Control<TextBlock>(page, controlName).Text;

            Assert.AreEqual(expectedText, actualText);
        }

        VerifySpectatorScreen(VerifyPlayer);
    }

    [TestMethod]
    public void Spectator_InitialLoad_HidesReplayControls()
    {
        void VerifyReplayControls(MatchInformationPage page, ObservableGameplayServiceStub _)
        {
            Visibility expectedVisibility = Visibility.Collapsed;
            Visibility actualVisibility =
                Control<StackPanel>(page, "replayControlsPanel").Visibility;

            Assert.AreEqual(expectedVisibility, actualVisibility);
        }

        VerifySpectatorScreen(VerifyReplayControls);
    }

    [TestMethod]
    public void Spectator_InitialLoad_RendersConfirmedBoard()
    {
        void VerifyBoard(MatchInformationPage page, ObservableGameplayServiceStub _)
        {
            int expectedPieceCount = 4;
            ReversiBoardControl board = Control<ReversiBoardControl>(page, "matchBoardControl");
            int actualPieceCount = Control<Grid>(board, "piecesGrid").Children.Count;

            Assert.AreEqual(expectedPieceCount, actualPieceCount);
        }

        VerifySpectatorScreen(VerifyBoard);
    }

    [TestMethod]
    public void Spectator_StateCallback_UpdatesDisplayedScore()
    {
        void VerifyScore(MatchInformationPage page, ObservableGameplayServiceStub service)
        {
            PrepareNextObserverState(service);
            string expectedScore = string.Format(
                LocalizationManager.Instance["MatchInformation_ScoreFormat"], 4, 1);

            service.PublishMatchState(ObservedMatchId);
            PumpUntil(() => Control<TextBlock>(page, "scoreTextBlock").Text == expectedScore);
            string actualScore = Control<TextBlock>(page, "scoreTextBlock").Text;

            Assert.AreEqual(expectedScore, actualScore);
        }

        VerifySpectatorScreen(VerifyScore);
    }

    [TestMethod]
    public void Spectator_StateCallback_RendersUpdatedBoard()
    {
        void VerifyUpdatedBoard(MatchInformationPage page, ObservableGameplayServiceStub service)
        {
            PrepareNextObserverState(service);
            int expectedPieceCount = 5;
            ReversiBoardControl board = Control<ReversiBoardControl>(page, "matchBoardControl");
            Grid pieces = Control<Grid>(board, "piecesGrid");

            service.PublishMatchState(ObservedMatchId);
            PumpUntil(() => pieces.Children.Count == expectedPieceCount);
            int actualPieceCount = pieces.Children.Count;

            Assert.AreEqual(expectedPieceCount, actualPieceCount);
        }

        VerifySpectatorScreen(VerifyUpdatedBoard);
    }

    [TestMethod]
    public void Spectator_StateCallback_RefreshesDisplayedMoveHistory()
    {
        void VerifyMoves(MatchInformationPage page, ObservableGameplayServiceStub service)
        {
            PrepareNextObserverState(service);
            service.Moves = new[]
            {
                new Proxy.MoveRecord
                {
                    MoveNumber = 1, SeatNumber = BlackSeat, Row = 2, Column = 3
                }
            };
            int expectedMoveCount = 1;
            ListBox moves = Control<ListBox>(page, "movesListBox");

            service.PublishMatchState(ObservedMatchId);
            PumpUntil(() => moves.Items.Count == expectedMoveCount);
            int actualMoveCount = moves.Items.Count;

            Assert.AreEqual(expectedMoveCount, actualMoveCount);
        }

        VerifySpectatorScreen(VerifyMoves);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    public void Spectator_FinishedMatchCallback_ShowsConclusion(bool isDraw, bool pending)
    {
        void VerifyConclusion(MatchInformationPage page, ObservableGameplayServiceStub service)
        {
            service.StateVersion = UpdatedObserverVersion;
            service.MatchState = Proxy.MatchState.Finished;
            service.Conclusion = new Proxy.MatchConclusion
            {
                WinnerSeatNumber = isDraw ? null : BlackSeat,
                IsPersistencePending = pending
            };
            LocalizationManager localization = LocalizationManager.Instance;
            string expectedConclusion = isDraw ? localization["MatchInformation_DrawResult"]
                : string.Format(localization["MatchInformation_WinnerFormat"], "Creator");
            expectedConclusion += Environment.NewLine + string.Format(
                localization["MatchHistory_EndReasonFormat"],
                localization["MatchHistory_BoardCompletedReason"]);
            if (pending)
            {
                expectedConclusion += Environment.NewLine
                    + localization["Game_PersistencePendingMessage"];
            }

            service.PublishMatchState(ObservedMatchId);
            PumpUntil(() => Control<TextBlock>(page, "resultTextBlock").Text == expectedConclusion);
            string actualConclusion = Control<TextBlock>(page, "resultTextBlock").Text;

            Assert.AreEqual(expectedConclusion, actualConclusion);
        }

        VerifySpectatorScreen(VerifyConclusion);
    }

    [TestMethod]
    public void Spectator_PeriodicCheckDetectsDisconnection_RecoversDisplayedScore()
    {
        void VerifyRecovery(MatchInformationPage page, ObservableGameplayServiceStub service)
        {
            PrepareNextObserverState(service);
            service.DisconnectObserverChannel();
            string expectedScore = string.Format(
                LocalizationManager.Instance["MatchInformation_ScoreFormat"], 4, 1);

            PumpUntil(() => service.ObserveCalls > 1);
            PumpUntil(() => Control<TextBlock>(page, "scoreTextBlock").Text == expectedScore);
            string actualScore = Control<TextBlock>(page, "scoreTextBlock").Text;

            Assert.AreEqual(expectedScore, actualScore);
        }

        VerifySpectatorScreen(VerifyRecovery);
    }

    [TestMethod]
    public void Spectator_PeriodicCheckDetectsDisconnection_ClearsRecoveryMessage()
    {
        void VerifyRecoveryMessage(MatchInformationPage page, ObservableGameplayServiceStub service)
        {
            service.DisconnectObserverChannel();
            string expectedMessage = string.Empty;

            PumpUntil(() => service.ObserveCalls > 1);
            PumpUntil(() => Control<TextBlock>(page, "framePositionTextBlock").Text.Length == 0);
            string actualMessage = Control<TextBlock>(page, "framePositionTextBlock").Text;

            Assert.AreEqual(expectedMessage, actualMessage);
        }

        VerifySpectatorScreen(VerifyRecoveryMessage);
    }

    [TestMethod]
    public void Spectator_ReconnectionRejected_ShowsLocalizedFailure()
    {
        void VerifyRejection(MatchInformationPage page, ObservableGameplayServiceStub service)
        {
            service.ObservationFailure = Proxy.MatchFailure.InactiveAccount;
            string expectedMessage = LocalizationManager.Instance["RemoteMatch_InactiveAccount"];
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());

            dialogs.Perform(service.DisconnectObserverChannel, () => dialogs.MessageCount == 1);

            Assert.AreEqual(expectedMessage, dialogs.LastMessage);
        }

        VerifySpectatorScreen(VerifyRejection);
    }

    [TestMethod]
    public void Spectator_ReconnectionRejected_PreservesConfirmedBoard()
    {
        void VerifyBoard(MatchInformationPage page, ObservableGameplayServiceStub service)
        {
            PrepareNextObserverState(service);
            service.ObservationFailure = Proxy.MatchFailure.InactiveAccount;
            int expectedPieceCount = 4;
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());

            dialogs.Perform(service.DisconnectObserverChannel, () => dialogs.MessageCount == 1);
            ReversiBoardControl board = Control<ReversiBoardControl>(page, "matchBoardControl");
            int actualPieceCount = Control<Grid>(board, "piecesGrid").Children.Count;

            Assert.AreEqual(expectedPieceCount, actualPieceCount);
        }

        VerifySpectatorScreen(VerifyBoard);
    }

    [TestMethod]
    public void Spectator_PageUnloadedDuringHistoryRead_ClosesObserverChannel()
    {
        void VerifyUnloadedPage(MatchInformationPage page, ObservableGameplayServiceStub service)
        {
            void UnloadPage()
            {
                Window owner = Window.GetWindow(page)
                    ?? throw new InvalidOperationException("The spectator window is unavailable.");
                owner.Content = null;
            }

            service.BeforeMoveHistoryResponse = () => page.Dispatcher.Invoke(UnloadPage);
            PrepareNextObserverState(service);

            service.PublishMatchState(ObservedMatchId);
            PumpUntil(() => !service.IsObserverChannelOpen);
            bool actualIsChannelOpen = service.IsObserverChannelOpen;

            Assert.IsFalse(actualIsChannelOpen);
        }

        VerifySpectatorScreen(VerifyUnloadedPage);
    }

    [TestMethod]
    public void Spectator_SessionChangedDuringHistoryRead_DoesNotDisplayLateMoves()
    {
        void VerifyLateResponse(MatchInformationPage page, ObservableGameplayServiceStub service)
        {
            service.Moves = new[]
            {
                new Proxy.MoveRecord
                {
                    MoveNumber = 1, SeatNumber = BlackSeat, Row = 2, Column = 3
                }
            };
            service.BeforeMoveHistoryResponse = () =>
                page.Dispatcher.Invoke(ClientRuntime.CurrentSession.Clear);
            PrepareNextObserverState(service);
            int expectedMoveCount = 0;

            service.PublishMatchState(ObservedMatchId);
            PumpUntil(() => ClientRuntime.CurrentSession.SessionToken == null);
            PumpUntil(() => service.Gameplay.ReadMoveHistory(ObservedMatchId).Length == 1);
            int actualMoveCount = Control<ListBox>(page, "movesListBox").Items.Count;

            Assert.AreEqual(expectedMoveCount, actualMoveCount);
        }

        VerifySpectatorScreen(VerifyLateResponse);
    }

    [TestMethod]
    public void Spectator_InconclusiveCallback_ShowsInconclusiveStateAndNoResult()
    {
        void VerifyInconclusive(MatchInformationPage page, ObservableGameplayServiceStub service)
        {
            PrepareNextObserverState(service);
            service.MatchState = Proxy.MatchState.Inconclusive;
            service.Conclusion = new Proxy.MatchConclusion
            {
                MatchId = ObservedMatchId,
                MatchStateVersion = UpdatedObserverVersion,
                Reason = Proxy.MatchEndReason.ConnectionLost,
                WinnerSeatNumber = null,
                EndedAtUtc = DateTime.UtcNow
            };
            LocalizationManager localization = LocalizationManager.Instance;
            string expectedState = string.Format(
                localization["MatchInformation_StateFormat"],
                localization["MatchHistory_InconclusiveState"]);
            string expectedResult = localization["MatchHistory_InconclusiveResult"]
                + Environment.NewLine + string.Format(localization["MatchHistory_EndReasonFormat"],
                    localization["MatchHistory_ConnectionLostReason"]);

            service.PublishMatchState(ObservedMatchId);
            PumpUntil(() => Control<TextBlock>(page, "stateTextBlock").Text == expectedState);

            Assert.AreEqual(expectedState, Control<TextBlock>(page, "stateTextBlock").Text);
            Assert.AreEqual(expectedResult, Control<TextBlock>(page, "resultTextBlock").Text);
        }

        VerifySpectatorScreen(VerifyInconclusive);
    }

    private static void PrepareNextObserverState(ObservableGameplayServiceStub service)
    {
        service.Board = CreateReplayRecording().BoardFrames[1]
            .Select(cell => (Proxy.BoardCellState)cell).ToArray();
        service.BlackPieceCount = 4;
        service.WhitePieceCount = 1;
        service.StateVersion = UpdatedObserverVersion;
    }

    private static void VerifySpectatorScreen(
        Action<MatchInformationPage, ObservableGameplayServiceStub> verification)
    {
        void VerifySpectator()
        {
            string previousCulture = LocalizationManager.Instance.CultureName;
            ClientRuntime.CurrentSession.Clear();
            ClientRuntime.CurrentSession.StartAuthenticated(new AuthenticatedAccountSession(
                ObserverSessionToken, 1, "Observer", "observer@example.test", "en-US",
                DateTime.UtcNow.Add(ReplaySessionLifetime)));
            using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
            service.Board = CreateReplayRecording().BoardFrames[0]
                .Select(cell => (Proxy.BoardCellState)cell).ToArray();
            MatchInformationPage page = new MatchInformationPage(service.Gameplay, ObservedMatchId);
            Window window = CreateScreenWindow(page);
            try
            {
                window.Show();
                string readyText = LocalizationManager.Instance["MatchInformation_SpectatorMode"];
                PumpUntil(() => Control<TextBlock>(page, "modeTextBlock").Text == readyText);
                verification(page, service);
            }
            finally
            {
                CloseScreenWindow(window, page);
                ClientRuntime.CurrentSession.Clear();
                LocalizationManager.Instance.CultureName = previousCulture;
            }
        }

        WpfTestApplication.Current.VerifyScreen(VerifySpectator);
    }
}
