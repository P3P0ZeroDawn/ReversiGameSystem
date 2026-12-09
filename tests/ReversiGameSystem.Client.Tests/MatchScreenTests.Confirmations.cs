using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class MatchScreenTests
{
    [TestMethod]
    public void ModifySettings_ConfirmedChange_ShowsSuccessMessage()
    {
        void VerifyConfirmation(MatchLobbyClient lobby, MatchLobbyClient opponent,
            GameplayClient gameplay, MatchChatClient chat)
        {
            WaitingForOpponentPage page = new WaitingForOpponentPage(
                lobby, lobby.ReadCurrentLobby(), null);
            Window window = CreateScreenWindow(page);
            try
            {
                window.Show();
                PumpUntil(() => page.IsLoaded);
                using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
                void SaveSettings(Window dialog)
                {
                    Control<TextBox>(dialog, "turnTimeTextBox").Text = EditedTurnDurationText;
                    Control<Button>(dialog, "saveButton")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                dialogs.RespondToChoice = SaveSettings;

                dialogs.Submit(Control<Button>(page, "modifySettingsButton"),
                    () => page.IsEnabled && !string.IsNullOrEmpty(dialogs.LastMessage));

                Assert.AreEqual(LocalizationManager.Instance["MatchSettings_SuccessMessage"],
                    dialogs.LastMessage);
            }
            finally
            {
                CloseScreenWindow(window, page);
            }
        }
        VerifyCancellationScreen(VerifyConfirmation);
    }

    [TestMethod]
    public void LeaveMatch_ConfirmedAbandonment_ShowsAbandonmentMessage()
    {
        void VerifyConfirmation(MatchLobbyClient lobby, MatchLobbyClient opponent,
            GameplayClient gameplay, MatchChatClient chat)
        {
            LobbySnapshot waiting = lobby.ReadCurrentLobby();
            opponent.JoinMatch(
                waiting.MatchCode, TestContext.CancellationToken).GetAwaiter().GetResult();
            GamePage page = new GamePage(gameplay, chat, waiting.MatchId, null);
            Window window = CreateScreenWindow(page);
            try
            {
                window.Show();
                PumpUntil(() => Control<Button>(page, "sendMessageButton").IsEnabled);
                using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
                void ConfirmLeaving(Window dialog)
                {
                    Control<Button>(dialog, "confirmButton")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                dialogs.RespondToChoice = ConfirmLeaving;

                dialogs.Submit(Control<Button>(page, "leaveMatchButton"),
                    () => !string.IsNullOrEmpty(dialogs.LastMessage));

                Assert.AreEqual(LocalizationManager.Instance["AbandonMatch_SuccessMessage"],
                    dialogs.LastMessage);
            }
            finally
            {
                CloseScreenWindow(window, page);
            }
        }
        VerifyCancellationScreen(VerifyConfirmation);
    }
}
