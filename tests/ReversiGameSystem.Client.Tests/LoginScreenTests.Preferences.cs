using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Features.Authentication;
using ReversiGameSystem.Features.Preferences;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Preferences;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using ReversiGameSystem.Views.Controls;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class LoginScreenTests
{
    [TestMethod]
    [DataRow(false, "en-US", "Language_English")]
    [DataRow(false, "es-MX", "Language_Spanish")]
    [DataRow(true, "en-US", "Language_English")]
    public void Login_SavedLanguageFails_ShowsOneLocalizedWarning(
        bool missingResources, string currentCulture, string languageKey)
    {
        void VerifyWarning(ModalDialogDriver dialogs, bool menuRequested,
            PreferencesClientFake preferences)
        {
            string key = missingResources ? "LoginScreen_SavedLanguageResourcesMessage"
                : "LoginScreen_SavedLanguageUnavailableMessage";
            string expected = string.Format(LocalizationManager.Instance[key],
                LocalizationManager.Instance[languageKey]);

            Assert.AreEqual((Message: expected, Count: 1),
                (Message: dialogs.LastMessage, Count: dialogs.MessageCount));
        }
        VerifyLanguageFallback(missingResources, VerifyWarning, currentCulture);
    }

    [TestMethod]
    public void Login_SavedLanguageFails_ContinuesToMenu()
    {
        void VerifyNavigation(ModalDialogDriver dialogs, bool menuRequested,
            PreferencesClientFake preferences)
        {
            Assert.IsTrue(menuRequested);
        }
        VerifyLanguageFallback(false, VerifyNavigation);
    }

    [TestMethod]
    public void Login_SavedLanguageFails_DoesNotWritePreferences()
    {
        void VerifyNoWrites(ModalDialogDriver dialogs, bool menuRequested,
            PreferencesClientFake preferences)
        {
            Assert.AreEqual(0, preferences.WriteCalls);
        }
        VerifyLanguageFallback(false, VerifyNoWrites);
    }

    private static void VerifyLanguageFallback(bool missingResources,
        Action<ModalDialogDriver, bool, PreferencesClientFake> verify,
        string currentCulture = "en-US")
    {
        const long AccountId = 7;
        void VerifyScreen()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            localization.TrySetCulture(currentCulture);
            string savedCulture = missingResources ? "es-MX" : "fr-FR";
            ClientSession session = new ClientSession();
            SessionClientStub sessions = new SessionClientStub(
                Task.FromResult(SessionStatus.Success))
            {
                AuthenticatedSession = new AuthenticatedAccountSession(ExistingSessionToken,
                    AccountId, LoginIdentifier, "player@example.test", savedCulture,
                    DateTime.UtcNow.AddHours(1))
            };
            PreferencesClientFake preferences = new PreferencesClientFake
            {
                Preferences = new PlayerPreferences
                {
                    PreferredLocaleCode = savedCulture,
                    TimeZoneId = TimeZoneInfo.Local.Id
                }
            };
            LocalizationManager language = missingResources
                ? new LocalizationManager(
                    new LanguageChangeServiceTests.LanguageResourceManagerStub("MissingResources"))
                : localization;
            LoginScreenPage page = new LoginScreenPage(
                new SessionViewModel(sessions, session, language),
                new AccountViewModel(new AccountClientStub(), session), CreatePreferences);
            Frame frame = new Frame { Content = page };
            Window window = new Window
            {
                Content = frame,
                ShowInTaskbar = false,
                Left = OffscreenPosition,
                Top = OffscreenPosition
            };
            bool menuRequested = false;
            void OnNavigating(object sender, NavigatingCancelEventArgs arguments)
            {
                if (arguments.Content is MainMenuPage)
                {
                    menuRequested = true;
                    arguments.Cancel = true;
                }
            }
            SettingsViewModel CreatePreferences()
            {
                return new SettingsViewModel(preferences, session);
            }
            frame.Navigating += OnNavigating;
            try
            {
                window.Show();
                MatchScreenTests.PumpUntil(() => page.IsLoaded);
                ((TextBox)page.FindName("loginTextBox")).Text = LoginIdentifier;
                ((PasswordInput)page.FindName("passwordInput")).Password = Password;
                using ModalDialogDriver dialogs = new ModalDialogDriver(
                    ModalDialogDriver.ConfirmVerificationCode);
                Button submit = (Button)page.FindName("loginButton");

                dialogs.Submit(submit, () => submit.IsEnabled);

                verify(dialogs, menuRequested, preferences);
            }
            finally
            {
                frame.Navigating -= OnNavigating;
                window.Close();
                localization.TrySetCulture(previousCulture);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyScreen);
    }

    [TestMethod]
    [DataRow(false, "LoginScreen_LoadPreferencesMessage")]
    [DataRow(true, "LoginScreen_LoadPreferencesConnectionMessage")]
    public void Login_PreferencesLoadFails_ShowsSpecificWarning(
        bool connectionFailed, string messageKey)
    {
        void VerifyWarning(string message, bool menuRequested, ClientSession session)
        {
            Assert.AreEqual(LocalizationManager.Instance[messageKey], message);
        }
        VerifyPreferencesFailure(connectionFailed, VerifyWarning);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Login_PreferencesLoadFails_StillNavigatesToMenu(bool connectionFailed)
    {
        void VerifyNavigation(string message, bool menuRequested, ClientSession session)
        {
            Assert.IsTrue(menuRequested);
        }
        VerifyPreferencesFailure(connectionFailed, VerifyNavigation);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Login_PreferencesLoadFails_KeepsAuthenticatedSession(bool connectionFailed)
    {
        void VerifySession(string message, bool menuRequested, ClientSession session)
        {
            Assert.AreEqual(ExistingSessionToken, session.SessionToken);
        }
        VerifyPreferencesFailure(connectionFailed, VerifySession);
    }

    [TestMethod]
    [DataRow(false, "LoginScreen_SaveTimeZoneMessage")]
    [DataRow(true, "LoginScreen_SaveTimeZoneConnectionMessage")]
    public void Login_TimeZoneSaveFails_ShowsSpecificWarning(
        bool connectionFailed, string messageKey)
    {
        void VerifyWarning(string message, bool menuRequested, ClientSession session)
        {
            Assert.AreEqual(LocalizationManager.Instance[messageKey], message);
        }
        VerifyPreferencesFailure(connectionFailed, VerifyWarning, failSavingTimeZone: true);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Login_TimeZoneSaveFails_StillNavigatesToMenu(bool connectionFailed)
    {
        void VerifyNavigation(string message, bool menuRequested, ClientSession session)
        {
            Assert.IsTrue(menuRequested);
        }
        VerifyPreferencesFailure(connectionFailed, VerifyNavigation, failSavingTimeZone: true);
    }

    [TestMethod]
    [DataRow(false, "BoardBackground_LoadMessage")]
    [DataRow(true, "BoardBackground_LoadConnectionMessage")]
    public void Login_BackgroundLoadFails_ShowsImageWarningAndContinues(
        bool connectionFailed, string messageKey)
    {
        void VerifyWarning(string message, bool menuRequested, ClientSession session)
        {
            Assert.AreEqual(
                (Message: LocalizationManager.Instance[messageKey], MenuRequested: true),
                (Message: message, MenuRequested: menuRequested));
        }
        VerifyPreferencesFailure(connectionFailed, VerifyWarning, failLoadingBackground: true);
    }

    private static void VerifyPreferencesFailure(bool connectionFailed,
        Action<string, bool, ClientSession> verify, bool failSavingTimeZone = false,
        bool failLoadingBackground = false)
    {
        const long AccountId = 7;
        ClientSession session = new ClientSession();
        SessionClientStub sessions = new SessionClientStub(
                Task.FromResult(SessionStatus.Success))
        {
            AuthenticatedSession = new AuthenticatedAccountSession(ExistingSessionToken,
                AccountId, LoginIdentifier, "player@example.test",
                LocalizationManager.Instance.CultureName, DateTime.UtcNow.AddHours(1))
        };
        FaultException<ServerProxy.ServiceFault> failure =
            new FaultException<ServerProxy.ServiceFault>(new ServerProxy.ServiceFault());
        Task<PreferencesStatus>? pendingLoad = null;
        if (!failSavingTimeZone && !failLoadingBackground)
        {
            pendingLoad = connectionFailed
                ? Task.FromResult(PreferencesStatus.ServiceUnavailable)
                : Task.FromException<PreferencesStatus>(failure);
        }
        PreferencesClientFake preferences = new PreferencesClientFake
        {
            PendingLoad = pendingLoad,
            BackgroundStatus = failLoadingBackground && connectionFailed
                ? PreferencesStatus.ServiceUnavailable : PreferencesStatus.Success,
            BackgroundFailure = failLoadingBackground && !connectionFailed ? failure : null,
            WriteStatus = failSavingTimeZone && connectionFailed
                ? PreferencesStatus.ServiceUnavailable : PreferencesStatus.Success,
            WriteFailure = failSavingTimeZone && !connectionFailed ? failure : null
        };
        bool menuRequested = false;
        FrameworkElement CreateLoginFrame()
        {
            LoginScreenPage page = new LoginScreenPage(new SessionViewModel(sessions, session),
                new AccountViewModel(new AccountClientStub(), session), CreatePreferences);
            Frame frame = new Frame { Content = page };
            frame.Navigating += OnNavigating;
            return frame;
        }
        SettingsViewModel CreatePreferences()
        {
            return new SettingsViewModel(preferences, session);
        }
        void OnNavigating(object sender, NavigatingCancelEventArgs arguments)
        {
            if (arguments.Content is MainMenuPage)
            {
                menuRequested = true;
                arguments.Cancel = true;
            }
        }
        void VerifyLogin(FrameworkElement control, Window window)
        {
            Frame frame = (Frame)control;
            MatchScreenTests.PumpUntil(() => frame.Content is LoginScreenPage loadedPage
                && loadedPage.IsLoaded);
            LoginScreenPage page = (LoginScreenPage)frame.Content;
            ((TextBox)page.FindName("loginTextBox")).Text = LoginIdentifier;
            ((PasswordInput)page.FindName("passwordInput")).Password = Password;
            using ModalDialogDriver dialogs = new ModalDialogDriver(
                ModalDialogDriver.ConfirmVerificationCode);
            Button submit = (Button)page.FindName("loginButton");
            try
            {
                dialogs.Submit(submit, () => submit.IsEnabled);

                verify(dialogs.LastMessage, menuRequested, session);
            }
            finally
            {
                frame.Navigating -= OnNavigating;
            }
        }
        WpfTestApplication.Current.VerifyLoadedControl(CreateLoginFrame, VerifyLogin);
    }
}
