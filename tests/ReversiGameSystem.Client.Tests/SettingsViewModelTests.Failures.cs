using System;
using System.IO;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Features.Preferences;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Preferences;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class SettingsViewModelTests
{
    [TestMethod]
    [DataRow(false, false, "es-MX")]
    [DataRow(true, false, "es-MX")]
    [DataRow(false, true, "es-MX")]
    [DataRow(true, true, "es-MX")]
    [DataRow(false, false, "en-US")]
    [DataRow(true, false, "en-US")]
    [DataRow(false, true, "en-US")]
    [DataRow(true, true, "en-US")]
    public void SettingsScreen_LoadFails_DescribesWhetherPreviousSettingsAreKept(
        bool connectionFailed, bool previousSettingsLoaded, string cultureName)
    {
        void VerifyWarning(SettingsPage page, ModalDialogDriver dialogs)
        {
            string key = connectionFailed ? "Settings_LoadPreferencesConnectionMessage"
                : "Settings_LoadPreferencesMessage";
            if (previousSettingsLoaded)
            {
                key += "WithPreviousSettings";
            }
            Assert.AreEqual(LocalizationManager.Instance[key], dialogs.LastMessage);
        }
        VerifySettingsFailure("Load", connectionFailed, cultureName, VerifyWarning,
            previousSettingsLoaded);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SettingsScreen_LoadFails_KeepsLanguageSelectorEnabled(bool connectionFailed)
    {
        void VerifyLanguage(SettingsPage page, ModalDialogDriver dialogs)
        {
            Assert.IsTrue(((ComboBox)page.FindName("languageComboBox")).IsEnabled);
        }
        VerifySettingsFailure("Load", connectionFailed, "en-US", VerifyLanguage);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SettingsScreen_LoadFails_HidesLoadingIndicator(bool connectionFailed)
    {
        void VerifyIndicator(SettingsPage page, ModalDialogDriver dialogs)
        {
            ContentControl indicator = (ContentControl)page.FindName("preferencesLoadingIndicator");
            Assert.IsFalse((bool)indicator.Tag);
        }
        VerifySettingsFailure("Load", connectionFailed, "en-US", VerifyIndicator);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SettingsScreen_LoadFails_DoesNotClaimBackgroundIsAbsent(bool connectionFailed)
    {
        void VerifyBackground(SettingsPage page, ModalDialogDriver dialogs)
        {
            TextBlock empty = (TextBlock)page.FindName("noBackgroundTextBlock");
            Assert.AreEqual(Visibility.Collapsed, empty.Visibility);
        }
        VerifySettingsFailure("Load", connectionFailed, "en-US", VerifyBackground);
    }

    [TestMethod]
    [DataRow("PieceStyle", false, "Settings_ChangePieceStyleMessage")]
    [DataRow("PieceStyle", true, "Settings_ChangePieceStyleConnectionMessage")]
    [DataRow("CustomBackground", false, "Settings_ChangeCustomBackgroundMessage")]
    [DataRow("CustomBackground", true, "Settings_ChangeCustomBackgroundConnectionMessage")]
    [DataRow("BackgroundImage", false, "BoardBackground_UpdateMessage")]
    [DataRow("BackgroundImage", true, "BoardBackground_UpdateConnectionMessage")]
    public void SettingsScreen_SaveFails_ShowsOperationWarning(
        string operation, bool connectionFailed, string messageKey)
    {
        void VerifyWarning(SettingsPage page, ModalDialogDriver dialogs)
        {
            Assert.AreEqual(LocalizationManager.Instance[messageKey], dialogs.LastMessage);
        }
        VerifySettingsFailure(operation, connectionFailed, "es-MX", VerifyWarning);
    }

    [TestMethod]
    [DataRow("PieceStyle", false)]
    [DataRow("PieceStyle", true)]
    [DataRow("CustomBackground", false)]
    [DataRow("CustomBackground", true)]
    public void SettingsScreen_SaveFails_RestoresPreviousSelection(
        string operation, bool connectionFailed)
    {
        void VerifySelection(SettingsPage page, ModalDialogDriver dialogs)
        {
            string controlName = operation == "PieceStyle"
                ? "profilePicturesCheckBox" : "customBackgroundCheckBox";
            Assert.IsFalse(((CheckBox)page.FindName(controlName)).IsChecked);
        }
        VerifySettingsFailure(operation, connectionFailed, "en-US", VerifySelection);
    }

    [TestMethod]
    [DataRow(false, "es-MX")]
    [DataRow(true, "es-MX")]
    [DataRow(false, "en-US")]
    [DataRow(true, "en-US")]
    public void SettingsScreen_BackgroundLoadFails_ShowsOneImageWarning(
        bool connectionFailed, string cultureName)
    {
        void VerifyWarning(SettingsPage page, ModalDialogDriver dialogs)
        {
            string key = connectionFailed ? "BoardBackground_LoadConnectionMessage"
                : "BoardBackground_LoadMessage";
            Assert.AreEqual((Message: LocalizationManager.Instance[key], Count: 1),
                (Message: dialogs.LastMessage, Count: dialogs.MessageCount));
        }
        VerifySettingsFailure("BackgroundLoad", connectionFailed, cultureName, VerifyWarning);
    }

    private static void VerifySettingsFailure(string operation, bool connectionFailed,
        string cultureName, Action<SettingsPage, ModalDialogDriver> verify,
        bool previousSettingsLoaded = false)
    {
        void VerifyScreen()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            string imagePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".jpg");
            localization.CultureName = cultureName;
            UserPreferencesState.Reset();
            FaultException<ServerProxy.ServiceFault> failure =
                new FaultException<ServerProxy.ServiceFault>(new ServerProxy.ServiceFault());
            ClientSession session = CreateSession();
            PreferencesClientFake client = new PreferencesClientFake
            {
                HasPreferences = previousSettingsLoaded
            };
            ConfigurePreferencesLoadFailure(client, operation, connectionFailed ? null : failure);
            SettingsViewModel model = new SettingsViewModel(client, session);
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close())
            {
                RespondToChoice = ConfirmBackground
            };
            try
            {
                WriteBackgroundJpeg(imagePath);
                dialogs.Perform(OpenSettings, () => !model.IsLoading && !model.IsSaving);
            }
            finally
            {
                File.Delete(imagePath);
                UserPreferencesState.Reset();
                localization.CultureName = previousCulture;
            }

            void OpenSettings()
            {
                WpfTestApplication.Current.VerifyLoadedControl(CreatePage, VerifyPage);
            }
            FrameworkElement CreatePage()
            {
                return new SettingsPage(model, SelectFile);
            }
            bool? SelectFile(OpenFileDialog picker, Window? owner)
            {
                picker.FileName = imagePath;
                return true;
            }
            void VerifyPage(FrameworkElement control, Window window)
            {
                SettingsPage page = (SettingsPage)control;
                if (operation != "Load" && operation != "BackgroundLoad")
                {
                    client.WriteStatus = PreferencesStatus.ServiceUnavailable;
                    client.WriteFailure = connectionFailed ? null : failure;
                    ChangeAppearance(page, operation);
                    MatchScreenTests.PumpUntil(() => dialogs.MessageCount > 0 && !model.IsSaving);
                }

                verify(page, dialogs);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyScreen);
    }

    private static void ConfigurePreferencesLoadFailure(PreferencesClientFake client,
        string operation, FaultException<ServerProxy.ServiceFault>? failure)
    {
        if (operation == "Load")
        {
            client.PendingLoad = failure == null
                ? Task.FromResult(PreferencesStatus.ServiceUnavailable)
                : Task.FromException<PreferencesStatus>(failure);
        }
        else if (operation == "BackgroundLoad")
        {
            client.BackgroundStatus = PreferencesStatus.ServiceUnavailable;
            client.BackgroundFailure = failure;
        }
    }

    private static void ChangeAppearance(SettingsPage page, string operation)
    {
        if (operation == "BackgroundImage")
        {
            ((Button)page.FindName("changeBackgroundButton"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return;
        }
        string controlName = operation == "PieceStyle"
            ? "profilePicturesCheckBox" : "customBackgroundCheckBox";
        CheckBox selection = (CheckBox)page.FindName(controlName);
        selection.SetCurrentValue(CheckBox.IsCheckedProperty, true);
        selection.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
    }

    private static void ConfirmBackground(Window dialog)
    {
        ((Button)dialog.FindName("confirmButton"))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}
