using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Accounts;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Features.AccountCreation;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Validation;
using ReversiGameSystem.Views;
using ReversiGameSystem.Views.Controls;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed partial class AccountCreationScreenTests
{
    [TestMethod]
    [DataRow("", "player@example.test", "Aa12345!", "Aa12345!",
        "AccountCreation_MissingRequiredInformationMessage")]
    [DataRow("!", "player@example.test", "Aa12345!", "Aa12345!",
        "AccountCreation_InvalidUsernameFormatMessage")]
    [DataRow("Player123", "invalid", "Aa12345!", "Aa12345!",
        "AccountCreation_InvalidEmailFormatMessage")]
    [DataRow("Player123", "player@example.test", "Aa12345!", "OtherPassword1!",
        "AccountCreation_PasswordMismatchMessage")]
    [DataRow("Player123", "player@example.test", "Aa1!", "Aa1!",
        "AccountCreation_PasswordTooShortMessage")]
    [DataRow("Player123", "player@example.test", "aa12345!", "aa12345!",
        "AccountCreation_PasswordMissingUppercaseMessage")]
    [DataRow("Player123", "player@example.test", "AA12345!", "AA12345!",
        "AccountCreation_PasswordMissingLowercaseMessage")]
    [DataRow("Player123", "player@example.test", "Aaaaaaa!", "Aaaaaaa!",
        "AccountCreation_PasswordMissingDigitMessage")]
    [DataRow("Player123", "player@example.test", "Aa123456", "Aa123456",
        "AccountCreation_PasswordMissingSymbolMessage")]
    [DataRow("Player123", "bad..name@example.test", "Aa12345!", "Aa12345!",
        "AccountCreation_InvalidEmailNameMessage")]
    [DataRow("Player123", "player@-example.test", "Aa12345!", "Aa12345!",
        "AccountCreation_InvalidEmailDomainMessage")]
    [DataRow("Player123", "player@example.test", "Aa12345!\u0001", "Aa12345!\u0001",
        "AccountCreation_PasswordUnsupportedCharactersMessage")]
    public void RegistrationScreen_InvalidForm_ShowsSpecificWarning(
        string username, string email, string password, string confirmation, string messageKey)
    {
        AccountClientStub accounts = new AccountClientStub();
        void VerifyWarning(AccountCreationPage page)
        {
            ((TextBox)page.FindName("usernameTextBox")).Text = username;
            ((TextBox)page.FindName("emailTextBox")).Text = email;
            ((PasswordInput)page.FindName("passwordInput")).Password = password;
            ((PasswordInput)page.FindName("confirmationPasswordInput")).Password = confirmation;
            Button submit = (Button)page.FindName("createAccountButton");
            using ModalDialogDriver dialogs = new ModalDialogDriver(
                dialog => dialog.Close());

            dialogs.Submit(submit, () => page.IsEnabled);

            Assert.AreEqual(LocalizationManager.Instance[messageKey], dialogs.LastMessage);
        }
        VerifyRegistrationScreen(accounts, VerifyWarning);
    }

    [TestMethod]
    [DataRow((int)AccountStatus.UsernameUnavailable, "AccountCreation_UsernameAlreadyTakenMessage")]
    [DataRow((int)AccountStatus.EmailUnavailable, "AccountCreation_EmailAlreadyTakenMessage")]
    [DataRow((int)AccountStatus.ServiceUnavailable,
        "AccountCreation_RequestCodeConnectionMessage")]
    public void RegistrationScreen_RequestRejected_ShowsSpecificWarning(
        int statusCode, string messageKey)
    {
        AccountClientStub accounts = new AccountClientStub
        {
            RequestStatus = (AccountStatus)statusCode
        };
        void VerifyRejection(AccountCreationPage page)
        {
            Button submit = (Button)page.FindName("createAccountButton");
            using ModalDialogDriver dialogs = new ModalDialogDriver(
                dialog => dialog.Close());

            dialogs.Submit(submit, () => page.IsEnabled);

            Assert.AreEqual(LocalizationManager.Instance[messageKey], dialogs.LastMessage);
        }
        VerifyRegistrationScreen(accounts, VerifyRejection);
    }

    [TestMethod]
    [DataRow((int)AccountStatus.ExpiredVerificationCode,
        "AccountCreation_ExpiredConfirmationCodeMessage")]
    [DataRow((int)AccountStatus.InvalidVerificationCode,
        "AccountCreation_InvalidConfirmationCodeMessage")]
    [DataRow((int)AccountStatus.UsernameUnavailable, "AccountCreation_UsernameAlreadyTakenMessage")]
    [DataRow((int)AccountStatus.EmailUnavailable, "AccountCreation_EmailAlreadyTakenMessage")]
    [DataRow((int)AccountStatus.ServiceUnavailable,
        "AccountCreation_CompleteRegistrationConnectionMessage")]
    [DataRow((int)AccountStatus.InvalidProfileImage, "AccountCreation_ImageNotSupportedMessage")]
    [DataRow((int)AccountStatus.InvalidLocale, "LanguageSettings_NotAvailableMessage")]
    [DataRow((int)AccountStatus.Success, "AccountCreation_SuccessMessage")]
    public void RegistrationScreen_CompletionResponse_ShowsSpecificMessage(
        int statusCode, string messageKey)
    {
        AccountClientStub accounts = new AccountClientStub
        {
            RegistrationStatus = (AccountStatus)statusCode
        };
        void VerifyCompletion(AccountCreationPage page)
        {
            int codeDialogs = 0;
            using ModalDialogDriver dialogs = new ModalDialogDriver(AnswerCode);
            Button submit = (Button)page.FindName("createAccountButton");

            dialogs.Submit(submit, () => page.IsEnabled);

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
        VerifyRegistrationScreen(accounts, VerifyCompletion);
    }

    [TestMethod]
    public void RegistrationScreen_CodeCancelled_DoesNotCreateAccount()
    {
        AccountClientStub accounts = new AccountClientStub();
        void VerifyCancellation(AccountCreationPage page)
        {
            using ModalDialogDriver dialogs = new ModalDialogDriver(
                dialog => dialog.Close());
            Button submit = (Button)page.FindName("createAccountButton");
            int expectedRegistrations = 0;

            dialogs.Submit(submit, () => page.IsEnabled);

            Assert.AreEqual(expectedRegistrations, accounts.RegistrationCalls);
        }
        VerifyRegistrationScreen(accounts, VerifyCancellation);
    }

    [TestMethod]
    public void RegistrationScreen_CodeCancelled_RestoresForm()
    {
        AccountClientStub accounts = new AccountClientStub();
        void VerifyForm(AccountCreationPage page)
        {
            using ModalDialogDriver dialogs = new ModalDialogDriver(
                dialog => dialog.Close());
            Button submit = (Button)page.FindName("createAccountButton");

            dialogs.Submit(submit, () => page.IsEnabled);

            Assert.IsTrue(page.IsEnabled);
        }
        VerifyRegistrationScreen(accounts, VerifyForm);
    }

    [TestMethod]
    public void RegistrationScreen_CancelButton_ReturnsToLogin()
    {
        Frame? navigation = null;
        AccountClientStub accounts = new AccountClientStub();
        AccountCreationPage? page = null;
        void VerifyNavigation(FrameworkElement control, Window window)
        {
            if (!page!.IsLoaded)
            {
                DispatcherFrame loading = new DispatcherFrame();
                page.Loaded += OnPageLoaded;
                Dispatcher.PushFrame(loading);
                page.Loaded -= OnPageLoaded;

                void OnPageLoaded(object sender, RoutedEventArgs arguments)
                {
                    loading.Continue = false;
                }
            }
            using ModalDialogDriver dialogs = new ModalDialogDriver(
                dialog => dialog.Close());
            Button cancel = (Button)page.FindName("cancelButton");

            dialogs.Submit(cancel, () => navigation!.Content is LoginScreenPage);

            Assert.IsInstanceOfType<LoginScreenPage>(navigation!.Content);
        }
        FrameworkElement CreateNavigation()
        {
            page = new AccountCreationPage(new AccountCreationViewModel(accounts));
            navigation = new Frame { Content = page };
            return navigation;
        }
        WpfTestApplication.Current.VerifyLoadedControl(CreateNavigation, VerifyNavigation);
    }

    [TestMethod]
    public void RegistrationScreen_ExcessiveEmailLength_ShowsValidation()
    {
        void VerifyLength(AccountCreationPage page)
        {
            string email = new string('a', EmailPolicy.MaximumAddressLength) + "@example.test";
            ((TextBox)page.FindName("emailTextBox")).Text = email;
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            Button create = (Button)page.FindName("createAccountButton");

            dialogs.Submit(create, () => page.IsEnabled);

            Assert.AreEqual(LocalizationManager.Instance["AccountCreation_EmailTooLongMessage"],
                dialogs.LastMessage);
        }
        VerifyRegistrationScreen(new AccountClientStub(), VerifyLength);
    }

    [TestMethod]
    public void RegistrationScreen_ExcessivePasswordLength_ShowsValidation()
    {
        void VerifyLength(AccountCreationPage page)
        {
            string password = new string('a', PasswordPolicy.MaximumLength) + "A1!";
            ((PasswordInput)page.FindName("passwordInput")).Password = password;
            ((PasswordInput)page.FindName("confirmationPasswordInput")).Password = password;
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            Button create = (Button)page.FindName("createAccountButton");

            dialogs.Submit(create, () => page.IsEnabled);

            Assert.AreEqual(LocalizationManager.Instance["AccountCreation_PasswordTooLongMessage"],
                dialogs.LastMessage);
        }
        VerifyRegistrationScreen(new AccountClientStub(), VerifyLength);
    }

    private static void VerifyRegistrationScreen(
        AccountClientStub accounts, Action<AccountCreationPage> verify)
    {
        void VerifyForm(FrameworkElement control, Window window)
        {
            AccountCreationPage page = (AccountCreationPage)control;
            ((TextBox)page.FindName("usernameTextBox")).Text = "Player123";
            ((TextBox)page.FindName("emailTextBox")).Text = "player@example.test";
            ((PasswordInput)page.FindName("passwordInput")).Password = "Aa12345!";
            ((PasswordInput)page.FindName("confirmationPasswordInput")).Password = "Aa12345!";
            verify(page);
        }
        WpfTestApplication.Current.VerifyLoadedControl(
            () => new AccountCreationPage(new AccountCreationViewModel(accounts)), VerifyForm);
    }
}
