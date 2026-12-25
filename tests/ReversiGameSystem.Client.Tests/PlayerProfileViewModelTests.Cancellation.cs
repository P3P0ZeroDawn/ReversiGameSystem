using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Features.Profiles;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class PlayerProfileViewModelTests
{
    private const string EditedUsername = "ReplacementPlayer";

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Profile_ExplicitQueryFailure_ShowsOneAlert(bool statisticsRequested)
    {
        VerifyFailedProfileQuery(statisticsRequested, (_, notices) => Assert.AreEqual(1, notices));
    }

    [TestMethod]
    [DataRow(false, "profileStatusTextBlock")]
    [DataRow(true, "statisticsStatusTextBlock")]
    public void Profile_ExplicitQueryFailure_DoesNotRepeatAlertInPanel(
        bool statisticsRequested, string controlName)
    {
        void VerifyState(AccountInformationPage page, int _)
        {
            Assert.IsNull(page.FindName(controlName));
        }
        VerifyFailedProfileQuery(statisticsRequested, VerifyState);
    }

    private static void VerifyFailedProfileQuery(bool statisticsRequested,
        Action<AccountInformationPage, int> verify)
    {
        void VerifyAlert()
        {
            using ProfileHost host = new ProfileHost { FailProfile = !statisticsRequested };
            ClientSession session = ClientRuntime.CurrentSession;
            session.StartAuthenticated(new AuthenticatedAccountSession(
                Token, OwnAccountId, "Local", "local@example.test", "en-US", DateTime.MaxValue));
            PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, session);
            AccountViewModel account = new AccountViewModel(ClientRuntime.AccountService, session);
            AccountInformationPage page = new AccountInformationPage(profile, account);
            Window window = new Window { Content = page, ShowInTaskbar = false };
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            try
            {
                dialogs.Perform(window.Show, () => statisticsRequested
                    ? profile.IsReady && !profile.IsBusy : dialogs.MessageCount > 0);
                int notices = dialogs.MessageCount;
                if (statisticsRequested)
                {
                    host.FailProfile = true;
                    PlayerStatisticsControl statistics =
                        (PlayerStatisticsControl)page.FindName("playerStatisticsControl");
                    Button consult = (Button)statistics.FindName("showStatisticsButton");
                    using ModalDialogDriver statisticsDialogs =
                        new ModalDialogDriver(dialog => dialog.Close());
                    statisticsDialogs.Submit(consult, () => statisticsDialogs.MessageCount > 0);
                    notices += statisticsDialogs.MessageCount;
                }

                verify(page, notices);
            }
            finally
            {
                window.Close();
                session.Clear();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyAlert);
    }

    [TestMethod]
    public async Task ChangeUsername_Unavailable_RestoresEnteredText()
    {
        using ProfileHost host = new ProfileHost { RejectUsername = true };
        ClientSession session = CreateSession();
        PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, session);
        await profile.LoadProfile();

        (string RetriedUsername, string Message) observed =
            ObserveUsernameChange(profile, session, "en-US", shouldReopenDialog: true);

        Assert.AreEqual(EditedUsername, observed.RetriedUsername);
    }

    [TestMethod]
    [DataRow("en-US", "The server had a problem changing your username.")]
    [DataRow("es-MX", "El servidor tuvo un problema al cambiar tu nombre.")]
    public async Task ChangeUsername_TechnicalFailure_ShowsOperationMessage(
        string cultureName, string expectedPrefix)
    {
        using ProfileHost host = new ProfileHost { FailUsername = true };
        ClientSession session = CreateSession();
        PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, session);
        await profile.LoadProfile();

        (string RetriedUsername, string Message) observed =
            ObserveUsernameChange(profile, session, cultureName, shouldReopenDialog: false);

        Assert.StartsWith(expectedPrefix, observed.Message);
    }

    [TestMethod]
    public async Task ChangeUsername_ReplyFailsAfterWrite_KeepsConfirmedSessionName()
    {
        using ProfileHost host = new ProfileHost
        {
            FailUsername = true,
            PersistUsernameBeforeFailure = true
        };
        ClientSession session = CreateSession();
        string expectedUsername = session.Username!;
        PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, session);
        await profile.LoadProfile();

        ObserveUsernameChange(profile, session, "en-US", shouldReopenDialog: false);

        Assert.AreEqual(expectedUsername, session.Username);
    }

    [TestMethod]
    [DataRow("en-US", "The server could not be reached while changing your username.")]
    [DataRow("es-MX",
        "No se pudo contactar con el servidor al cambiar tu nombre.")]
    public async Task ChangeUsername_ConnectionFails_ShowsOperationMessage(
        string cultureName, string expectedPrefix)
    {
        using ProfileHost host = new ProfileHost();
        ClientSession session = CreateSession();
        PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, session);
        await profile.LoadProfile();
        host.StopServer();

        (string RetriedUsername, string Message) observed =
            ObserveUsernameChange(profile, session, cultureName, shouldReopenDialog: false);

        Assert.StartsWith(expectedPrefix, observed.Message);
    }

    [TestMethod]
    public void Statistics_ConsultationClick_RaisesReloadRequest()
    {
        void VerifyConsultation()
        {
            PlayerStatisticsControl statistics = new PlayerStatisticsControl();
            int requests = 0;
            statistics.StatisticsRequested += (_, _) => { requests++; };

            Button consult = (Button)statistics.FindName("showStatisticsButton");
            consult.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.AreEqual(1, requests);
        }
        WpfTestApplication.Current.VerifyScreen(VerifyConsultation);
    }

    [TestMethod]
    public void Statistics_NotLoaded_LeavesConsultationButtonEnabled()
    {
        void VerifyButton()
        {
            PlayerStatisticsControl statistics = new PlayerStatisticsControl();

            statistics.ClearStatistics();
            Button consult = (Button)statistics.FindName("showStatisticsButton");

            Assert.IsTrue(consult.IsEnabled);
        }
        WpfTestApplication.Current.VerifyScreen(VerifyButton);
    }

    [TestMethod]
    public async Task ChangeUsername_Cancelled_DoesNotWriteUsername()
    {
        using ProfileHost host = new ProfileHost();
        ClientSession session = CreateSession();
        PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, session);
        await profile.LoadProfile();

        VerifyUsernameCancellation(profile, session);

        try
        {
            Assert.AreEqual(0, host.UsernameWrites);
        }
        finally
        {
            profile.CloseProfile();
        }
    }

    [TestMethod]
    public async Task ChangeUsername_Cancelled_PreservesConfirmedUsername()
    {
        using ProfileHost host = new ProfileHost();
        ClientSession session = CreateSession();
        PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, session);
        await profile.LoadProfile();
        string expectedUsername = profile.Username;

        VerifyUsernameCancellation(profile, session);

        try
        {
            Assert.AreEqual(expectedUsername, profile.Username);
        }
        finally
        {
            profile.CloseProfile();
        }
    }

    private static (string RetriedUsername, string Message) ObserveUsernameChange(
        PlayerProfileViewModel profile, ClientSession session, string cultureName,
        bool shouldReopenDialog)
    {
        string retriedUsername = string.Empty;
        string message = string.Empty;
        string previousCulture = LocalizationManager.Instance.CultureName;
        WpfTestApplication.Current.VerifyLoadedControl(
            () => new AccountInformationPage(profile,
                new AccountViewModel(ClientRuntime.AccountService, session)),
            VerifyUsernameDialog);

        void VerifyUsernameDialog(FrameworkElement control, Window window)
        {
            bool submitted = false;
            bool retryObserved = false;
            using ModalDialogDriver dialogs = new ModalDialogDriver(AnswerUsername);

            try
            {
                LocalizationManager.Instance.CultureName = cultureName;
                Button changeName = (Button)control.FindName("modifyUsernameButton");
                dialogs.Submit(changeName, HasFinished);
                message = dialogs.LastMessage;
            }
            finally
            {
                LocalizationManager.Instance.CultureName = previousCulture;
            }

            void AnswerUsername(TextInputDialogWindow dialog)
            {
                TextBox username = (TextBox)dialog.FindName("inputTextBox");
                if (!submitted)
                {
                    username.Text = EditedUsername;
                    submitted = true;
                    ((Button)dialog.FindName("confirmButton"))
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    return;
                }

                retriedUsername = username.Text;
                retryObserved = true;
                dialog.Close();
            }

            bool HasFinished()
            {
                return shouldReopenDialog
                    ? retryObserved
                    : !string.IsNullOrEmpty(dialogs.LastMessage);
            }
        }
        return (retriedUsername, message);
    }

    private static void VerifyUsernameCancellation(
        PlayerProfileViewModel profile, ClientSession session)
    {
        void VerifyScreen()
        {
            AccountViewModel account = new AccountViewModel(ClientRuntime.AccountService, session);
            AccountInformationPage page = new AccountInformationPage(profile, account);
            Button changeUsername = (Button)page.FindName("modifyUsernameButton");
            page.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Cancel));

            changeUsername.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            void Cancel()
            {
                TextInputDialogWindow dialog = Application.Current.Windows
                    .OfType<TextInputDialogWindow>().Single(window => window.IsVisible);
                TextBox username = (TextBox)dialog.FindName("inputTextBox");
                username.Text = EditedUsername;
                Button cancel = (Button)dialog.FindName("cancelButton");
                cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }

        WpfTestApplication.Current.VerifyScreen(VerifyScreen);
    }
}
