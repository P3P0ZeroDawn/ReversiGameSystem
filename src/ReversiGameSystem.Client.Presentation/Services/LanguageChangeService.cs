using System;
using System.Threading.Tasks;
using System.Windows.Controls;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Preferences;

namespace ReversiGameSystem.Services;

internal static class LanguageChangeService
{
    private const string ConfirmationTitleKey = "Common_ChangeLanguageTitle";
    private const string ConfirmationMessageKey = "Common_ChangeLanguageMessage";
    private const string PersistenceErrorTitleKey = "LanguageSettings_PersistenceErrorTitle";
    private const string PersistenceErrorMessageKey = "LanguageSettings_PersistenceErrorMessage";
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
        languageComboBox.IsEnabled = false;
        try
        {
            if (!session.IsGuest && sessionToken != null
                && !string.IsNullOrWhiteSpace(sessionToken))
            {
                PreferencesStatus status = await changeLanguage(selectedCulture);
                if (sessionToken != ClientRuntime.CurrentSession.SessionToken)
                {
                    return;
                }
                if (status == PreferencesStatus.OperationInProgress)
                {
                    return;
                }
                if (status != PreferencesStatus.Success)
                {
                    dialogs.ShowError(languageComboBox,
                        PersistenceErrorTitleKey, PersistenceErrorMessageKey);
                    return;
                }
            }

            LanguageChangeResult languageStatus = localization.TrySetCulture(selectedCulture);
            applied = languageStatus == LanguageChangeResult.Success;
            if (!applied)
            {
                string prefix = languageStatus == LanguageChangeResult.NotAvailable
                    ? NotAvailablePrefix : ResourcesErrorPrefix;
                dialogs.ShowError(languageComboBox, prefix + TitleSuffix, prefix + MessageSuffix);
            }
        }
        catch (Exception exception) when (RemoteCall.IsDeclaredFault(exception))
        {
            if (languageComboBox.IsLoaded
                && sessionToken == ClientRuntime.CurrentSession.SessionToken)
            {
                ClientRuntime.Errors.ReportOperationFailure(exception,
                    nameof(LanguageChangeService),
                    "LanguageSettings_UnconfirmedChangeMessage");
            }
            else
            {
                ClientRuntime.Errors.RecordFailure(exception, nameof(LanguageChangeService),
                    LogLevel.Error);
            }
        }
        finally
        {
            languageComboBox.IsEnabled = true;
            if (!applied)
            {
                languageComboBox.SelectedValue = localization.CultureName;
            }
        }
    }
}
