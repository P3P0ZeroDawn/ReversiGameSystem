using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class MatchScreenTests
{
    private const int OriginalTurnDurationSeconds = 40;
    private const string EditedTurnDurationText = "60";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ModifySettings_CancelEditedDuration_PreservesDisplayedDuration(bool closeWindow)
    {
        void VerifyDuration(MatchLobbyClient lobby, MatchLobbyClient _,
            GameplayClient gameplay, MatchChatClient chat)
        {
            WaitingForOpponentPage page = new WaitingForOpponentPage(
                lobby, lobby.ReadCurrentLobby(), null);
            Window window = CreateScreenWindow(page);
            try
            {
                window.Show();
                PumpUntil(() => page.IsLoaded);
                string expectedDuration = Control<TextBlock>(page, "turnTimeTextBlock").Text;

                CancelOwnedDialog(window, page, "modifySettingsButton", true, closeWindow);
                string actualDuration = Control<TextBlock>(page, "turnTimeTextBlock").Text;

                Assert.AreEqual(expectedDuration, actualDuration);
            }
            finally
            {
                CloseScreenWindow(window, page);
            }
        }

        VerifyCancellationScreen(VerifyDuration);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ModifySettings_CancelEditedDuration_PreservesRemoteDuration(bool closeWindow)
    {
        void VerifyDuration(MatchLobbyClient lobby, MatchLobbyClient opponent,
            GameplayClient gameplay, MatchChatClient chat)
        {
            WaitingForOpponentPage page = new WaitingForOpponentPage(
                lobby, lobby.ReadCurrentLobby(), null);
            Window window = CreateScreenWindow(page);
            try
            {
                window.Show();
                PumpUntil(() => page.IsLoaded);

                CancelOwnedDialog(window, page, "modifySettingsButton", true, closeWindow);
                window.Content = null;
                PumpUntil(() => !page.IsLoaded);
                AwaitUi(opponent.JoinMatch(
                    lobby.ReadCurrentLobby().MatchCode, TestContext.CancellationToken));
                int actualDuration = opponent.ReadCurrentLobby().TurnDurationSeconds;

                Assert.AreEqual(OriginalTurnDurationSeconds, actualDuration);
            }
            finally
            {
                CloseScreenWindow(window, page);
            }
        }

        VerifyCancellationScreen(VerifyDuration);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void LeaveMatch_CancelConfirmation_PreservesRemoteActiveMatch(bool closeWindow)
    {
        void VerifyActiveMatch(MatchLobbyClient lobby, MatchLobbyClient opponent,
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

                CancelOwnedDialog(window, page, "leaveMatchButton", false, closeWindow);
                AwaitUi(gameplay.LoadMatchState(waiting.MatchId, TestContext.CancellationToken));
                ConfirmedMatchState actualState = gameplay.ReadMatchState(waiting.MatchId).State;

                Assert.AreEqual(ConfirmedMatchState.InProgress, actualState);
            }
            finally
            {
                CloseScreenWindow(window, page);
            }
        }

        VerifyCancellationScreen(VerifyActiveMatch);
    }

    private static void CancelOwnedDialog(Window owner, Page page,
        string triggerName, bool editDuration, bool closeWindow)
    {
        bool canceled = false;
        DispatcherTimer timer = new DispatcherTimer { Interval = ScreenPollInterval };
        DateTime deadline = DateTime.UtcNow.Add(ScreenUpdateTimeout);
        timer.Tick += CancelVisibleDialog;
        timer.Start();
        try
        {
            Control<Button>(page, triggerName).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (!canceled)
            {
                throw new InvalidOperationException(
                    "The owned cancellation dialog was not exercised.");
            }
        }
        finally
        {
            timer.Stop();
        }

        void CancelVisibleDialog(object? sender, EventArgs arguments)
        {
            Window? dialog = owner.OwnedWindows.Cast<Window>()
                .SingleOrDefault(candidate => candidate.IsVisible);
            if (dialog != null)
            {
                timer.Stop();
                if (editDuration)
                {
                    Control<TextBox>(dialog, "turnTimeTextBox").Text = EditedTurnDurationText;
                }
                if (closeWindow)
                {
                    dialog.Close();
                }
                else
                {
                    Control<Button>(dialog, "cancelButton")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                canceled = true;
            }
            else if (DateTime.UtcNow >= deadline)
            {
                timer.Stop();
            }
        }
    }

    private static void VerifyCancellationScreen(
        Action<MatchLobbyClient, MatchLobbyClient, GameplayClient, MatchChatClient> verification,
        Action<InMemoryClientWcfHost>? configureHost = null)
    {
        void VerifyCancellation()
        {
            SynchronizationContext.SetSynchronizationContext(null);
            using InMemoryClientWcfHost host = new InMemoryClientWcfHost();
            configureHost?.Invoke(host);
            SessionClient sessions = new SessionClient(NullLogger<SessionClient>.Instance,
                () => new Proxy.SessionServiceClient(
                    InMemoryClientWcfHost.CreateBinding(), host.SessionEndpoint));
            AuthenticatedAccountSession creator = Authenticate(sessions, "ReviewAlpha", "000001");
            AuthenticatedAccountSession opponent = Authenticate(sessions, "ReviewBeta", "000002");
            ClientRuntime.CurrentSession.StartAuthenticated(creator);
            using MatchLobbyClient lobby = new MatchLobbyClient(creator.SessionToken,
                host.MatchLobbyEndpoint.Uri.AbsoluteUri, NullLogger<MatchLobbyClient>.Instance);
            using MatchLobbyClient secondLobby = new MatchLobbyClient(opponent.SessionToken,
                host.MatchLobbyEndpoint.Uri.AbsoluteUri, NullLogger<MatchLobbyClient>.Instance);
            using GameplayClient gameplay = new GameplayClient(creator.SessionToken,
                host.GameplayMatchEndpoint.Uri.AbsoluteUri, NullLogger<GameplayClient>.Instance);
            using MatchChatClient chat = new MatchChatClient(creator.SessionToken,
                host.MatchChatEndpoint.Uri.AbsoluteUri, NullLogger<MatchChatClient>.Instance);
            try
            {
                MatchStatus creation = lobby.CreateMatch(OriginalTurnDurationSeconds)
                    .GetAwaiter().GetResult();
                if (creation != MatchStatus.Success)
                {
                    throw new InvalidOperationException(
                        "The cancellation match could not be prepared.");
                }
                SynchronizationContext.SetSynchronizationContext(
                    new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                verification(lobby, secondLobby, gameplay, chat);
            }
            finally
            {
                ClientRuntime.CurrentSession.Clear();
                sessions.CloseSession(opponent.SessionToken).GetAwaiter().GetResult();
                sessions.CloseSession(creator.SessionToken).GetAwaiter().GetResult();
            }
        }

        WpfTestApplication.Current.VerifyScreen(VerifyCancellation);
    }
}
