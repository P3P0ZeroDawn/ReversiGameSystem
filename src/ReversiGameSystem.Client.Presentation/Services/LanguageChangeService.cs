using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows.Controls;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Preferences;

namespace ReversiGameSystem.Services;

internal static class LanguageChangeService
{
    private const string ConfirmationTitleKey = "Common_ChangeLanguageTitle";
    private const string ConfirmationMessageKey = "Common_ChangeLanguageMessage";
    private const string PersistenceErrorTitleKey = "LanguageSettings_PersistenceErrorTitle";
    private const string LocalOnlyMessageKey = "LanguageSettings_LocalOnlyMessage";
    private const string NotAvailablePrefix = "LanguageSettings_NotAvailable";
    private const string ResourcesErrorPrefix = "LanguageSettings_ResourcesError";
    private const string TitleSuffix = "Title";
    private const string MessageSuffix = "Message";

    internal static async Task ConfirmSelection(ComboBox languageComboBox)
    {
        Features.Preferences.SettingsViewModel viewModel
            = new Features.Preferences.SettingsViewModel(
            ClientRuntime.PreferencesService, ClientRuntime.CurrentSession);
        await ConfirmSelection(languageComboBox, viewModel.ChangeLanguage);
    }

    internal static Task ConfirmSelection(ComboBox languageComboBox,
        Func<string, Task<PreferencesStatus>> changeLanguage)
    {
        return ConfirmSelection(languageComboBox, changeLanguage, LocalizationManager.Instance);
    }

    internal static async Task ConfirmSelection(ComboBox languageComboBox,
        Func<string, Task<PreferencesStatus>> changeLanguage, LocalizationManager localization)
    {
        if (localization.IsChangingCulture)
        {
            return;
        }
        string? selectedCulture = languageComboBox.SelectedValue as string;
        string currentCulture = localization.CultureName;
        if (selectedCulture == null || selectedCulture == currentCulture)
        {
            return;
        }
        DialogService dialogs = new DialogService(localization);
        if (!dialogs.Confirm(languageComboBox, ConfirmationTitleKey, ConfirmationMessageKey))
        {
            languageComboBox.SelectedValue = currentCulture;
            return;
        }

        bool applied = false;
        ClientSession session = ClientRuntime.CurrentSession;
        string? sessionToken = session.SessionToken;
        languageComboBox.SetCurrentValue(Control.IsEnabledProperty, false);
        try
        {
            PreferencesStatus saveStatus =
                await SaveLanguagePreference(changeLanguage, selectedCulture);
            if (sessionToken != ClientRuntime.CurrentSession.SessionToken
                || saveStatus is PreferencesStatus.OperationInProgress
                    or PreferencesStatus.InvalidSession)
            {
                return;
            }
            applied = ApplyLanguageResources(languageComboBox, selectedCulture, localization);
            if (applied)
            {
                ShowLanguagePersistenceWarning(languageComboBox, saveStatus, localization);
            }
        }
        finally
        {
            languageComboBox.SetCurrentValue(Control.IsEnabledProperty, true);
            if (!applied)
            {
                languageComboBox.SelectedValue = localization.CultureName;
            }
        }
    }

    private static void ShowLanguagePersistenceWarning(ComboBox languageComboBox,
        PreferencesStatus status, LocalizationManager localization)
    {
        if (status == PreferencesStatus.Success)
        {
            return;
        }
        string messageKey = status == PreferencesStatus.ServiceUnavailable
            ? "LanguageSettings_LocalOnlyConnectionMessage" : LocalOnlyMessageKey;
        DialogService dialogs = new DialogService(localization);
        dialogs.ShowWarning(languageComboBox, PersistenceErrorTitleKey, messageKey);
    }

    private static bool ApplyLanguageResources(ComboBox languageComboBox,
        string selectedCulture, LocalizationManager localization)
    {
        LanguageChangeResult status = localization.TrySetCulture(selectedCulture);
        bool applied = status == LanguageChangeResult.Success;
        if (!applied)
        {
            string prefix = status == LanguageChangeResult.NotAvailable
                ? NotAvailablePrefix : ResourcesErrorPrefix;
            DialogService dialogs = new DialogService(localization);
            dialogs.ShowError(languageComboBox, prefix + TitleSuffix, prefix + MessageSuffix);
        }
        return applied;
    }

    private static async Task<PreferencesStatus> SaveLanguagePreference(
        Func<string, Task<PreferencesStatus>> changeLanguage, string selectedCulture)
    {
        ClientSession session = ClientRuntime.CurrentSession;
        if (session.IsGuest || string.IsNullOrWhiteSpace(session.SessionToken))
        {
            return PreferencesStatus.Success;
        }
        PreferencesStatus status;
        try
        {
            status = await changeLanguage(selectedCulture);
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            ClientRuntime.Errors.RecordFailure(exception,
                nameof(Features.Preferences.SettingsViewModel.ChangeLanguage), LogLevel.Error);
            status = PreferencesStatus.MissingPreferences;
        }
        return status;
    }
}
