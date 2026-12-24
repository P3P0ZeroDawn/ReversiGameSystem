using System;
using System.ServiceModel;
using System.Threading.Tasks;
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
public sealed class CodeEntryDialogTests
{
    [TestMethod]
    public void ShowDuringRequest_PendingCode_DisablesConfirmationUntilAccepted()
    {
        void VerifyDialog()
        {
            TextInputDialogWindow dialog = CreateDialog();
            TaskCompletionSource<bool> request = new TaskCompletionSource<bool>();
            bool blockedWhilePending = false;
            bool enabledAfterAcceptance = false;
            dialog.Loaded += OnLoaded;

            bool? confirmed = dialog.ShowDuringRequest(request.Task, true).GetAwaiter().GetResult();

            Assert.IsTrue(blockedWhilePending);
            Assert.IsTrue(enabledAfterAcceptance);
            Assert.IsTrue(confirmed);
            Assert.AreEqual("123456", dialog.EnteredText);

            void OnLoaded(object sender, RoutedEventArgs args)
            {
                CodeInput input = (CodeInput)dialog.FindName("codeInput");
                Button confirm = (Button)dialog.FindName("confirmButton");
                input.ReplaceCode("123456");
                blockedWhilePending = !confirm.IsEnabled;
                request.SetResult(true);
                dialog.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                    new Action(ConfirmCode));
            }

            void ConfirmCode()
            {
                Button confirm = (Button)dialog.FindName("confirmButton");
                enabledAfterAcceptance = confirm.IsEnabled;
                confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }

        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    [TestMethod]
    public void ShowDuringRequest_RejectedRequest_ClosesWithoutConfirmation()
    {
        void VerifyDialog()
        {
            TextInputDialogWindow dialog = CreateDialog();
            TaskCompletionSource<bool> request = new TaskCompletionSource<bool>();
            dialog.Loaded += OnLoaded;

            bool? confirmed = dialog.ShowDuringRequest(request.Task, true).GetAwaiter().GetResult();

            Assert.IsFalse(confirmed);
            Assert.AreEqual(string.Empty, dialog.EnteredText);

            void OnLoaded(object sender, RoutedEventArgs args)
            {
                request.SetResult(false);
            }
        }

        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    [TestMethod]
    public void ShowDuringRequest_ServiceFault_PropagatesOriginalFailure()
    {
        void VerifyDialog()
        {
            TextInputDialogWindow dialog = CreateDialog();
            TaskCompletionSource<bool> request = new TaskCompletionSource<bool>();
            FaultException failure = new FaultException("Delivery failed.");
            dialog.Loaded += OnLoaded;

            FaultException actual = Assert.ThrowsExactly<FaultException>(() =>
                dialog.ShowDuringRequest(request.Task, true).GetAwaiter().GetResult());

            Assert.AreSame(failure, actual);
            Assert.IsFalse(dialog.IsVisible);

            void OnLoaded(object sender, RoutedEventArgs args)
            {
                request.SetException(failure);
            }
        }

        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    [TestMethod]
    public void ShowDuringRequest_CancelledBeforeResponse_DoesNotReopenDialog()
    {
        void VerifyDialog()
        {
            TextInputDialogWindow dialog = CreateDialog();
            TaskCompletionSource<bool> request = new TaskCompletionSource<bool>();
            dialog.Loaded += OnLoaded;

            Task<bool?> operation = dialog.ShowDuringRequest(request.Task, true);
            if (!operation.IsCompleted)
            {
                DispatcherFrame frame = new DispatcherFrame();
                operation.GetAwaiter().OnCompleted(() => frame.Continue = false);
                Dispatcher.PushFrame(frame);
            }
            bool? confirmed = operation.GetAwaiter().GetResult();

            Assert.IsFalse(confirmed);
            Assert.IsFalse(dialog.IsVisible);
            Assert.AreEqual(string.Empty, dialog.EnteredText);

            void OnLoaded(object sender, RoutedEventArgs args)
            {
                dialog.Close();
                request.SetResult(true);
            }
        }

        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    [TestMethod]
    public void ShowDuringRequest_AlreadyAcceptedRequest_AllowsConfirmationImmediately()
    {
        void VerifyDialog()
        {
            TextInputDialogWindow dialog = CreateDialog();
            bool enabledOnLoad = false;
            dialog.Loaded += OnLoaded;

            bool? confirmed = dialog.ShowDuringRequest(Task.FromResult(true), true)
                .GetAwaiter().GetResult();

            Assert.IsTrue(confirmed);
            Assert.IsTrue(enabledOnLoad);
            Assert.AreEqual("123456", dialog.EnteredText);

            void OnLoaded(object sender, RoutedEventArgs args)
            {
                CodeInput input = (CodeInput)dialog.FindName("codeInput");
                Button confirm = (Button)dialog.FindName("confirmButton");
                input.ReplaceCode("123456");
                enabledOnLoad = confirm.IsEnabled;
                confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }

        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    [TestMethod]
    public void ShowDuringRequest_AlreadyRejectedRequest_DoesNotOpenDialog()
    {
        void VerifyDialog()
        {
            TextInputDialogWindow dialog = CreateDialog();
            bool loaded = false;
            dialog.Loaded += OnLoaded;

            bool? confirmed = dialog.ShowDuringRequest(Task.FromResult(false), true)
                .GetAwaiter().GetResult();

            Assert.IsFalse(confirmed);
            Assert.IsFalse(loaded);
            Assert.IsFalse(dialog.IsVisible);

            void OnLoaded(object sender, RoutedEventArgs args)
            {
                loaded = true;
                dialog.Close();
            }
        }

        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    [TestMethod]
    [DataRow(true, Visibility.Collapsed)]
    [DataRow(false, Visibility.Visible)]
    public void CodeRequest_InstructionsAppearOnlyAfterAcceptance(
        bool observePending, Visibility expectedVisibility)
    {
        void VerifyInstructions()
        {
            TextInputDialogWindow dialog = CreateDialog();
            TaskCompletionSource<bool> request = new TaskCompletionSource<bool>();
            TextBlock instructions = (TextBlock)dialog.FindName("dialogMessageTextBlock");
            Visibility visibility = Visibility.Collapsed;
            dialog.Loaded += OnLoaded;
            void OnLoaded(object sender, RoutedEventArgs arguments)
            {
                if (observePending)
                {
                    visibility = instructions.Visibility;
                }
                request.SetResult(true);
                dialog.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                    new Action(CloseReadyDialog));
            }
            void CloseReadyDialog()
            {
                if (!observePending)
                {
                    visibility = instructions.Visibility;
                }
                dialog.Close();
            }

            dialog.ShowDuringRequest(request.Task, true).GetAwaiter().GetResult();

            Assert.AreEqual(expectedVisibility, visibility);
        }
        WpfTestApplication.Current.VerifyScreen(VerifyInstructions);
    }

    private static TextInputDialogWindow CreateDialog()
    {
        TextInputDialogOptions options = new TextInputDialogOptions(
            "LoginScreen_VerificationCodeDialogTitle",
            "LoginScreen_VerificationCodeDialogMessage",
            "LoginScreen_VerificationCodeDialogLabel")
        {
            RequireText = true,
            CodeKind = CodeKind.Verification
        };
        return new TextInputDialogWindow(options, LocalizationManager.Instance);
    }
}
