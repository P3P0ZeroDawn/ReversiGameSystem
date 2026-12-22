using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class MatchScreenTests
{
    [TestMethod]
    [DataRow("en-US", true)]
    [DataRow("es-MX", true)]
    [DataRow("en-US", false)]
    [DataRow("es-MX", false)]
    public void FinishedMatch_PersistenceState_ShowsCorrespondingMessage(
        string cultureName, bool pending)
    {
        void VerifyMessage(MatchLobbyClient lobby, MatchLobbyClient opponent,
            GameplayClient gameplay, MatchChatClient chat)
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            localization.TrySetCulture(cultureName);
            LobbySnapshot waiting = lobby.ReadCurrentLobby();
            opponent.JoinMatch(waiting.MatchCode, TestContext.CancellationToken)
                .GetAwaiter().GetResult();
            GamePage page = new GamePage(gameplay, chat, waiting.MatchId, null);
            Window window = CreateScreenWindow(page);
            try
            {
                window.Show();
                PumpUntil(() => Control<Button>(page, "sendMessageButton").IsEnabled);
                Proxy.MatchStateSnapshot finished =
                    CreateFinishedSnapshot(gameplay, waiting.MatchId, pending);
                string expected = localization["Game_DrawResultMessage"];
                if (pending)
                {
                    expected += Environment.NewLine + Environment.NewLine
                        + localization["Game_PersistencePendingMessage"];
                }
                using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());

                dialogs.Perform(() => gameplay.OnMatchStateChanged(finished),
                    () => !string.IsNullOrEmpty(dialogs.LastMessage));

                Assert.AreEqual(expected, dialogs.LastMessage);
            }
            finally
            {
                CloseScreenWindow(window, page);
                localization.TrySetCulture(previousCulture);
            }
        }
        VerifyCancellationScreen(VerifyMessage);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void FinishedMatch_ServerDisconnects_KeepsConclusionView(bool hasChatMessages)
    {
        VerifyCancellationScreen(VerifyFrozenConclusion);

        void VerifyFrozenConclusion(MatchLobbyClient lobby, MatchLobbyClient opponent,
            GameplayClient gameplay, MatchChatClient chat)
        {
            LobbySnapshot waiting = lobby.ReadCurrentLobby();
            opponent.JoinMatch(waiting.MatchCode, TestContext.CancellationToken)
                .GetAwaiter().GetResult();
            GamePage page = new GamePage(gameplay, chat, waiting.MatchId, null);
            MainWindow window = new MainWindow
            {
                ShowInTaskbar = false,
                Left = OffscreenPosition,
                Top = OffscreenPosition
            };
            window.Navigate(page);
            ClientRuntimeHeartbeatTests.SessionClientStub heartbeat =
                new ClientRuntimeHeartbeatTests.SessionClientStub(
                    SessionStatus.Success, SessionStatus.ServiceUnavailable,
                    SessionStatus.ServiceUnavailable, SessionStatus.Success);
            (bool ShowingConclusion, int OpenDialogs, string Status, string Chat) expected =
                default;
            (bool ShowingConclusion, int OpenDialogs, string Status, string Chat) observed =
                default;
            bool inspected = false;
            try
            {
                window.Show();
                PumpUntil(() => Control<Button>(page, "sendMessageButton").IsEnabled);
                if (hasChatMessages)
                {
                    chat.OnChatMessageReceived(new Proxy.MatchChatEntry
                    {
                        MatchId = waiting.MatchId,
                        MessageNumber = 1,
                        SenderSeatNumber = 1,
                        Content = "Confirmed chat message."
                    });
                    PumpUntil(() => ReadChat().Contains("Confirmed chat message."));
                }

                ReportHeartbeat();
                page.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,
                    new Action(DisconnectDuringConclusion));
                gameplay.OnMatchStateChanged(CreateFinishedSnapshot(
                    gameplay, waiting.MatchId, pending: false));
                PumpUntil(() => inspected);

                Assert.AreEqual(expected, observed);
            }
            finally
            {
                ReportHeartbeat();
                CloseScreenWindow(window, page);
            }

            void DisconnectDuringConclusion()
            {
                expected = (true, 1, Control<TextBlock>(page, "turnStatusTextBlock").Text,
                    ReadChat());
                gameplay.NotifyNetworkLost();
                chat.NotifyNetworkLost();
                chat.OnChatMessageReceived(new Proxy.MatchChatEntry
                {
                    MatchId = waiting.MatchId,
                    MessageNumber = 2,
                    SenderSeatNumber = 2,
                    Content = "Late chat message."
                });
                ReportHeartbeat();
                ReportHeartbeat();
                page.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,
                    new Action(CaptureAndCloseDialogs));
            }

            void CaptureAndCloseDialogs()
            {
                MessageDialogWindow[] visible = Application.Current.Windows
                    .OfType<MessageDialogWindow>().Where(dialog => dialog.IsVisible).ToArray();
                observed = (page.IsShowingConclusion, visible.Length,
                    Control<TextBlock>(page, "turnStatusTextBlock").Text, ReadChat());
                foreach (MessageDialogWindow dialog in visible.Reverse())
                {
                    dialog.Close();
                }
                inspected = true;
            }

            void ReportHeartbeat()
            {
                ClientRuntime.SendSessionHeartbeat(heartbeat, "c4-test-session")
                    .GetAwaiter().GetResult();
            }

            string ReadChat()
            {
                return string.Join(Environment.NewLine,
                    Control<ListBox>(page, "chatMessagesListBox").Items.Cast<string>());
            }
        }
    }

    private static Proxy.MatchStateSnapshot CreateFinishedSnapshot(
        GameplayClient gameplay, long matchId, bool pending)
    {
        MatchStateSnapshot previous = gameplay.ReadMatchState(matchId);
        return new Proxy.MatchStateSnapshot
        {
            MatchId = matchId,
            MatchStateVersion = previous.Version + 1,
            State = Proxy.MatchState.Finished,
            Board = new Proxy.BoardCellState[previous.Board.Length],
            Conclusion = new Proxy.MatchConclusion
            {
                Reason = Proxy.MatchEndReason.NoLegalMoves,
                IsPersistencePending = pending
            }
        };
    }
}
