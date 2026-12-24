using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Features.Authentication;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using ReversiGameSystem.Views.Controls;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class LoginScreenTests
{
    [TestMethod]
    [DataRow((int)SessionStatus.InvalidCredentials, "LoginScreen_InvalidCredentialsMessage")]
    [DataRow((int)SessionStatus.InactiveAccount, "LoginScreen_AccountInactiveMessage")]
    [DataRow((int)SessionStatus.ServiceUnavailable, "LoginScreen_RequestCodeConnectionMessage")]
    [DataRow((int)SessionStatus.MissingCredentials, "LoginScreen_MissingCredentialsMessage")]
    public void Login_RequestRejected_ShowsSpecificMessage(int statusCode, string messageKey)
    {
        SessionClientStub sessions = new SessionClientStub(
            Task.FromResult((SessionStatus)statusCode));
        void VerifyRejection(LoginScreenPage page)
        {
            using ModalDialogDriver dialogs = new ModalDialogDriver(
                dialog => dialog.Close());
            Button submit = (Button)page.FindName("loginButton");

            dialogs.Submit(submit, () => submit.IsEnabled);

            Assert.AreEqual(LocalizationManager.Instance[messageKey], dialogs.LastMessage);
        }
        VerifyLoginResponse(sessions, VerifyRejection);
    }

    [TestMethod]
    [DataRow((int)SessionStatus.InvalidVerificationCode, "LoginScreen_InvalidCodeMessage")]
    [DataRow((int)SessionStatus.ServiceUnavailable, "LoginScreen_CompleteLoginConnectionMessage")]
    [DataRow((int)SessionStatus.InactiveAccount, "LoginScreen_AccountInactiveMessage")]
    public void Login_CompletionRejected_ShowsSpecificMessage(int statusCode, string messageKey)
    {
        SessionClientStub sessions = new SessionClientStub(Task.FromResult(SessionStatus.Success))
        {
            CompletionStatus = (SessionStatus)statusCode
        };
        void VerifyRejection(LoginScreenPage page)
        {
            int codeDialogs = 0;
            using ModalDialogDriver dialogs = new ModalDialogDriver(AnswerCode);
            Button submit = (Button)page.FindName("loginButton");

            dialogs.Submit(submit, () => submit.IsEnabled);

            Assert.AreEqual(LocalizationManager.Instance[messageKey], dialogs.LastMessage);

            void AnswerCode(TextInputDialogWindow dialog)
            {
                codeDialogs++;
                if (codeDialogs == 1)
                {
                    ModalDialogDriver.ConfirmVerificationCode(dialog);
                }
                else
                {
                    dialog.Close();
                }
            }
        }
        VerifyLoginResponse(sessions, VerifyRejection);
    }

    [TestMethod]
    public void Login_TechnicalFault_RestoresSubmitButton()
    {
        FaultException<ServerProxy.ServiceFault> failure =
            new FaultException<ServerProxy.ServiceFault>(new ServerProxy.ServiceFault());
        SessionClientStub sessions = new SessionClientStub(
            Task.FromException<SessionStatus>(failure));
        void VerifyRecovery(LoginScreenPage page)
        {
            using ModalDialogDriver dialogs = new ModalDialogDriver(
                dialog => dialog.Close());
            Button submit = (Button)page.FindName("loginButton");

            dialogs.Submit(submit, () => submit.IsEnabled);

            Assert.IsTrue(submit.IsEnabled);
        }
        VerifyLoginResponse(sessions, VerifyRecovery);
    }

    [TestMethod]
    public void Login_MissingPassword_ShowsRequiredCredentialsWarning()
    {
        SessionClientStub sessions = new SessionClientStub(Task.FromResult(SessionStatus.Success));
        void VerifyRequiredPassword(LoginScreenPage page)
        {
            ((PasswordInput)page.FindName("passwordInput")).ClearPassword();
            using ModalDialogDriver dialogs = new ModalDialogDriver(
                dialog => dialog.Close());
            Button submit = (Button)page.FindName("loginButton");

            dialogs.Submit(submit, () => submit.IsEnabled);

            Assert.AreEqual(LocalizationManager.Instance["LoginScreen_MissingCredentialsMessage"],
                dialogs.LastMessage);
        }
        VerifyLoginResponse(sessions, VerifyRequiredPassword);
    }

    [TestMethod]
    [DataRow((int)SessionStatus.InvalidGuestName, "GuestAccess_InvalidNameMessage")]
    [DataRow((int)SessionStatus.GuestNameUnavailable, "GuestAccess_NameAlreadyInUseMessage")]
    [DataRow((int)SessionStatus.ServiceUnavailable, "GuestAccess_OpenSessionConnectionMessage")]
    public void GuestAccess_RejectedName_ShowsSpecificMessage(int statusCode, string messageKey)
    {
        SessionClientStub sessions = new SessionClientStub(Task.FromResult(SessionStatus.Success))
        {
            GuestStatus = (SessionStatus)statusCode
        };
        void VerifyGuestRejection(LoginScreenPage page)
        {
            int nameDialogs = 0;
            using ModalDialogDriver dialogs = new ModalDialogDriver(AnswerName);
            Button guest = (Button)page.FindName("loginAsGuestButton");

            dialogs.Submit(guest, () => guest.IsEnabled);

            Assert.AreEqual(LocalizationManager.Instance[messageKey], dialogs.LastMessage);

            void AnswerName(TextInputDialogWindow dialog)
            {
                nameDialogs++;
                if (nameDialogs == 1)
                {
                    ((TextBox)dialog.FindName("inputTextBox")).Text = "GuestOne";
                    ((Button)dialog.FindName("confirmButton"))
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                else
                {
                    dialog.Close();
                }
            }
        }
        VerifyLoginResponse(sessions, VerifyGuestRejection);
    }

    [TestMethod]
    public void PasswordRecovery_InvalidEmail_PreservesTextForCorrection()
    {
        const string InvalidEmail = "not-an-email";
        SessionClientStub sessions = new SessionClientStub(Task.FromResult(SessionStatus.Success));
        void VerifyEmailRetry(LoginScreenPage page)
        {
            int emailDialogs = 0;
            string actualEmail = string.Empty;
            using ModalDialogDriver dialogs = new ModalDialogDriver(AnswerEmail);
            Button recovery = (Button)page.FindName("forgotPasswordButton");

            dialogs.Submit(recovery, () => recovery.IsEnabled);

            Assert.AreEqual(InvalidEmail, actualEmail);

            void AnswerEmail(TextInputDialogWindow dialog)
            {
                emailDialogs++;
                TextBox email = (TextBox)dialog.FindName("inputTextBox");
                if (emailDialogs == 1)
                {
                    email.Text = InvalidEmail;
                    ((Button)dialog.FindName("confirmButton"))
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                else
                {
                    actualEmail = email.Text;
                    dialog.Close();
                }
            }
        }
        VerifyLoginResponse(sessions, VerifyEmailRetry);
    }

    [TestMethod]
    public void PasswordRecovery_CancelledEmail_RestoresLoginActions()
    {
        SessionClientStub sessions = new SessionClientStub(Task.FromResult(SessionStatus.Success));
        void VerifyCancelledRecovery(LoginScreenPage page)
        {
            using ModalDialogDriver dialogs = new ModalDialogDriver(
                dialog => dialog.Close());
            Button recovery = (Button)page.FindName("forgotPasswordButton");

            dialogs.Submit(recovery, () => recovery.IsEnabled);

            Assert.IsTrue(((Button)page.FindName("loginButton")).IsEnabled);
        }
        VerifyLoginResponse(sessions, VerifyCancelledRecovery);
    }

    private static void VerifyLoginResponse(
        SessionClientStub sessions, Action<LoginScreenPage> verify,
        AccountClientStub? accounts = null)
    {
        void VerifyForm(FrameworkElement control, Window window)
        {
            LoginScreenPage page = (LoginScreenPage)control;
            ((TextBox)page.FindName("loginTextBox")).Text = LoginIdentifier;
            ((PasswordInput)page.FindName("passwordInput")).Password = Password;
            verify(page);
        }
        WpfTestApplication.Current.VerifyLoadedControl(
            () => new LoginScreenPage(new SessionViewModel(sessions, new ClientSession()),
                new AccountViewModel(accounts ?? new AccountClientStub(), new ClientSession())),
            VerifyForm);
    }
}
