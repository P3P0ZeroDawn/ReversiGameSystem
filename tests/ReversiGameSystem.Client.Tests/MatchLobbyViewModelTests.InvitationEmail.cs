using System;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using ReversiGameSystem.Verification;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class MatchLobbyViewModelTests
{
    [TestMethod]
    public async Task InviteToMatch_ConfirmedReply_PreservesQueuedEmailCorrelation()
    {
        using LobbyHost host = new LobbyHost();

        await host.Client.InviteToMatch(ScreenAccountId, InitialTurnSeconds,
            TestContext.CancellationToken);

        Assert.AreEqual(host.InvitationEmailCorrelationId,
            host.Client.InvitationEmailCorrelationId);
    }

    [TestMethod]
    public async Task CreateMatch_AfterInvitation_DiscardsPreviousEmailReference()
    {
        using LobbyHost host = new LobbyHost();
        await host.Client.InviteToMatch(ScreenAccountId, InitialTurnSeconds,
            TestContext.CancellationToken);

        await host.Client.CreateMatch(InitialTurnSeconds, TestContext.CancellationToken);

        Assert.IsNull(host.Client.InvitationEmailCorrelationId);
    }

    [TestMethod]
    [DataRow("Sent", "en-US", "InviteMatch_EmailSentMessage")]
    [DataRow("Sent", "es-MX", "InviteMatch_EmailSentMessage")]
    [DataRow("Failed", "en-US", "InviteMatch_DeliveryFailedMessage")]
    [DataRow("Failed", "es-MX", "InviteMatch_DeliveryFailedMessage")]
    [DataRow("Unknown", "en-US", "InviteMatch_EmailUnknownMessage")]
    [DataRow("Unknown", "es-MX", "InviteMatch_EmailUnknownMessage")]
    [DataRow("Connection", "es-MX", "InviteMatch_EmailConnectionMessage")]
    [DataRow("Server", "es-MX", "InviteMatch_EmailServerMessage")]
    public void InvitationEmail_TrackedOutcome_ShowsSpecificMessage(
        string outcome, string cultureName, string expectedKey)
    {
        void VerifyMessage()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            localization.TrySetCulture(cultureName);
            StartInvitationSession();
            using LobbyHost host = new LobbyHost();
            AccountClientStub accounts = new AccountClientStub
            {
                ReadDeliveryStatus = ReadStatus
            };
            WaitingForOpponentPage page = CreateInvitationPage(host, accounts);
            Window window = CreateInvitationWindow(page);
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            bool wasSent = outcome == "Sent";
            try
            {
                dialogs.Perform(window.Show, () => wasSent
                    ? ReadInvitationMessage(page) == localization[expectedKey]
                    : dialogs.MessageCount == 1);

                Assert.AreEqual(localization[expectedKey],
                    wasSent ? ReadInvitationMessage(page) : dialogs.LastMessage);
            }
            finally
            {
                window.Close();
                ClientRuntime.CurrentSession.Clear();
                localization.TrySetCulture(previousCulture);
            }

            Task<EmailDeliveryStatus> ReadStatus(string correlationId, CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                return outcome switch
                {
                    "Connection" => Task.FromException<EmailDeliveryStatus>(
                        new CommunicationException("The test server is unavailable.")),
                    "Server" => Task.FromException<EmailDeliveryStatus>(
                        new FaultException<ServerProxy.ServiceFault>(
                            new ServerProxy.ServiceFault())),
                    _ => Task.FromResult((EmailDeliveryStatus)Enum.Parse(
                        typeof(EmailDeliveryStatus), outcome))
                };
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyMessage);
    }

    [TestMethod]
    public void InvitationEmail_DeliveryFailure_DoesNotCancelCreatedMatch()
    {
        void VerifyCreatedMatch()
        {
            StartInvitationSession();
            using LobbyHost host = new LobbyHost();
            AccountClientStub accounts = new AccountClientStub
            {
                ReadDeliveryStatus = ReadFailedStatus
            };
            WaitingForOpponentPage page = CreateInvitationPage(host, accounts);
            Window window = CreateInvitationWindow(page);
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            try
            {
                dialogs.Perform(window.Show, () => dialogs.MessageCount == 1);

                Assert.AreEqual(0L, host.CancelledMatchId);
            }
            finally
            {
                window.Close();
                ClientRuntime.CurrentSession.Clear();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyCreatedMatch);

        static Task<EmailDeliveryStatus> ReadFailedStatus(
            string correlationId, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(EmailDeliveryStatus.Failed);
        }
    }

    [TestMethod]
    public void InvitationEmail_PageUnloaded_CancelsPendingQuery()
    {
        void VerifyCancellation()
        {
            StartInvitationSession();
            using LobbyHost host = new LobbyHost();
            bool cancelled = false;
            AccountClientStub accounts = new AccountClientStub
            {
                ReadDeliveryStatus = ReadPendingStatus
            };
            WaitingForOpponentPage page = CreateInvitationPage(host, accounts);
            Window window = CreateInvitationWindow(page);
            try
            {
                window.Show();
                MatchScreenTests.PumpUntil(() => accounts.DeliveryQueries == 1);

                window.Content = null;
                MatchScreenTests.PumpUntil(() => cancelled);

                Assert.IsTrue(cancelled);
            }
            finally
            {
                window.Close();
                ClientRuntime.CurrentSession.Clear();
            }

            async Task<EmailDeliveryStatus> ReadPendingStatus(
                string correlationId, CancellationToken token)
            {
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                    return EmailDeliveryStatus.Pending;
                }
                finally
                {
                    cancelled = token.IsCancellationRequested;
                }
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyCancellation);
    }

    private static void StartInvitationSession()
    {
        ClientRuntime.CurrentSession.StartAuthenticated(new AuthenticatedAccountSession(
            SessionToken, ScreenAccountId, "LobbyPlayer", "lobby@example.test", "en-US",
            DateTime.UtcNow.AddHours(SessionLifetimeHours)));
    }

    private WaitingForOpponentPage CreateInvitationPage(
        LobbyHost host, AccountClientStub accounts)
    {
        Task<MatchStatus> creation = host.Client.InviteToMatch(
            ScreenAccountId, InitialTurnSeconds, TestContext.CancellationToken);
        MatchScreenTests.PumpUntil(() => creation.IsCompleted);
        creation.GetAwaiter().GetResult();
        return new WaitingForOpponentPage(host.Client, host.Client.ReadCurrentLobby(), null,
            accounts);
    }

    private static Window CreateInvitationWindow(WaitingForOpponentPage page)
    {
        return new Window
        {
            Content = page,
            ShowInTaskbar = false,
            Left = ScreenOffscreenPosition,
            Top = ScreenOffscreenPosition
        };
    }

    private static string ReadInvitationMessage(WaitingForOpponentPage page)
    {
        return ((TextBlock)page.FindName("lobbyDescriptionTextBlock")).Text;
    }
}
