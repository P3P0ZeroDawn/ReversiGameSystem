using System;
using System.Net;
using System.Net.Sockets;
using System.ServiceModel;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Extensions.Logging.Abstractions;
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

                Assert.AreEqual(string.Format(LocalizationManager.Instance[
                    "MatchSettings_SuccessMessage"], EditedTurnDurationText),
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

    [TestMethod]
    public void WaitingForOpponent_LobbyClosedExternally_ShowsMessageAndReturnsToMenu()
    {
        void VerifyLobbyClosed(MatchLobbyClient lobby, MatchLobbyClient opponent,
            GameplayClient gameplay, MatchChatClient chat)
        {
            LobbySnapshot waiting = lobby.ReadCurrentLobby();
            WaitingForOpponentPage page = new WaitingForOpponentPage(lobby, waiting, null);
            Window window = CreateScreenWindow(page);
            try
            {
                window.Show();
                PumpUntil(() => page.IsLoaded);
                using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());

                dialogs.Perform(
                    () => lobby.OnLobbyClosed(waiting.MatchId),
                    () => ((Frame)window.Content).Content is MainMenuPage);

                Assert.AreEqual(
                    LocalizationManager.Instance["WaitingForOpponent_LobbyClosedMessage"],
                    dialogs.LastMessage);
                Assert.IsInstanceOfType(((Frame)window.Content).Content, typeof(MainMenuPage));
            }
            finally
            {
                CloseScreenWindow(window, page);
            }
        }
        VerifyCancellationScreen(VerifyLobbyClosed);
    }

    [TestMethod]
    public void WaitingForOpponent_ManualCancel_ReturnsToMenuWithoutLobbyClosedDialog()
    {
        void VerifyManualCancel(MatchLobbyClient lobby, MatchLobbyClient opponent,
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

                dialogs.Submit(
                    Control<Button>(page, "cancelButton"),
                    () => ((Frame)window.Content).Content is MainMenuPage);

                Assert.IsTrue(string.IsNullOrEmpty(dialogs.LastMessage));
                Assert.IsInstanceOfType(((Frame)window.Content).Content, typeof(MainMenuPage));
            }
            finally
            {
                CloseScreenWindow(window, page);
            }
        }
        VerifyCancellationScreen(VerifyManualCancel);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void GamePage_RecoveryFailed_ShowsMessageAndReturnsToMenu(bool technicalFailure)
    {
        void VerifyRecoveryFailure()
        {
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            ClientRuntime.CurrentSession.Clear();
            ClientRuntime.CurrentSession.StartGuest(new GuestAccountSession(
                "stub-session", "Guest", DateTime.UtcNow.AddHours(1)));
            using GameplayRecoveryServiceStub stub = new GameplayRecoveryServiceStub();
            using MatchChatClient chat = new MatchChatClient("stub-session",
                NullLogger<MatchChatClient>.Instance);
            GamePage page = new GamePage(stub.Client, chat, 99, "Guest");
            Window window = CreateScreenWindow(page);
            try
            {
                window.Show();
                PumpUntil(() => page.IsLoaded && stub.StateLoaded);
                using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
                stub.FailNextOpen = true;
                stub.FailTechnically = technicalFailure;

                dialogs.Perform(
                    () =>
                    {
                        stub.Client.NotifyNetworkLost();
                        stub.Client.NotifyNetworkRecovered();
                    },
                    () => ((Frame)window.Content).Content is MainMenuPage);

                Assert.AreEqual(
                    LocalizationManager.Instance[technicalFailure
                        ? "Game_RecoveryServerMessage" : "Game_ReconnectionFailedMessage"],
                    dialogs.LastMessage);
                Assert.IsInstanceOfType(((Frame)window.Content).Content, typeof(MainMenuPage));
            }
            finally
            {
                CloseScreenWindow(window, page);
                ClientRuntime.CurrentSession.Clear();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyRecoveryFailure);
    }

    [ServiceContract(Name = "IGameplayMatchService", Namespace = "urn:reversi:services:v1",
        CallbackContract = typeof(Proxy.IGameplayMatchServiceCallback))]
    public interface IGameplayRecoveryStubService
    {
        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = "urn:reversi:contracts:v1")]
        public void OpenMatchChannel(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = "urn:reversi:contracts:v1")]
        public Proxy.MatchInformation GetMatchInformation(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public void CloseMatchChannel(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.MatchStateSnapshot GetMatchState(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.MatchStateSnapshot PlacePiece(string sessionToken, long matchId,
            int rowIndex, int columnIndex, long expectedMatchStateVersion);

        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.MatchStateSnapshot ForfeitMatch(string sessionToken, long matchId);
    }

    [ServiceBehavior(InstanceContextMode = InstanceContextMode.Single,
        ConcurrencyMode = ConcurrencyMode.Multiple, UseSynchronizationContext = false)]
    private sealed class GameplayRecoveryServiceStub : IGameplayRecoveryStubService, IDisposable
    {
        private readonly ServiceHost _host;

        internal GameplayRecoveryServiceStub()
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            string endpoint = "net.tcp://localhost:" + port + "/GameplayRecoveryStub";
            _host = new ServiceHost(this);
            _host.AddServiceEndpoint(typeof(IGameplayRecoveryStubService),
                new NetTcpBinding(SecurityMode.None), endpoint);
            _host.Open();
            Client = new GameplayClient("stub-session", endpoint,
                NullLogger<GameplayClient>.Instance);
        }

        internal GameplayClient Client { get; }

        internal bool StateLoaded { get; private set; }

        internal bool FailNextOpen { get; set; }

        internal bool FailTechnically { get; set; }

        public void OpenMatchChannel(string sessionToken, long matchId)
        {
            if (FailNextOpen && FailTechnically)
            {
                string correlationId = OperationContext.Current.IncomingMessageHeaders
                    .GetHeader<string>("CorrelationId", "urn:reversi:diagnostics:v1");
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault
                {
                    CorrelationId = correlationId
                });
            }
            if (FailNextOpen)
            {
                throw new FaultException<Proxy.MatchFault>(new Proxy.MatchFault
                {
                    Reason = Proxy.MatchFailure.MatchNotFound
                });
            }
        }

        public Proxy.MatchInformation GetMatchInformation(string sessionToken, long matchId)
        {
            return new Proxy.MatchInformation
            {
                MatchId = matchId,
                AssignedSeatNumber = 1,
                TurnDurationSeconds = 40,
                Participants = new[]
                {
                    new Proxy.MatchParticipantSummary { SeatNumber = 1, DisplayName = "Alpha" },
                    new Proxy.MatchParticipantSummary { SeatNumber = 2, DisplayName = "Beta" }
                }
            };
        }

        public void CloseMatchChannel(string sessionToken, long matchId)
        {
        }

        public Proxy.MatchStateSnapshot GetMatchState(string sessionToken, long matchId)
        {
            StateLoaded = true;
            return new Proxy.MatchStateSnapshot
            {
                MatchId = matchId,
                MatchStateVersion = 1,
                State = Proxy.MatchState.InProgress,
                Board = new Proxy.BoardCellState[64],
                BlackPieceCount = 2,
                WhitePieceCount = 2,
                CurrentTurnSeatNumber = 1
            };
        }

        public Proxy.MatchStateSnapshot PlacePiece(string sessionToken, long matchId,
            int rowIndex, int columnIndex, long expectedMatchStateVersion)
        {
            return GetMatchState(sessionToken, matchId);
        }

        public Proxy.MatchStateSnapshot ForfeitMatch(string sessionToken, long matchId)
        {
            return GetMatchState(sessionToken, matchId);
        }

        public void Dispose()
        {
            Client.Dispose();
            _host.Abort();
        }
    }
}
