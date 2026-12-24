using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Features.Preferences;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Preferences;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class SettingsViewModelTests
{
    [TestMethod]
    public void SettingsScreen_RejectedSave_LeavesOneNoticeToGlobalSessionHandler()
    {
        const string SessionToken = "preferences-rejected-save";
        const long AccountId = 7;
        const int OffscreenPosition = -20000;
        void VerifyRejection()
        {
            ClientSession session = ClientRuntime.CurrentSession;
            session.StartAuthenticated(new AuthenticatedAccountSession(SessionToken, AccountId,
                "Player", "player@example.test", "en-US", DateTime.MaxValue));
            PreferencesClientFake client = new PreferencesClientFake
            {
                HasPreferences = true,
                WriteStatus = PreferencesStatus.InvalidSession
            };
            SettingsViewModel model = new SettingsViewModel(client, session);
            SettingsPage page = new SettingsPage(model, (_, _) => false);
            MainWindow window = new MainWindow
            {
                WindowState = WindowState.Normal,
                ShowInTaskbar = false,
                Left = OffscreenPosition,
                Top = OffscreenPosition
            };
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            try
            {
                window.Navigate(page);
                window.Show();
                MatchScreenTests.PumpUntil(() => page.IsLoaded && !model.IsLoading);

                dialogs.Perform(RejectSave,
                    () => window.Content is LoginScreenPage && dialogs.MessageCount > 0);
                DrainPreferencesDispatcher(page);

                Assert.AreEqual(1, dialogs.MessageCount);
            }
            finally
            {
                window.Close();
                session.Clear();
                UserPreferencesState.Reset();
            }

            void RejectSave()
            {
                FaultException<ServerProxy.SessionFault> rejection =
                    new FaultException<ServerProxy.SessionFault>(new ServerProxy.SessionFault
                    {
                        Reason = ServerProxy.SessionFailure.InvalidSession
                    });
                RemoteCall.ReportSessionRejection(rejection, SessionToken);
                CheckBox selection = (CheckBox)page.FindName("profilePicturesCheckBox");
                selection.SetCurrentValue(CheckBox.IsCheckedProperty, true);
                selection.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyRejection);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void SettingsScreen_PendingSave_KeepsIndicatorUntilCompletion(bool observePending)
    {
        TaskCompletionSource<PreferencesStatus> saving =
            new TaskCompletionSource<PreferencesStatus>();
        PreferencesClientFake client = new PreferencesClientFake
        {
            WriteStatus = PreferencesStatus.ServiceUnavailable,
            PendingWrite = saving.Task
        };
        SettingsViewModel model = new SettingsViewModel(client, CreateSession());
        FrameworkElement CreatePage()
        {
            return new SettingsPage(model, (_, _) => false);
        }
        void VerifyIndicator(FrameworkElement control, Window window)
        {
            SettingsPage page = (SettingsPage)control;
            ContentControl indicator = (ContentControl)page.FindName("preferencesLoadingIndicator");
            bool visible = false;
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            try
            {
                dialogs.Perform(ChangePieceStyle, () => !model.IsSaving);
                if (!observePending)
                {
                    visible = (bool)indicator.Tag;
                }

                Assert.AreEqual(observePending, visible);
            }
            finally
            {
                UserPreferencesState.Reset();
            }

            void ChangePieceStyle()
            {
                CheckBox selection = (CheckBox)page.FindName("profilePicturesCheckBox");
                selection.SetCurrentValue(CheckBox.IsCheckedProperty, true);
                selection.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                if (observePending)
                {
                    visible = (bool)indicator.Tag;
                }
                saving.SetResult(PreferencesStatus.ServiceUnavailable);
            }
        }
        WpfTestApplication.Current.VerifyLoadedControl(CreatePage, VerifyIndicator);
    }
}
