using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class MatchScreenTests
{
    private const int RecordedMoveCount = 2;
    private const int BoardWidth = 8;
    private const int BlackSeat = 1;
    private const int WhiteSeat = 2;
    private static readonly TimeSpan ReplaySessionLifetime = TimeSpan.FromHours(1);

    [TestMethod]
    [DataRow("blackPlayerTextBlock", "MatchInformation_BlackPlayerFormat", "Alpha")]
    [DataRow("whitePlayerTextBlock", "MatchInformation_WhitePlayerFormat", "Beta")]
    public void Replay_InitialFrame_ShowsRecordedPlayer(
        string controlName, string resourceKey, string playerName)
    {
        void VerifyRecordedPlayer(MatchInformationPage page)
        {
            string expectedText = string.Format(
                LocalizationManager.Instance[resourceKey], playerName);
            string actualText = Control<TextBlock>(page, controlName).Text;

            Assert.AreEqual(expectedText, actualText);
        }

        VerifyReplayScreen(VerifyRecordedPlayer);
    }

    [TestMethod]
    public void Replay_InitialFrame_RendersInitialPieces()
    {
        void VerifyInitialPieces(MatchInformationPage page)
        {
            int expectedPieceCount = 4;
            ReversiBoardControl board = Control<ReversiBoardControl>(page, "matchBoardControl");
            int actualPieceCount = Control<Grid>(board, "piecesGrid").Children.Count;

            Assert.AreEqual(expectedPieceCount, actualPieceCount);
        }

        VerifyReplayScreen(VerifyInitialPieces);
    }

    [TestMethod]
    public void NextFrame_Click_RendersRecordedPieces()
    {
        void VerifyNextFramePieces(MatchInformationPage page)
        {
            int expectedPieceCount = 5;

            ClickReplayButton(page, "MatchInformation_NextButton");
            ReversiBoardControl board = Control<ReversiBoardControl>(page, "matchBoardControl");
            int actualPieceCount = Control<Grid>(board, "piecesGrid").Children.Count;

            Assert.AreEqual(expectedPieceCount, actualPieceCount);
        }

        VerifyReplayScreen(VerifyNextFramePieces);
    }

    [TestMethod]
    public void PreviousFrame_AfterAdvancing_RendersInitialPieces()
    {
        void VerifyPreviousFramePieces(MatchInformationPage page)
        {
            ClickReplayButton(page, "MatchInformation_NextButton");
            int expectedPieceCount = 4;

            ClickReplayButton(page, "MatchInformation_PreviousButton");
            ReversiBoardControl board = Control<ReversiBoardControl>(page, "matchBoardControl");
            int actualPieceCount = Control<Grid>(board, "piecesGrid").Children.Count;

            Assert.AreEqual(expectedPieceCount, actualPieceCount);
        }

        VerifyReplayScreen(VerifyPreviousFramePieces);
    }

    [TestMethod]
    public void NextFrame_Click_SelectsDisplayedMove()
    {
        void VerifySelectedMove(MatchInformationPage page)
        {
            int expectedSelectedMove = 0;

            ClickReplayButton(page, "MatchInformation_NextButton");
            int actualSelectedMove = Control<ListBox>(page, "movesListBox").SelectedIndex;

            Assert.AreEqual(expectedSelectedMove, actualSelectedMove);
        }

        VerifyReplayScreen(VerifySelectedMove);
    }

    [TestMethod]
    public void Playback_LastRecordedMove_RestoresPlayButton()
    {
        void VerifyPlaybackCompletion(MatchInformationPage page)
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string finalPosition = string.Format(localization["MatchInformation_FrameFormat"],
                RecordedMoveCount, RecordedMoveCount);
            string expectedButtonText = localization["MatchInformation_PlayButton"];

            Button playButton = Control<Button>(page, "playPauseButton");
            playButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PumpUntil(() =>
                Control<TextBlock>(page, "framePositionTextBlock").Text == finalPosition);
            string? actualButtonText = Control<Button>(page, "playPauseButton").Content as string;

            Assert.AreEqual(expectedButtonText, actualButtonText);
        }

        VerifyReplayScreen(VerifyPlaybackCompletion);
    }

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("es-MX")]
    public void NextFrame_SelectedLanguage_ShowsLocalizedFramePosition(string cultureName)
    {
        void VerifyLocalizedPosition(MatchInformationPage page)
        {
            LocalizationManager localization = LocalizationManager.Instance;
            localization.CultureName = cultureName;
            string expectedPosition = string.Format(localization["MatchInformation_FrameFormat"],
                1, RecordedMoveCount);

            ClickReplayButton(page, "MatchInformation_NextButton");
            string actualPosition = Control<TextBlock>(page, "framePositionTextBlock").Text;

            Assert.AreEqual(expectedPosition, actualPosition);
        }

        VerifyReplayScreen(VerifyLocalizedPosition);
    }

    private static void VerifyReplayScreen(Action<MatchInformationPage> verification)
    {
        void VerifyReplay()
        {
            string previousCulture = LocalizationManager.Instance.CultureName;
            ClientRuntime.CurrentSession.Clear();
            ClientRuntime.CurrentSession.StartGuest(new GuestAccountSession(
                "replay-screen-session", "Guest", DateTime.UtcNow.Add(ReplaySessionLifetime)));
            MatchInformationPage page = new MatchInformationPage(CreateReplayRecording());
            Window window = new Window
            {
                Content = new Frame { Content = page },
                Width = ScreenWidth,
                Height = ScreenHeight,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = OffscreenPosition,
                Top = OffscreenPosition
            };
            try
            {
                window.Show();
                PumpUntil(() => page.IsLoaded);
                verification(page);
            }
            finally
            {
                window.Content = null;
                PumpUntil(() => !page.IsLoaded);
                window.Close();
                ClientRuntime.CurrentSession.Clear();
                LocalizationManager.Instance.CultureName = previousCulture;
            }
        }

        WpfTestApplication.Current.VerifyScreen(VerifyReplay);
    }

    private static void ClickReplayButton(MatchInformationPage page, string resourceKey)
    {
        string buttonText = LocalizationManager.Instance[resourceKey];
        StackPanel controls = Control<StackPanel>(page, "replayControlsPanel");
        Button button = controls.Children.OfType<Button>()
            .Single(candidate => Equals(candidate.Content, buttonText));
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static MatchRecording CreateReplayRecording()
    {
        ConfirmedBoardCell[] initialBoard = new ConfirmedBoardCell[BoardWidth * BoardWidth];
        initialBoard[3 * BoardWidth + 3] = ConfirmedBoardCell.White;
        initialBoard[3 * BoardWidth + 4] = ConfirmedBoardCell.Black;
        initialBoard[4 * BoardWidth + 3] = ConfirmedBoardCell.Black;
        initialBoard[4 * BoardWidth + 4] = ConfirmedBoardCell.White;
        ConfirmedBoardCell[] firstMoveBoard = (ConfirmedBoardCell[])initialBoard.Clone();
        firstMoveBoard[2 * BoardWidth + 3] = ConfirmedBoardCell.Black;
        firstMoveBoard[3 * BoardWidth + 3] = ConfirmedBoardCell.Black;
        ConfirmedBoardCell[] finalBoard = (ConfirmedBoardCell[])firstMoveBoard.Clone();
        finalBoard[2 * BoardWidth + 2] = ConfirmedBoardCell.White;
        finalBoard[3 * BoardWidth + 3] = ConfirmedBoardCell.White;
        MatchRecord match = new MatchRecord
        {
            MatchId = 19,
            State = ConfirmedMatchState.Finished,
            Participants = new[]
            {
                new MatchParticipant(BlackSeat, "Alpha"),
                new MatchParticipant(WhiteSeat, "Beta")
            }
        };
        MatchMove[] moves =
        {
            new MatchMove { MoveNumber = 1, SeatNumber = BlackSeat, Row = 2, Column = 3 },
            new MatchMove { MoveNumber = 2, SeatNumber = WhiteSeat, Row = 2, Column = 2 }
        };
        return new MatchRecording(match, moves, new[] { initialBoard, firstMoveBoard, finalBoard });
    }
}
