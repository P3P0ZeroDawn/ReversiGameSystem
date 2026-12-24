using System.ServiceModel;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Accounts;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class AccountCreationScreenTests
{
    [TestMethod]
    [DataRow(false, false, "AccountCreation_RequestCodeMessage")]
    [DataRow(false, true, "AccountCreation_RequestCodeConnectionMessage")]
    [DataRow(true, false, "AccountCreation_CompleteRegistrationMessage")]
    [DataRow(true, true, "AccountCreation_CompleteRegistrationConnectionMessage")]
    public void RegistrationScreen_RemoteFailure_ShowsOperationMessage(
        bool completing, bool connectionFailed, string messageKey)
    {
        AccountClientStub accounts = new AccountClientStub();
        FaultException<ServerProxy.ServiceFault> failure =
            new FaultException<ServerProxy.ServiceFault>(new ServerProxy.ServiceFault());
        if (completing)
        {
            accounts.RegistrationStatus = AccountStatus.ServiceUnavailable;
            accounts.RegistrationFailure = connectionFailed ? null : failure;
        }
        else
        {
            accounts.RequestStatus = AccountStatus.ServiceUnavailable;
            accounts.RequestFailure = connectionFailed ? null : failure;
        }
        void VerifyFailure(AccountCreationPage page)
        {
            using ModalDialogDriver dialogs = new ModalDialogDriver(
                ModalDialogDriver.ConfirmVerificationCode);
            Button submit = (Button)page.FindName("createAccountButton");

            dialogs.Submit(submit, () => page.IsEnabled);

            Assert.AreEqual(LocalizationManager.Instance[messageKey], dialogs.LastMessage);
        }
        VerifyRegistrationScreen(accounts, VerifyFailure);
    }
}
