using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Features.Authentication;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using ReversiGameSystem.Views.Controls;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed partial class LoginScreenTests
{
    private const string LoginIdentifier = "PlayerOne";
    private const string Password = "Password1!";
    private const string ExistingSessionToken = "existing-session";
    private const string VerificationCode = "123456";
    private const int DialogInspectionIntervalMilliseconds = 10;
    private const double OffscreenPosition = -20000;

    [TestMethod]
    [DataRow(true, nameof(SessionStatus.RateLimitExceeded), "en-US",
        "Too many sign-in attempts. Wait up to one minute before trying again.")]
    [DataRow(false, nameof(SessionStatus.RateLimitExceeded), "en-US",
        "Too many sign-in attempts. Wait up to one minute before trying again.")]
    [DataRow(true, nameof(SessionStatus.RateLimitExceeded), "es-MX",
        "Has realizado demasiados intentos de acceso. "
            + "Espera hasta un minuto antes de volver a intentarlo.")]
    [DataRow(false, nameof(SessionStatus.RateLimitExceeded), "es-MX",
        "Has realizado demasiados intentos de acceso. "
            + "Espera hasta un minuto antes de volver a intentarlo.")]
    [DataRow(false, nameof(SessionStatus.ExpiredVerificationCode), "en-US",
        "This code is no longer valid because it expired or its verification attempts "
            + "were exhausted. Sign in again to request a new code.")]
    [DataRow(false, nameof(SessionStatus.ExpiredVerificationCode), "es-MX",
        "El código ya no es válido porque venció o se agotaron los intentos. "
            + "Inicia sesión otra vez para solicitar uno nuevo.")]
    public void Login_TerminalRejection_ShowsLocalizedMessageAndStops(
        bool isCodeRequest, string rejectionName, string cultureName, string expectedMessage)
    {
        SessionStatus rejection = (SessionStatus)Enum.Parse(typeof(SessionStatus), rejectionName);
        SessionClientStub sessions = new SessionClientStub(Task.FromResult(isCodeRequest
            ? rejection : SessionStatus.Success))
        {
            CompletionStatus = rejection
        };
        LoginScreenPage? page = null;
        WpfTestApplication.Current.VerifyLoadedControl(
            () => page = new LoginScreenPage(new SessionViewModel(sessions, new ClientSession())),
            (control, window) =>
            {
                string previousCulture = LocalizationManager.Instance.CultureName;
                LocalizationManager.Instance.CultureName = cultureName;
                Button submit = (Button)page!.FindName("loginButton");
                ((TextBox)page.FindName("loginTextBox")).Text = LoginIdentifier;
                ((PasswordInput)page.FindName("passwordInput")).Password = Password;
                int codeDialogs = 0;
                string? actualMessage = null;
                DispatcherFrame frame = new DispatcherFrame();
                DispatcherTimer timer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(DialogInspectionIntervalMilliseconds)
                };
                timer.Tick += InspectDialogs;
                try
                {
                    timer.Start();
                    submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if (!submit.IsEnabled)
                    {
                        Dispatcher.PushFrame(frame);
                    }
                    Assert.AreEqual(isCodeRequest ? 0 : 1, codeDialogs);
                    Assert.AreEqual(expectedMessage, actualMessage);
                }
                finally
                {
                    timer.Stop();
                    LocalizationManager.Instance.CultureName = previousCulture;
                }

                void InspectDialogs(object? sender, EventArgs args)
                {
                    foreach (TextInputDialogWindow dialog in Application.Current.Windows
                        .OfType<TextInputDialogWindow>()
                        .Where(candidate => candidate.IsVisible).ToArray())
                    {
                        codeDialogs++;
                        if (codeDialogs == 1 && !isCodeRequest)
                        {
                            ((CodeInput)dialog.FindName("codeInput")).ReplaceCode(VerificationCode);
                            dialog.Dispatcher.BeginInvoke(new Action(() =>
                                ((Button)dialog.FindName("confirmButton"))
                                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent))));
                        }
                        else
                        {
                            dialog.Close();
                        }
                    }
                    foreach (MessageDialogWindow dialog in Application.Current.Windows
                        .OfType<MessageDialogWindow>()
                        .Where(candidate => candidate.IsVisible).ToArray())
                    {
                        actualMessage = ((TextBlock)dialog.FindName("dialogMessageTextBlock")).Text;
                        dialog.Close();
                    }
                    if (submit.IsEnabled)
                    {
                        frame.Continue = false;
                    }
                }
            });
    }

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

    [TestMethod]
    public void GuestAccess_Cancelled_DoesNotRequestGuestSession()
    {
        VerifyCancelledGuestAccess((sessions, session) =>
            Assert.AreEqual(0, sessions.GuestSessionRequests));
    }

    [TestMethod]
    public void GuestAccess_Cancelled_PreservesCurrentSession()
    {
        VerifyCancelledGuestAccess((sessions, session) =>
            Assert.AreEqual(ExistingSessionToken, session.SessionToken));
    }

    private static void VerifyCancelledGuestAccess(
        Action<SessionClientStub, ClientSession> verify)
    {
        SessionClientStub sessions = new SessionClientStub(Task.FromResult(SessionStatus.Success));
        ClientSession session = new ClientSession();
        session.StartGuest(new GuestAccountSession(ExistingSessionToken, "ExistingGuest",
            DateTime.MaxValue));
        LoginScreenPage? page = null;
        WpfTestApplication.Current.VerifyLoadedControl(
            () => page = new LoginScreenPage(new SessionViewModel(sessions, session)),
            (control, window) =>
            {
                Button guestAccess = (Button)page!.FindName("loginAsGuestButton");
                page.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                    new Action(CancelGuestAccess));

                guestAccess.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                verify(sessions, session);
            });

        void CancelGuestAccess()
        {
            TextInputDialogWindow dialog = Application.Current.Windows
                .OfType<TextInputDialogWindow>().Single(candidate => candidate.IsVisible);
            Button cancel = (Button)dialog.FindName("cancelButton");
            cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
    }

    internal sealed class SessionClientStub : ISessionClient
    {
        private readonly Task<SessionStatus> _validation;

        internal SessionClientStub(Task<SessionStatus> validation)
        {
            _validation = validation;
        }

        internal SessionStatus CompletionStatus { get; set; }

        internal SessionStatus GuestStatus { get; set; } = SessionStatus.GuestNameUnavailable;

        internal int GuestSessionRequests { get; private set; }

        internal SessionStatus CloseStatus { get; set; } = SessionStatus.Success;

        public Task<SessionStatus> RequestLoginCode(string loginIdentifier, string password)
        {
            return _validation;
        }

        public Task<SessionStatus> CompleteLogin(string loginIdentifier, string verificationCode)
        {
            return Task.FromResult(CompletionStatus);
        }

        public Task<SessionStatus> OpenGuestSession(string displayName)
        {
            GuestSessionRequests++;
            return Task.FromResult(GuestStatus);
        }

        public Task<SessionStatus> CloseSession(string sessionToken)
        {
            return Task.FromResult(CloseStatus);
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
