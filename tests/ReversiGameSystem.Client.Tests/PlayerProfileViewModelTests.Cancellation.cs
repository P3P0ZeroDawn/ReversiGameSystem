using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Features.Profiles;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class PlayerProfileViewModelTests
{
    private const string EditedUsername = "ReplacementPlayer";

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
