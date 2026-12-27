using System;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Preferences;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed partial class SessionInvalidationTests
{
    private const string CurrentToken = "current-session-test";
    private const string ReplacementToken = "replacement-session-test";
    private const int SessionLifetimeHours = 1;
    private const long AccountId = 1;
    private const int DialogPollMilliseconds = 20;
    private const int OffscreenPosition = -20000;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void SessionRejection_MainWindow_ReturnsToLogin()
    {
        VerifyWindowInvalidation((window, _, _) =>
            Assert.IsInstanceOfType<LoginScreenPage>(window.Content));
    }

    [TestMethod]
    public void SessionRejection_MainWindow_DisplaysOneNotice()
    {
        VerifyWindowInvalidation((_, notices, _) => Assert.AreEqual(1, notices));
    }

    [TestMethod]
    [DataRow(false, "Session_InvalidatedMessage")]
    [DataRow(true, "RemoteMatch_GuestUnavailable")]
    public void SessionRejection_MainWindow_DisplaysMessageForSessionRole(
        bool isGuest, string messageKey)
    {
        VerifyWindowInvalidation((_, _, message) =>
            Assert.AreEqual(LocalizationManager.Instance[messageKey], message), isGuest);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Heartbeat_WithoutExplicitRejection_PreservesSession(bool available)
    {
        void VerifySession()
        {
            StartSession(CurrentToken);
            ClientRuntimeHeartbeatTests.SessionClientStub heartbeat =
                new ClientRuntimeHeartbeatTests.SessionClientStub(available
                    ? SessionStatus.Success : SessionStatus.ServiceUnavailable);
            try
            {
                ClientRuntime.SendSessionHeartbeat(heartbeat, CurrentToken)
                    .GetAwaiter().GetResult();
                DrainDispatcher();

                Assert.AreEqual(CurrentToken, ClientRuntime.CurrentSession.SessionToken);
            }
            finally
            {
                ClientRuntime.CurrentSession.Clear();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifySession);
    }

    [TestMethod]
    public void Heartbeat_ExplicitInvalidSession_ClearsSession()
    {
        void VerifyRejection()
        {
            StartSession(CurrentToken);
            ClientRuntimeHeartbeatTests.SessionClientStub heartbeat =
                new ClientRuntimeHeartbeatTests.SessionClientStub(SessionStatus.InvalidSession);
            try
            {
                ClientRuntime.SendSessionHeartbeat(heartbeat, CurrentToken)
                    .GetAwaiter().GetResult();
                DrainDispatcher();

                Assert.IsNull(ClientRuntime.CurrentSession.SessionToken);
            }
            finally
            {
                ClientRuntime.CurrentSession.Clear();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyRejection);
    }

    [TestMethod]
    public void SessionRejection_RepeatedReplies_NotifiesOnce()
    {
        void VerifySingleNotification()
        {
            StartSession(CurrentToken);
            int notifications = 0;
            void CountInvalidation(bool _)
            {
                notifications++;
            }
            ClientRuntime.SessionInvalidated += CountInvalidation;
            try
            {
                RemoteCall.ReportSessionRejection(CreateRejection(), CurrentToken);
                RemoteCall.ReportSessionRejection(CreateRejection(), CurrentToken);
                DrainDispatcher();

                Assert.AreEqual(1, notifications);
            }
            finally
            {
                ClientRuntime.SessionInvalidated -= CountInvalidation;
                ClientRuntime.CurrentSession.Clear();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifySingleNotification);
    }

    [TestMethod]
    public void SessionRejection_PreviousToken_DoesNotClearNewSession()
    {
        void VerifyLateRejection()
        {
            StartSession(CurrentToken);
            try
            {
                RemoteCall.ReportSessionRejection(CreateRejection(), CurrentToken);
                StartSession(ReplacementToken);
                DrainDispatcher();

                Assert.AreEqual(ReplacementToken, ClientRuntime.CurrentSession.SessionToken);
            }
            finally
            {
                ClientRuntime.CurrentSession.Clear();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyLateRejection);
    }

    [TestMethod]
    public void Heartbeat_PreviousSessionReply_DoesNotClearNewSession()
    {
        void VerifyLateHeartbeat()
        {
            StartSession(CurrentToken);
            TaskCompletionSource<SessionStatus> reply = new TaskCompletionSource<SessionStatus>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            ClientRuntimeHeartbeatTests.SessionClientStub heartbeat =
                new ClientRuntimeHeartbeatTests.SessionClientStub
                {
                    PendingHeartbeat = reply.Task
                };
            try
            {
                Task request = ClientRuntime.SendSessionHeartbeat(heartbeat, CurrentToken);
                StartSession(ReplacementToken);
                reply.SetResult(SessionStatus.InvalidSession);
                request.GetAwaiter().GetResult();
                DrainDispatcher();

                Assert.AreEqual(ReplacementToken, ClientRuntime.CurrentSession.SessionToken);
            }
            finally
            {
                ClientRuntime.CurrentSession.Clear();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyLateHeartbeat);
    }

    [TestMethod]
    public void SessionRejection_ConfirmedInvalidation_DiscardsPreferencesClient()
    {
        void VerifyDiscardedClient()
        {
            StartSession(CurrentToken);
            PlayerPreferencesClient previous = ClientRuntime.PreferencesService;
            try
            {
                RemoteCall.ReportSessionRejection(CreateRejection(), CurrentToken);
                DrainDispatcher();

                Assert.AreNotSame(previous, ClientRuntime.PreferencesService);
            }
            finally
            {
                ClientRuntime.CurrentSession.Clear();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyDiscardedClient);
    }

    [TestMethod]
    public void SessionRejection_ConfirmedInvalidation_DisposesCatalogChannel()
    {
        void VerifyDisposedChannel()
        {
            StartSession(CurrentToken);
            MatchCatalogClient previous = ClientRuntime.GetMatchCatalogClient(false);
            try
            {
                RemoteCall.ReportSessionRejection(CreateRejection(), CurrentToken);
                DrainDispatcher();

                Assert.ThrowsExactly<ObjectDisposedException>(() =>
                    previous.LoadAvailableMatches(
                        TestContext.CancellationToken).GetAwaiter().GetResult());
            }
            finally
            {
                ClientRuntime.CurrentSession.Clear();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyDisposedChannel);
    }

    private static void VerifyWindowInvalidation(
        Action<MainWindow, int, string> verify, bool isGuest = false)
    {
        void VerifyWindow()
        {
            StartSession(CurrentToken);
            if (isGuest)
            {
                ClientRuntime.CurrentSession.StartGuest(new GuestAccountSession(
                    CurrentToken, "Guest", DateTime.UtcNow.AddHours(SessionLifetimeHours)));
            }
            MainWindow window = new MainWindow
            {
                WindowState = WindowState.Normal,
                ShowInTaskbar = false,
                Left = OffscreenPosition,
                Top = OffscreenPosition
            };
            window.Navigate(new Page());
            int notices = 0;
            string message = string.Empty;
            DispatcherTimer dismissNotice = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(DialogPollMilliseconds)
            };
            void CloseNotices(object? sender, EventArgs args)
            {
                foreach (MessageDialogWindow dialog in Application.Current.Windows
                    .OfType<MessageDialogWindow>().ToArray())
                {
                    notices++;
                    message = ((TextBlock)dialog.FindName("dialogMessageTextBlock")).Text;
                    dialog.Close();
                }
            }
            dismissNotice.Tick += CloseNotices;
            try
            {
                window.Show();
                dismissNotice.Start();
                RemoteCall.ReportSessionRejection(CreateRejection(), CurrentToken);
                RemoteCall.ReportSessionRejection(CreateRejection(), CurrentToken);
                DrainDispatcher();

                verify(window, notices, message);
            }
            finally
            {
                dismissNotice.Stop();
                dismissNotice.Tick -= CloseNotices;
                window.Close();
                ClientRuntime.CurrentSession.Clear();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyWindow);
    }

    private static void StartSession(string sessionToken)
    {
        ClientRuntime.CurrentSession.StartAuthenticated(new AuthenticatedAccountSession(
            sessionToken, AccountId, "SessionPlayer", "session@example.test", "en-US",
            DateTime.UtcNow.AddHours(SessionLifetimeHours)));
    }

    private static FaultException<Proxy.SessionFault> CreateRejection()
    {
        return new FaultException<Proxy.SessionFault>(new Proxy.SessionFault
        {
            Reason = Proxy.SessionFailure.InvalidSession
        });
    }

    private static void DrainDispatcher()
    {
        DispatcherFrame frame = new DispatcherFrame();
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
            new Action(() => { frame.Continue = false; }));
        Dispatcher.PushFrame(frame);
    }
}
