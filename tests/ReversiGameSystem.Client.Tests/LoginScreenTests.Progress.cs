using System.Threading.Tasks;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Accounts;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class LoginScreenTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Login_CodeRequest_IndicatorFollowsPendingRequest(bool observePending)
    {
        TaskCompletionSource<SessionStatus> request = new TaskCompletionSource<SessionStatus>();
        SessionClientStub sessions = new SessionClientStub(request.Task);
        void VerifyProgress(LoginScreenPage page)
        {
            ContentControl? indicator = null;
            Button submit = (Button)page.FindName("loginButton");
            bool visible = false;
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close())
            {
                RespondToProgress = CompleteRequest
            };
            void CompleteRequest(MessageDialogWindow dialog)
            {
                indicator = (ContentControl)dialog.FindName("requestProgressIndicator");
                if (observePending)
                {
                    visible = (bool)indicator.Tag;
                }
                request.SetResult(SessionStatus.InvalidCredentials);
            }

            dialogs.Submit(submit, () => submit.IsEnabled);
            if (!observePending)
            {
                visible = (bool)indicator!.Tag;
            }

            Assert.AreEqual(observePending, visible);
        }
        VerifyLoginResponse(sessions, VerifyProgress);
    }

    [TestMethod]
    public void Login_AcceptedCodeRequest_HidesProgressWhilePlayerEntersCode()
    {
        SessionClientStub sessions = new SessionClientStub(Task.FromResult(SessionStatus.Success));
        void VerifyCodeEntry(LoginScreenPage page)
        {
            bool visible = true;
            ContentControl indicator = (ContentControl)page.FindName("loginProgressIndicator");
            using ModalDialogDriver dialogs = new ModalDialogDriver(CancelCode);
            Button submit = (Button)page.FindName("loginButton");

            dialogs.Submit(submit, () => submit.IsEnabled);

            Assert.IsFalse(visible);

            void CancelCode(TextInputDialogWindow dialog)
            {
                visible = indicator.Tag is true;
                dialog.Close();
            }
        }
        VerifyLoginResponse(sessions, VerifyCodeEntry);
    }

    [TestMethod]
    [DataRow(true, true)]
    [DataRow(false, false)]
    public void Recovery_CodeRequest_ShowsProgressOnlyInMessage(
        bool observeMessage, bool expectedVisible)
    {
        TaskCompletionSource<AccountStatus> request = new TaskCompletionSource<AccountStatus>();
        AccountClientStub accounts = new AccountClientStub
        {
            PendingRecoveryRequest = request.Task
        };
        SessionClientStub sessions = new SessionClientStub(Task.FromResult(SessionStatus.Success));
        void VerifyProgress(LoginScreenPage page)
        {
            bool visible = false;
            using ModalDialogDriver dialogs = new ModalDialogDriver(ConfirmRecoveryEmail)
            {
                RespondToProgress = CompleteRequest
            };
            Button submit = (Button)page.FindName("forgotPasswordButton");
            void CompleteRequest(MessageDialogWindow dialog)
            {
                ContentControl indicator = observeMessage
                    ? (ContentControl)dialog.FindName("requestProgressIndicator")
                    : (ContentControl)page.FindName("loginProgressIndicator");
                visible = indicator.Tag is true;
                request.SetResult(AccountStatus.ServiceUnavailable);
            }

            dialogs.Submit(submit, () => submit.IsEnabled);

            Assert.AreEqual(expectedVisible, visible);
        }
        VerifyLoginResponse(sessions, VerifyProgress, accounts);
    }

    [TestMethod]
    [DataRow(false, "es-MX", "Comprobando tus datos de acceso")]
    [DataRow(false, "en-US", "Checking your sign-in details")]
    [DataRow(true, "es-MX", "Solicitando código de recuperación")]
    [DataRow(true, "en-US", "Requesting a recovery code")]
    public void Authentication_CodeRequest_DescribesPendingOperation(
        bool recovery, string cultureName, string expectedTitle)
    {
        TaskCompletionSource<SessionStatus> loginRequest =
            new TaskCompletionSource<SessionStatus>();
        TaskCompletionSource<AccountStatus> recoveryRequest =
            new TaskCompletionSource<AccountStatus>();
        SessionClientStub sessions = new SessionClientStub(recovery
            ? Task.FromResult(SessionStatus.Success) : loginRequest.Task);
        AccountClientStub accounts = new AccountClientStub
        {
            PendingRecoveryRequest = recoveryRequest.Task
        };
        void VerifyTitle(LoginScreenPage page)
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            string title = string.Empty;
            using ModalDialogDriver dialogs = new ModalDialogDriver(ConfirmRecoveryEmail)
            {
                RespondToProgress = CompleteRequest
            };
            string buttonName = recovery ? "forgotPasswordButton" : "loginButton";
            Button submit = (Button)page.FindName(buttonName);
            try
            {
                localization.CultureName = cultureName;

                dialogs.Submit(submit, () => submit.IsEnabled);

                Assert.AreEqual(expectedTitle, title);
            }
            finally
            {
                localization.CultureName = previousCulture;
            }

            void CompleteRequest(MessageDialogWindow dialog)
            {
                title = dialog.Title;
                if (recovery)
                {
                    recoveryRequest.SetResult(AccountStatus.ServiceUnavailable);
                }
                else
                {
                    loginRequest.SetResult(SessionStatus.InvalidCredentials);
                }
            }
        }
        VerifyLoginResponse(sessions, VerifyTitle, accounts);
    }
}
