using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Features.Profiles;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class PlayerProfileViewModelTests
{
    private const string EditedUsername = "ReplacementPlayer";
    private const int DialogInspectionMilliseconds = 10;
    private const int MaximumDialogInspections = 1500;

    [TestMethod]
    public async Task UsernameChange_Unavailable_RestoresEnteredText()
    {
        using ProfileHost host = new ProfileHost { RejectUsername = true };
        ClientSession session = CreateSession();
        PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, session);
        await profile.LoadProfile();

        (string RetriedUsername, string Message) observed =
            ObserveUsernameChange(profile, session, "en-US");

        Assert.AreEqual(EditedUsername, observed.RetriedUsername);
    }

    [TestMethod]
    [DataRow("en-US", "We couldn't confirm the username change.")]
    [DataRow("es-MX", "No pudimos confirmar el cambio de nombre.")]
    public async Task UsernameChange_TechnicalFailure_ShowsOperationMessage(
        string cultureName, string expectedPrefix)
    {
        using ProfileHost host = new ProfileHost { FailUsername = true };
        ClientSession session = CreateSession();
        PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, session);
        await profile.LoadProfile();

        (string RetriedUsername, string Message) observed =
            ObserveUsernameChange(profile, session, cultureName);

        StringAssert.StartsWith(observed.Message, expectedPrefix);
    }

    [TestMethod]
    public async Task UsernameChange_ReplyFailsAfterWrite_KeepsConfirmedSessionName()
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

        ObserveUsernameChange(profile, session, "en-US");

        Assert.AreEqual(expectedUsername, session.Username);
    }

    [TestMethod]
    [DataRow("en-US", "We couldn't reach the server to confirm the username change.")]
    [DataRow("es-MX",
        "No pudimos comunicarnos con el servidor para confirmar el cambio de nombre.")]
    public async Task UsernameChange_ConnectionFails_ShowsOperationMessage(
        string cultureName, string expectedPrefix)
    {
        using ProfileHost host = new ProfileHost();
        ClientSession session = CreateSession();
        PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, session);
        await profile.LoadProfile();
        host.StopServer();

        (string RetriedUsername, string Message) observed =
            ObserveUsernameChange(profile, session, cultureName);

        StringAssert.StartsWith(observed.Message, expectedPrefix);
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
    public async Task UsernameChange_Cancelled_DoesNotWriteUsername()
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
    public async Task UsernameChange_Cancelled_PreservesConfirmedUsername()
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
        PlayerProfileViewModel profile, ClientSession session, string cultureName)
    {
        string retriedUsername = string.Empty;
        string message = string.Empty;
        string previousCulture = LocalizationManager.Instance.CultureName;
        WpfTestApplication.Current.VerifyLoadedControl(
            () => new AccountInformationPage(profile,
                new AccountViewModel(ClientRuntime.AccountService, session)),
            (control, window) =>
            {
                LocalizationManager.Instance.CultureName = cultureName;
                Button changeName = (Button)control.FindName("modifyUsernameButton");
                DispatcherFrame pending = new DispatcherFrame();
                DispatcherTimer inspector = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(DialogInspectionMilliseconds)
                };
                bool submitted = false;
                int remainingInspections = MaximumDialogInspections;
                inspector.Tick += InspectDialogs;
                try
                {
                    inspector.Start();
                    changeName.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if (pending.Continue)
                    {
                        Dispatcher.PushFrame(pending);
                    }
                }
                finally
                {
                    inspector.Stop();
                    LocalizationManager.Instance.CultureName = previousCulture;
                }

                void InspectDialogs(object? sender, EventArgs args)
                {
                    remainingInspections--;
                    if (remainingInspections <= 0)
                    {
                        foreach (Window dialog in Application.Current.Windows
                            .Cast<Window>().ToArray())
                        {
                            if (dialog is TextInputDialogWindow or MessageDialogWindow)
                            {
                                dialog.Close();
                            }
                        }
                        pending.Continue = false;
                        return;
                    }
                    TextInputDialogWindow? input = Application.Current.Windows
                        .OfType<TextInputDialogWindow>().FirstOrDefault(dialog => dialog.IsVisible);
                    if (input != null)
                    {
                        TextBox username = (TextBox)input.FindName("inputTextBox");
                        if (!submitted)
                        {
                            username.Text = EditedUsername;
                            submitted = true;
                            ((Button)input.FindName("confirmButton"))
                                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        }
                        else
                        {
                            retriedUsername = username.Text;
                            input.Close();
                            pending.Continue = false;
                        }
                    }
                    MessageDialogWindow? alert = Application.Current.Windows
                        .OfType<MessageDialogWindow>().FirstOrDefault(dialog => dialog.IsVisible);
                    if (alert != null)
                    {
                        message = ((TextBlock)alert.FindName("dialogMessageTextBlock")).Text;
                        alert.Close();
                        control.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                            new Action(FinishWhenDialogsClosed));
                    }
                }

                void FinishWhenDialogsClosed()
                {
                    bool hasInput = Application.Current.Windows.OfType<TextInputDialogWindow>()
                        .Any(dialog => dialog.IsVisible);
                    if (!hasInput)
                    {
                        pending.Continue = false;
                    }
                }
            });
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
