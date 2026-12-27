using System;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class MatchLobbyViewModelTests
{
    private const int ScreenOffscreenPosition = -20000;
    private const long ScreenAccountId = 7;
    private const int SessionLifetimeHours = 1;

    [TestMethod]
    public void ModifySettings_FailedSave_ReopensWithTheEnteredDuration()
    {
        void VerifyPendingDuration()
        {
            ClientRuntime.CurrentSession.StartAuthenticated(new AuthenticatedAccountSession(
                SessionToken, ScreenAccountId, "LobbyPlayer", "lobby@example.test", "en-US",
                DateTime.UtcNow.AddHours(SessionLifetimeHours)));
            using LobbyHost host = new LobbyHost { FailSettingsChange = true };
            WaitingForOpponentPage page = new WaitingForOpponentPage(host.Client,
                new LobbySnapshot(MatchId, "ABC234", InitialTurnSeconds), null);
            Window window = new Window
            {
                Content = page,
                ShowInTaskbar = false,
                Left = ScreenOffscreenPosition,
                Top = ScreenOffscreenPosition
            };
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            dialogs.RespondToChoice = SaveSettings;
            string enteredDuration = string.Empty;
            try
            {
                window.Show();
                MatchScreenTests.PumpUntil(() => page.IsLoaded);
                Button button = (Button)page.FindName("modifySettingsButton");
                dialogs.Submit(button, () => page.IsEnabled && dialogs.MessageCount == 1);
                dialogs.RespondToChoice = ReadPendingDuration;

                dialogs.Submit(button, () => enteredDuration.Length > 0);

                Assert.AreEqual(UpdatedTurnSeconds.ToString(), enteredDuration);
            }
            finally
            {
                window.Close();
                ClientRuntime.CurrentSession.Clear();
            }

            void SaveSettings(Window dialog)
            {
                ((TextBox)dialog.FindName("turnTimeTextBox")).Text = UpdatedTurnSeconds.ToString();
                ((Button)dialog.FindName("saveButton"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }

            void ReadPendingDuration(Window dialog)
            {
                enteredDuration = ((TextBox)dialog.FindName("turnTimeTextBox")).Text;
                dialog.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyPendingDuration);
    }

    [TestMethod]
    [DataRow("settings", "es-MX", "MatchSettings")]
    [DataRow("settings", "en-US", "MatchSettings")]
    [DataRow("cancel", "es-MX", "MatchCancellation")]
    [DataRow("cancel", "en-US", "MatchCancellation")]
    [DataRow("system", "es-MX", "SystemMatch")]
    [DataRow("system", "en-US", "SystemMatch")]
    public void LobbyAction_ServerFailure_ShowsOneSpecificMessageAndRestoresControls(
        string action, string cultureName, string prefix)
    {
        void VerifyFailure()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            localization.TrySetCulture(cultureName);
            ClientRuntime.CurrentSession.StartAuthenticated(new AuthenticatedAccountSession(
                SessionToken, ScreenAccountId, "LobbyPlayer", "lobby@example.test", cultureName,
                DateTime.UtcNow.AddHours(SessionLifetimeHours)));
            using LobbyHost host = new LobbyHost
            {
                FailSettingsChange = action == "settings",
                FailCancellation = action == "cancel",
                FailSystemMatch = action == "system"
            };
            WaitingForOpponentPage page = new WaitingForOpponentPage(host.Client,
                new LobbySnapshot(MatchId, "ABC234", InitialTurnSeconds), null);
            Window window = new Window
            {
                Content = page,
                ShowInTaskbar = false,
                Left = ScreenOffscreenPosition,
                Top = ScreenOffscreenPosition
            };
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            dialogs.RespondToChoice = SaveSettings;
            try
            {
                window.Show();
                MatchScreenTests.PumpUntil(() => page.IsLoaded);
                string buttonName = action switch
                {
                    "settings" => "modifySettingsButton",
                    "cancel" => "cancelButton",
                    _ => "playAgainstSystemButton"
                };
                Button button = (Button)page.FindName(buttonName);

                dialogs.Submit(button, () => page.IsEnabled && dialogs.MessageCount > 0);

                (string Message, int Notices, bool Enabled, bool Busy) expected =
                    (localization[prefix + "_PersistenceErrorMessage"], 1, true, false);
                Assert.AreEqual(expected, (dialogs.LastMessage, dialogs.MessageCount,
                    page.IsEnabled, ((ContentControl)page.FindName("lobbyProgressIndicator"))
                        .Tag is true));
            }
            finally
            {
                window.Close();
                ClientRuntime.CurrentSession.Clear();
                localization.TrySetCulture(previousCulture);
            }

            void SaveSettings(Window dialog)
            {
                ((TextBox)dialog.FindName("turnTimeTextBox")).Text = UpdatedTurnSeconds.ToString();
                ((Button)dialog.FindName("saveButton"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyFailure);
    }
}
