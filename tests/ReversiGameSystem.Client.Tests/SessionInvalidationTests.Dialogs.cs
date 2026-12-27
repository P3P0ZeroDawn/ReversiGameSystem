using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Accounts;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Features.Friendships;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using AccountClientStub = ReversiGameSystem.Client.Tests.TestDoubles.AccountClientStub;
using FriendshipClientStub =
    ReversiGameSystem.Client.Tests.FriendshipViewModelTests.FriendshipClientStub;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class SessionInvalidationTests
{
    private const long OtherAccountId = 2;
    private const string CurrentPassword = "Current-Password-47!";
    private const string NewPassword = "Replacement-Password-82!";

    [TestMethod]
    [DataRow("requests", false)]
    [DataRow("requests", true)]
    [DataRow("search", false)]
    [DataRow("password", false)]
    [DataRow("progress", false)]
    public void SessionRejection_PendingOwnedDialog_ClosesPreviousSessionWindows(
        string dialogKind, bool nested)
    {
        void VerifyClosure()
        {
            StartSession(CurrentToken);
            MainWindow window = new MainWindow
            {
                ShowInTaskbar = false,
                Left = OffscreenPosition,
                Top = OffscreenPosition
            };
            window.Navigate(new Page());
            TaskCompletionSource<FriendshipStatus> friendshipResponse =
                new TaskCompletionSource<FriendshipStatus>();
            TaskCompletionSource<AccountStatus> passwordResponse =
                new TaskCompletionSource<AccountStatus>();
            TaskCompletionSource<bool> progressResponse = new TaskCompletionSource<bool>();
            FriendshipViewModel friends = new FriendshipViewModel(
                new FriendshipClientStub { Operation = friendshipResponse.Task },
                ClientRuntime.CurrentSession);
            AccountViewModel accounts = new AccountViewModel(
                new AccountClientStub { PasswordChange = passwordResponse.Task },
                ClientRuntime.CurrentSession);
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            try
            {
                dialogs.Perform(OpenAndInvalidate, () => dialogs.MessageCount == 1);
                friendshipResponse.SetResult(FriendshipStatus.Success);
                passwordResponse.SetResult(AccountStatus.Success);
                progressResponse.SetResult(true);
                DrainDispatcher();

                Assert.AreEqual(0, window.OwnedWindows.Count);
            }
            finally
            {
                friendshipResponse.TrySetResult(FriendshipStatus.Success);
                passwordResponse.TrySetResult(AccountStatus.Success);
                progressResponse.TrySetResult(true);
                window.Close();
                friends.IsActive = false;
                ClientRuntime.CurrentSession.Clear();
            }

            void OpenAndInvalidate()
            {
                window.Show();
                Window overlay = CreateOverlay();
                overlay.Owner = window;
                if (overlay is MessageDialogWindow progress)
                {
                    RemoteCall.ReportSessionRejection(CreateRejection(), CurrentToken);
                    _ = progress.ShowDuringRequest(progressResponse.Task);
                    return;
                }
                overlay.Show();
                if (nested)
                {
                    Window child = new Window { Owner = overlay, ShowInTaskbar = false };
                    child.Show();
                }
                RemoteCall.ReportSessionRejection(CreateRejection(), CurrentToken);
            }

            Window CreateOverlay()
            {
                if (dialogKind == "password")
                {
                    _ = accounts.ChangePassword(CurrentPassword, NewPassword, NewPassword);
                    return new PasswordModificationDialogWindow(LocalizationManager.Instance,
                        new DialogService(LocalizationManager.Instance), accounts);
                }
                if (dialogKind == "progress")
                {
                    return new MessageDialogWindow("Pending request", string.Empty);
                }
                _ = friends.SendFriendRequest(OtherAccountId);
                return dialogKind == "requests"
                    ? new FriendRequestsWindow(friends) : new AddFriendsWindow(friends);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyClosure);
    }
}
