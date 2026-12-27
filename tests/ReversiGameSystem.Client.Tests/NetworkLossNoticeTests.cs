using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed class NetworkLossNoticeTests
{
    private const int DialogPollMilliseconds = 20;
    private const int OffscreenPosition = -20000;
    private const string SessionToken = "network-loss-notice-token";
    private const long AccountId = 1;
    private const int SessionLifetimeHours = 1;

    [TestMethod]
    public void NetworkLost_MainWindow_DisplaysOneNotice()
    {
        int actualNotices = RunMainWindowHeartbeatScenario(closeWindowBeforeFailure: false);

        Assert.AreEqual(1, actualNotices);
    }

    [TestMethod]
    public void NetworkLost_ClosedMainWindow_DoesNotDisplayNotice()
    {
        int actualNotices = RunMainWindowHeartbeatScenario(closeWindowBeforeFailure: true);

        Assert.AreEqual(0, actualNotices);
    }

    [TestMethod]
    public void NetworkLost_NoSession_DoesNotDisplayNotice()
    {
        int actualNotices = RunMainWindowHeartbeatScenario(
            closeWindowBeforeFailure: false, hasSession: false);

        Assert.AreEqual(0, actualNotices);
    }

    private static int RunMainWindowHeartbeatScenario(bool closeWindowBeforeFailure,
        bool hasSession = true)
    {
        int notices = 0;
        void VerifyWindow()
        {
            ClientRuntime.CurrentSession.Clear();
            if (hasSession)
            {
                ClientRuntime.CurrentSession.StartAuthenticated(new AuthenticatedAccountSession(
                    SessionToken, AccountId, "NetworkPlayer", "network@example.test", "en-US",
                    DateTime.UtcNow.AddHours(SessionLifetimeHours)));
            }
            MainWindow window = new MainWindow
            {
                WindowState = WindowState.Normal,
                ShowInTaskbar = false,
                Left = OffscreenPosition,
                Top = OffscreenPosition
            };
            window.Navigate(new Page());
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
                    dialog.Close();
                }
            }
            dismissNotice.Tick += CloseNotices;
            ClientRuntimeHeartbeatTests.SessionClientStub sessionClient =
                new ClientRuntimeHeartbeatTests.SessionClientStub(
                    SessionStatus.ServiceUnavailable,
                    SessionStatus.ServiceUnavailable,
                    SessionStatus.Success);
            try
            {
                window.Show();
                dismissNotice.Start();
                if (closeWindowBeforeFailure)
                {
                    window.Close();
                }

                ClientRuntime.SendSessionHeartbeat(sessionClient, SessionToken)
                    .GetAwaiter().GetResult();
                ClientRuntime.SendSessionHeartbeat(sessionClient, SessionToken)
                    .GetAwaiter().GetResult();
                DrainDispatcher();
            }
            finally
            {
                dismissNotice.Stop();
                dismissNotice.Tick -= CloseNotices;
                ClientRuntime.SendSessionHeartbeat(sessionClient, SessionToken)
                    .GetAwaiter().GetResult();
                window.Close();
                ClientRuntime.CurrentSession.Clear();
                DrainDispatcher();
            }
        }

        WpfTestApplication.Current.VerifyScreen(VerifyWindow);
        return notices;
    }

    private static void DrainDispatcher()
    {
        DispatcherFrame frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(
            DispatcherPriority.ContextIdle,
            new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
}
