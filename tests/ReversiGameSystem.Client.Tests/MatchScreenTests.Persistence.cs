using System;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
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
                MatchStateSnapshot previous = gameplay.ReadMatchState(waiting.MatchId);
                Proxy.MatchStateSnapshot finished = new Proxy.MatchStateSnapshot
                {
                    MatchId = waiting.MatchId,
                    MatchStateVersion = previous.Version + 1,
                    State = Proxy.MatchState.Finished,
                    Board = new Proxy.BoardCellState[previous.Board.Length],
                    Conclusion = new Proxy.MatchConclusion
                    {
                        Reason = Proxy.MatchEndReason.NoLegalMoves,
                        IsPersistencePending = pending
                    }
                };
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
}
