using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Accounts;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Views;
using ReversiGameSystem.Views.Controls;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class LoginScreenTests
{
    [TestMethod]
    [DataRow("LoginScreen_RequestCode")]
    [DataRow("LoginScreen_CompleteLogin")]
    [DataRow("GuestAccess_OpenSession")]
    public void Session_TechnicalFault_ShowsOperationMessage(string operationPrefix)
    {
        FaultException<ServerProxy.ServiceFault> failure =
            new FaultException<ServerProxy.ServiceFault>(new ServerProxy.ServiceFault());
        Task<SessionStatus> request = operationPrefix == "LoginScreen_RequestCode"
            ? Task.FromException<SessionStatus>(failure) : Task.FromResult(SessionStatus.Success);
        SessionClientStub sessions = new SessionClientStub(request)
        {
            CompletionFailure = operationPrefix == "LoginScreen_CompleteLogin" ? failure : null,
            GuestFailure = operationPrefix == "GuestAccess_OpenSession" ? failure : null
        };
        void VerifyFailure(LoginScreenPage page)
        {
            using ModalDialogDriver dialogs = new ModalDialogDriver(AnswerCode);
            string buttonName = operationPrefix == "GuestAccess_OpenSession"
                ? "loginAsGuestButton" : "loginButton";
            Button submit = (Button)page.FindName(buttonName);

            dialogs.Submit(submit, () => submit.IsEnabled);

            Assert.AreEqual(LocalizationManager.Instance[operationPrefix + "Message"],
                dialogs.LastMessage);
        }
        void AnswerCode(TextInputDialogWindow dialog)
        {
            if (operationPrefix == "GuestAccess_OpenSession")
            {
                ((TextBox)dialog.FindName("inputTextBox")).Text = "GuestOne";
                ((Button)dialog.FindName("confirmButton"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            else
            {
                ModalDialogDriver.ConfirmVerificationCode(dialog);
            }
        }
        VerifyLoginResponse(sessions, VerifyFailure);
    }

    [TestMethod]
    [DataRow(false, false, "PasswordReset_RequestCodeMessage")]
    [DataRow(false, true, "PasswordReset_RequestCodeConnectionMessage")]
    [DataRow(true, false, "PasswordReset_ChangePasswordMessage")]
    [DataRow(true, true, "PasswordReset_ChangePasswordConnectionMessage")]
    public void PasswordRecovery_RemoteFailure_ShowsOperationMessage(
        bool completing, bool connectionFailed, string messageKey)
    {
        FaultException<ServerProxy.ServiceFault> failure =
            new FaultException<ServerProxy.ServiceFault>(new ServerProxy.ServiceFault());
        AccountClientStub accounts = new AccountClientStub();
        if (completing)
        {
            accounts.PasswordResetStatus = AccountStatus.ServiceUnavailable;
            accounts.PasswordResetFailure = connectionFailed ? null : failure;
        }
        else
        {
            accounts.RecoveryRequestStatus = AccountStatus.ServiceUnavailable;
            accounts.RecoveryRequestFailure = connectionFailed ? null : failure;
        }
        void VerifyFailure(LoginScreenPage page)
        {
            using ModalDialogDriver dialogs = new ModalDialogDriver(ConfirmRecoveryEmail)
            {
                RespondToChoice = ConfirmRecoveryPassword
            };
            Button submit = (Button)page.FindName("forgotPasswordButton");

            dialogs.Submit(submit, () => submit.IsEnabled);

            Assert.AreEqual(LocalizationManager.Instance[messageKey], dialogs.LastMessage);
        }
        SessionClientStub sessions = new SessionClientStub(Task.FromResult(SessionStatus.Success));
        VerifyLoginResponse(sessions, VerifyFailure, accounts);
    }

    [TestMethod]
    public void PasswordRecovery_ExpiredCode_RequestsRecoveryInsteadOfLogin()
    {
        AccountClientStub accounts = new AccountClientStub
        {
            PasswordResetStatus = AccountStatus.ExpiredVerificationCode
        };
        void VerifyExpiredCode(LoginScreenPage page)
        {
            using ModalDialogDriver dialogs = new ModalDialogDriver(ConfirmRecoveryEmail)
            {
                RespondToChoice = ConfirmRecoveryPassword
            };
            Button submit = (Button)page.FindName("forgotPasswordButton");

            dialogs.Submit(submit, () => submit.IsEnabled);

            Assert.AreEqual(LocalizationManager.Instance["PasswordReset_ExpiredCodeMessage"],
                dialogs.LastMessage);
        }
        SessionClientStub sessions = new SessionClientStub(Task.FromResult(SessionStatus.Success));
        VerifyLoginResponse(sessions, VerifyExpiredCode, accounts);
    }

    private static void ConfirmRecoveryEmail(TextInputDialogWindow dialog)
    {
        ((TextBox)dialog.FindName("inputTextBox")).Text = "player@example.test";
        ((Button)dialog.FindName("confirmButton"))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static void ConfirmRecoveryPassword(Window dialog)
    {
        ((CodeInput)dialog.FindName("verificationCodeInput")).ReplaceCode(VerificationCode);
        ((PasswordInput)dialog.FindName("newPasswordInput")).Password = Password;
        ((PasswordInput)dialog.FindName("confirmationPasswordInput")).Password = Password;
        ((Button)dialog.FindName("confirmButton"))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}
