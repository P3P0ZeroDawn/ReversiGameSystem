using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using ReversiGameSystem.Views.Controls;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed class PasswordRecoveryDialogTests
{
    private const string VerificationCode = "123456";
    private const string NewPassword = "SecurePassword42!";

    [TestMethod]
    [DataRow("en-US",
        "If an active account uses that email address, you will receive a recovery code.")]
    [DataRow("es-MX",
        "Si existe una cuenta activa con ese correo, recibirás un código de recuperación.")]
    public void RecoveryForm_DisplaysNonRevealingMessage(string cultureName, string expectedMessage)
    {
        void VerifyDialog()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            try
            {
                localization.CultureName = cultureName;
                NewPasswordDialogWindow dialog = new NewPasswordDialogWindow(
                    localization, new DialogService(localization));
                TextBlock message = (TextBlock)dialog.FindName("dialogMessageTextBlock");

                Assert.AreEqual(expectedMessage, message.Text);
            }
            finally
            {
                localization.CultureName = previousCulture;
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    [TestMethod]
    public void RecoveryForm_ConfirmedFields_PreservesVerificationCode()
    {
        void VerifyDialog()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            NewPasswordDialogWindow dialog = new NewPasswordDialogWindow(
                localization, new DialogService(localization));
            CodeInput code = (CodeInput)dialog.FindName("verificationCodeInput");
            PasswordInput password = (PasswordInput)dialog.FindName("newPasswordInput");
            PasswordInput confirmation =
                (PasswordInput)dialog.FindName("confirmationPasswordInput");
            code.ReplaceCode(VerificationCode);
            password.Password = NewPassword;
            confirmation.Password = NewPassword;
            dialog.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Confirm));
            dialog.ShowDialog();

            Assert.AreEqual(VerificationCode, dialog.VerificationCode);

            void Confirm()
            {
                Button confirm = (Button)dialog.FindName("confirmButton");
                confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }
}
