using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Authentication;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using ReversiGameSystem.Views.Controls;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed class LoginScreenTests
{
    private const string LoginIdentifier = "PlayerOne";
    private const string Password = "Password1!";
    private const double OffscreenPosition = -20000;

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(false, true)]
    public void VerificationDialog_OpensOnlyAfterCredentialsAccepted(
        bool validationPending, bool expectedDialogVisible)
    {
        void VerifyScreen()
        {
            TaskCompletionSource<SessionStatus> validation =
                new TaskCompletionSource<SessionStatus>();
            SessionClientStub sessions = new SessionClientStub(validation.Task);
            if (!validationPending)
            {
                validation.SetResult(SessionStatus.Success);
            }
            LoginScreenPage page = new LoginScreenPage(
                new SessionViewModel(sessions, new ClientSession()));
            Frame navigation = new Frame { Content = page };
            Window window = new Window
            {
                Content = navigation,
                ShowInTaskbar = false,
                Left = OffscreenPosition,
                Top = OffscreenPosition
            };
            DispatcherFrame frame = new DispatcherFrame();
            bool actualDialogVisible = false;
            try
            {
                DispatcherFrame loading = new DispatcherFrame();
                page.Loaded += OnPageLoaded;
                window.Show();
                if (!page.IsLoaded)
                {
                    Dispatcher.PushFrame(loading);
                }
                page.Loaded -= OnPageLoaded;
                TextBox login = (TextBox)page.FindName("loginTextBox");
                PasswordInput password = (PasswordInput)page.FindName("passwordInput");
                Button submit = (Button)page.FindName("loginButton");
                login.Text = LoginIdentifier;
                password.Password = Password;
                page.Dispatcher.BeginInvoke(
                    DispatcherPriority.ApplicationIdle, new Action(Inspect));
                submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.PushFrame(frame);

                Assert.AreEqual(expectedDialogVisible, actualDialogVisible);

                void OnPageLoaded(object sender, RoutedEventArgs args)
                {
                    loading.Continue = false;
                }
            }
            finally
            {
                navigation.Content = null;
                validation.TrySetResult(SessionStatus.Success);
                window.Close();
            }

            void Inspect()
            {
                TextInputDialogWindow[] dialogs = Application.Current.Windows
                    .OfType<TextInputDialogWindow>().Where(dialog => dialog.IsVisible).ToArray();
                actualDialogVisible = dialogs.Length > 0;
                navigation.Content = null;
                foreach (TextInputDialogWindow dialog in dialogs)
                {
                    dialog.Close();
                }
                validation.TrySetResult(SessionStatus.Success);
                frame.Continue = false;
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyScreen);
    }

    private sealed class SessionClientStub : ISessionClient
    {
        private readonly Task<SessionStatus> _validation;

        internal SessionClientStub(Task<SessionStatus> validation)
        {
            _validation = validation;
        }

        public Task<SessionStatus> RequestLoginCode(string loginIdentifier, string password)
        {
            return _validation;
        }

        public Task<SessionStatus> CompleteLogin(string loginIdentifier, string verificationCode)
        {
            throw new NotSupportedException();
        }

        public Task<SessionStatus> OpenGuestSession(string displayName)
        {
            throw new NotSupportedException();
        }

        public Task<SessionStatus> CloseSession(string sessionToken)
        {
            throw new NotSupportedException();
        }

        public Task<SessionStatus> ReportSessionHeartbeat(string sessionToken)
        {
            return Task.FromResult(SessionStatus.Success);
        }

        public AuthenticatedAccountSession ReadAuthenticatedSession()
        {
            throw new NotSupportedException();
        }

        public GuestAccountSession ReadGuestSession()
        {
            throw new NotSupportedException();
        }

        public void DiscardSession()
        {
        }
    }
}
