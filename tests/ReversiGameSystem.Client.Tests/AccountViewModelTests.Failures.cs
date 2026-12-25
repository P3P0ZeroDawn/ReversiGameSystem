using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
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
    [DataRow("PasswordModification", nameof(AccountStatus.ServiceUnavailable), "es-MX")]
    [DataRow("PasswordModification", nameof(AccountStatus.ServiceUnavailable), "en-US")]
    [DataRow("AccountDeactivation", nameof(AccountStatus.ServiceUnavailable), "es-MX")]
    [DataRow("AccountDeactivation", nameof(AccountStatus.ServiceUnavailable), "en-US")]
    [DataRow("AccountDeactivation", nameof(AccountStatus.MissingRequiredInformation), "es-MX")]
    [DataRow("AccountDeactivation", nameof(AccountStatus.IncorrectCurrentPassword), "en-US")]
    public void AccountChange_Rejected_ShowsOperationSpecificMessage(
        string operationPrefix, string statusName, string cultureName)
    {
        AccountStatus status = (AccountStatus)Enum.Parse(typeof(AccountStatus), statusName);
        void VerifyMessage()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            DialogService service = new DialogService(localization);
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            string suffix = status switch
            {
                AccountStatus.ServiceUnavailable => "_ServerConnectionFailedMessage",
                AccountStatus.MissingRequiredInformation => "_MissingRequiredInformationMessage",
                _ => "_CurrentPasswordIncorrectMessage"
            };
            try
            {
                localization.CultureName = cultureName;

                dialogs.Perform(ShowFailure, () => dialogs.MessageCount > 0);

                Assert.AreEqual(localization[operationPrefix + suffix], dialogs.LastMessage);
            }
            finally
            {
                localization.CultureName = previousCulture;
            }

            void ShowFailure()
            {
                service.ShowAccountChangeFailure(new Button(), status, operationPrefix);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyMessage);
    }

    [TestMethod]
    [DataRow("PasswordModification", nameof(AccountStatus.InvalidSession))]
    [DataRow("PasswordModification", nameof(AccountStatus.MissingSessionToken))]
    [DataRow("AccountDeactivation", nameof(AccountStatus.InvalidSession))]
    [DataRow("AccountDeactivation", nameof(AccountStatus.MissingSessionToken))]
    public void AccountChange_RejectedSession_DoesNotAddLocalAlert(
        string operationPrefix, string statusName)
    {
        AccountStatus status = (AccountStatus)Enum.Parse(typeof(AccountStatus), statusName);
        void VerifyAlert()
        {
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            DialogService service = new DialogService(LocalizationManager.Instance);

            dialogs.Perform(ShowFailure, () => true);

            Assert.AreEqual(0, dialogs.MessageCount);

            void ShowFailure()
            {
                service.ShowAccountChangeFailure(new Button(), status, operationPrefix);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyAlert);
    }

    [TestMethod]
    [DataRow("es-MX", false)]
    [DataRow("en-US", false)]
    [DataRow("es-MX", true)]
    public void ChangePassword_ServiceFailure_ShowsSpecificMessageWithoutReference(
        string cultureName, bool unexpectedAccountFault)
    {
        void VerifyFailure()
        {
            TaskCompletionSource<AccountStatus> response =
                new TaskCompletionSource<AccountStatus>();
            AccountClientStub accounts = new AccountClientStub { Operation = response.Task };
            AccountViewModel model = new AccountViewModel(accounts, CreateSession());
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            PasswordModificationDialogWindow dialog = new PasswordModificationDialogWindow(
                localization, new DialogService(localization), model);
            using ModalDialogDriver dialogs = new ModalDialogDriver(input => input.Close());
            dialogs.RespondToChoice = SubmitPassword;
            try
            {
                localization.CultureName = cultureName;

                dialogs.Perform(dialog.Show, () => dialogs.MessageCount > 0);

                Assert.AreEqual(localization["PasswordModification_PersistenceErrorMessage"],
                    dialogs.LastMessage);
            }
            finally
            {
                dialog.Close();
                localization.CultureName = previousCulture;
            }

            void SubmitPassword(Window current)
            {
                ((PasswordInput)current.FindName("currentPasswordInput"))
                    .Password = CurrentPassword;
                ((PasswordInput)current.FindName("newPasswordInput")).Password = NewPassword;
                ((PasswordInput)current.FindName("confirmationPasswordInput"))
                    .Password = NewPassword;
                ((Button)current.FindName("confirmButton"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                current.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                    new Action(FailPasswordChange));
            }

            void FailPasswordChange()
            {
                Exception failure = unexpectedAccountFault
                    ? new FaultException<ServerProxy.AccountFault>(new ServerProxy.AccountFault())
                    : new FaultException<ServerProxy.ServiceFault>(new ServerProxy.ServiceFault());
                response.SetException(failure);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyFailure);
    }
}
