using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Accounts;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using ReversiGameSystem.Views.Controls;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class AccountViewModelTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ChangePassword_PendingDialogRequest_ShowsProgressUntilCompletion(
        bool observePending)
    {
        void VerifyProgress()
        {
            TaskCompletionSource<AccountStatus> saving =
                new TaskCompletionSource<AccountStatus>();
            AccountClientStub accounts = new AccountClientStub { Operation = saving.Task };
            AccountViewModel model = new AccountViewModel(accounts, CreateSession());
            LocalizationManager localization = LocalizationManager.Instance;
            PasswordModificationDialogWindow dialog = new PasswordModificationDialogWindow(
                localization, new DialogService(localization), model);
            ContentControl indicator = (ContentControl)dialog.FindName("passwordProgressIndicator");
            bool visible = false;
            bool closed = false;
            using ModalDialogDriver dialogs = new ModalDialogDriver(input => input.Close())
            {
                RespondToChoice = SubmitPassword
            };
            void ShowPasswordDialog()
            {
                dialog.ShowDialog();
                closed = true;
            }
            void SubmitPassword(Window currentDialog)
            {
                ((PasswordInput)currentDialog.FindName("currentPasswordInput"))
                    .Password = CurrentPassword;
                ((PasswordInput)currentDialog.FindName("newPasswordInput"))
                    .Password = NewPassword;
                ((PasswordInput)currentDialog.FindName("confirmationPasswordInput"))
                    .Password = NewPassword;
                ((Button)currentDialog.FindName("confirmButton"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (observePending)
                {
                    visible = (bool)indicator.Tag;
                }
                saving.SetResult(AccountStatus.Success);
            }

            dialogs.Perform(ShowPasswordDialog, () => closed);
            if (!observePending)
            {
                visible = (bool)indicator.Tag;
            }

            Assert.AreEqual(observePending, visible);
        }
        WpfTestApplication.Current.VerifyScreen(VerifyProgress);
    }
}
