using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class MatchScreenTests
{
    [TestMethod]
    public void GameplayRecovery_ChatReloaded_PreservesUpdatedBoardNotice()
    {
        void VerifyNotice(MatchLobbyClient lobby, MatchLobbyClient opponent,
            GameplayClient gameplay, MatchChatClient chat)
        {
            LobbySnapshot waiting = lobby.ReadCurrentLobby();
            opponent.JoinMatch(waiting.MatchCode, TestContext.CancellationToken)
                .GetAwaiter().GetResult();
            GamePage page = new GamePage(gameplay, chat, waiting.MatchId, null);
            Window window = CreateScreenWindow(page);
            try
            {
                window.Show();
                Button send = Control<Button>(page, "sendMessageButton");
                PumpUntil(() => send.IsEnabled);
                bool wasDisabled = false;
                void RecordAvailability(object sender, DependencyPropertyChangedEventArgs arguments)
                {
                    if (!(bool)arguments.NewValue)
                    {
                        wasDisabled = true;
                    }
                }
                send.IsEnabledChanged += RecordAvailability;
                try
                {
                    gameplay.NotifyNetworkLost();
                    gameplay.NotifyNetworkRecovered();
                    PumpUntil(() => wasDisabled && send.IsEnabled);
                }
                finally
                {
                    send.IsEnabledChanged -= RecordAvailability;
                }

                Assert.AreEqual(
                    LocalizationManager.Instance["Game_RecoveredConnectionMessageReady"],
                    Control<TextBlock>(page, "turnStatusTextBlock").Text);
            }
            finally
            {
                CloseScreenWindow(window, page);
            }
        }
        VerifyCancellationScreen(VerifyNotice);
    }

    [TestMethod]
    public void ChatChannel_RecoversIndependently_EnablesSendingAgain()
    {
        void VerifyChatRecovery(MatchLobbyClient lobby, MatchLobbyClient opponent,
            GameplayClient gameplay, MatchChatClient chat)
        {
            LobbySnapshot waiting = lobby.ReadCurrentLobby();
            opponent.JoinMatch(waiting.MatchCode, TestContext.CancellationToken)
                .GetAwaiter().GetResult();
            GamePage page = new GamePage(gameplay, chat, waiting.MatchId, null);
            Window window = CreateScreenWindow(page);
            try
            {
                window.Show();
                Button send = Control<Button>(page, "sendMessageButton");
                PumpUntil(() => send.IsEnabled);

                bool wasDisabled = false;
                void RecordAvailability(object sender, DependencyPropertyChangedEventArgs arguments)
                {
                    if (!(bool)arguments.NewValue)
                    {
                        wasDisabled = true;
                    }
                }
                send.IsEnabledChanged += RecordAvailability;
                try
                {
                    chat.NotifyNetworkLost();
                    chat.NotifyNetworkRecovered();
                    PumpUntil(() => wasDisabled && send.IsEnabled);

                    Assert.IsTrue(send.IsEnabled);
                }
                finally
                {
                    send.IsEnabledChanged -= RecordAvailability;
                }
            }
            finally
            {
                CloseScreenWindow(window, page);
            }
        }
        VerifyCancellationScreen(VerifyChatRecovery);
    }

    [TestMethod]
    [DataRow("GetMatchInformation", "Game_LoadServerMessage", "en-US")]
    [DataRow("GetMatchInformation", "Game_LoadServerMessage", "es-MX")]
    [DataRow("PlacePiece", "Game_MoveServerFailureMessage", "en-US")]
    [DataRow("PlacePiece", "Game_MoveServerFailureMessage", "es-MX")]
    [DataRow("ForfeitMatch", "AbandonMatch_PersistenceErrorMessage", "en-US")]
    [DataRow("ForfeitMatch", "AbandonMatch_PersistenceErrorMessage", "es-MX")]
    [DataRow("SendChatMessage", "Chat_SendUnconfirmedMessage", "en-US")]
    [DataRow("SendChatMessage", "Chat_SendUnconfirmedMessage", "es-MX")]
    [DataRow("GetChatHistory", "Chat_HistoryUnavailableMessage", "en-US")]
    [DataRow("GetChatHistory", "Chat_HistoryUnavailableMessage", "es-MX")]
    public void GameplayOperation_ServerFailure_ShowsSpecificMessage(
        string operation, string expectedKey, string cultureName)
    {
        void VerifyFailure(MatchLobbyClient lobby, MatchLobbyClient opponent,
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
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            dialogs.RespondToChoice = ConfirmDeparture;
            string actualTitle = string.Empty;
            dialogs.ObserveMessage = message => actualTitle = message.Title;
            try
            {
                if (operation is "GetMatchInformation" or "GetChatHistory")
                {
                    dialogs.Perform(window.Show, () => dialogs.MessageCount == 1);
                }
                else
                {
                    window.Show();
                    PumpUntil(() => Control<Button>(page, "sendMessageButton").IsEnabled);
                    dialogs.Perform(SubmitOperation, () => dialogs.MessageCount == 1);
                }

                string titleKey = operation switch
                {
                    "SendChatMessage" => "Chat_SendFailureTitle",
                    "GetChatHistory" => "Chat_HistoryFailureTitle",
                    _ => "Game_Title"
                };
                Assert.AreEqual((Title: localization[titleKey], Message: localization[expectedKey]),
                    (Title: actualTitle, Message: dialogs.LastMessage));
            }
            finally
            {
                CloseScreenWindow(window, page);
                localization.TrySetCulture(previousCulture);
            }

            void SubmitOperation()
            {
                if (operation == "SendChatMessage")
                {
                    Control<TextBox>(page, "chatMessageTextBox").Text = "A pending message";
                    Control<Button>(page, "sendMessageButton")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    return;
                }
                if (operation == "ForfeitMatch")
                {
                    Control<Button>(page, "leaveMatchButton")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    return;
                }
                ReversiBoardControl board = Control<ReversiBoardControl>(page, "gameBoardControl");
                Border square = Control<Grid>(board, "interactionGrid").Children.OfType<Border>()
                    .First(cell => cell.IsHitTestVisible);
                square.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                {
                    RoutedEvent = UIElement.MouseLeftButtonUpEvent
                });
            }

            static void ConfirmDeparture(Window dialog)
            {
                Control<Button>(dialog, "confirmButton")
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }
        VerifyCancellationScreen(VerifyFailure,
            host => host.GameplayFailureOperation = operation);
    }
}
