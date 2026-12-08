using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Features.Profiles;
using ReversiGameSystem.Profiles;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class AccountViewModelTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AccountDeactivation_Cancelled_DoesNotSubmitDeactivation(bool confirmFirstStep)
    {
        AccountClientStub accounts = new AccountClientStub();
        ClientSession session = CreateSession();

        VerifyDeactivationCancellation(accounts, session, confirmFirstStep);

        Assert.AreEqual(0, accounts.OperationCalls);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AccountDeactivation_Cancelled_PreservesSession(bool confirmFirstStep)
    {
        AccountClientStub accounts = new AccountClientStub();
        ClientSession session = CreateSession();
        string? expectedToken = session.SessionToken;

        VerifyDeactivationCancellation(accounts, session, confirmFirstStep);

        Assert.AreEqual(expectedToken, session.SessionToken);
    }

    private static void VerifyDeactivationCancellation(
        AccountClientStub accounts, ClientSession session, bool confirmFirstStep)
    {
        void VerifyScreen()
        {
            PlayerProfileClient profiles = new PlayerProfileClient(
                session.SessionToken!, NullLogger<PlayerProfileClient>.Instance);
            PlayerProfileViewModel profile = new PlayerProfileViewModel(profiles, session);
            AccountViewModel account = new AccountViewModel(accounts, session);
            AccountInformationPage page = new AccountInformationPage(profile, account);
            Button deactivate = (Button)page.FindName("deactivateAccountButton");
            page.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                new Action(CancelConfirmation));
            try
            {
                deactivate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            finally
            {
                profile.CloseProfile();
            }

            void CancelConfirmation()
            {
                ConfirmationDialogWindow dialog = Application.Current.Windows
                    .OfType<ConfirmationDialogWindow>().Single(window => window.IsVisible);
                string buttonName = confirmFirstStep ? "confirmButton" : "cancelButton";
                if (confirmFirstStep)
                {
                    page.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                        new Action(CancelPassword));
                }
                Button confirmation = (Button)dialog.FindName(buttonName);
                confirmation.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }

            void CancelPassword()
            {
                CurrentPasswordDialogWindow dialog = Application.Current.Windows
                    .OfType<CurrentPasswordDialogWindow>().Single(window => window.IsVisible);
                Button cancel = (Button)dialog.FindName("cancelButton");
                cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }

        WpfTestApplication.Current.VerifyScreen(VerifyScreen);
    }
}
