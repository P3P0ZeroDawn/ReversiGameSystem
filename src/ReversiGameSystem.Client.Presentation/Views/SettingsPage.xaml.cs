using System;
using System.IO;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using ReversiGameSystem.Features.Preferences;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Preferences;
using ReversiGameSystem.Profiles;
using ReversiGameSystem.Services;
using ReversiGameSystem.Validation;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Views;

public partial class SettingsPage : Page
{
    private const string LoadPreferencesPrefix = "Settings_LoadPreferences";
    private const string LoadBackgroundPrefix = "BoardBackground_Load";
    private const string PieceStylePrefix = "Settings_ChangePieceStyle";
    private const string CustomBackgroundPrefix = "Settings_ChangeCustomBackground";
    private const string BackgroundImagePrefix = "BoardBackground_Update";
    private const string TitleSuffix = "Title";
    private const string MessageSuffix = "Message";
    private const string ConnectionMessageSuffix = "ConnectionMessage";
    private const string PreviousSettingsSuffix = "WithPreviousSettings";

    private readonly DialogService _dialogService = new DialogService(LocalizationManager.Instance);
    private readonly SettingsViewModel _viewModel;
    private readonly Func<OpenFileDialog, Window?, bool?> _showFileDialog;

    public SettingsPage()
        : this(new SettingsViewModel(ClientRuntime.PreferencesService,
            ClientRuntime.CurrentSession), ShowFileDialog)
    {
    }

    internal SettingsPage(SettingsViewModel viewModel,
        Func<OpenFileDialog, Window?, bool?> showFileDialog)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _showFileDialog = showFileDialog ?? throw new ArgumentNullException(nameof(showFileDialog));
        InitializeComponent();
        DataContext = _viewModel;
        _viewModel.PropertyChanged += OnViewModelChanged;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        ClientRuntime.NetworkRecovered += OnNetworkRecovered;
        await LoadPreferences();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ClientRuntime.NetworkRecovered -= OnNetworkRecovered;
        _viewModel.PropertyChanged -= OnViewModelChanged;
    }

    private void OnNetworkRecovered()
    {
        async void ReloadRecoveredPreferences()
        {
            if (IsLoaded && _viewModel.IsCurrentSession())
            {
                await LoadPreferences();
            }
        }
        Dispatcher.BeginInvoke(new Action(ReloadRecoveredPreferences));
    }

    private async Task LoadPreferences()
    {
        try
        {
            PreferencesStatus status = await _viewModel.LoadPreferences();
            string resourcePrefix = _viewModel.IsBackgroundUnavailable
                ? LoadBackgroundPrefix : LoadPreferencesPrefix;
            ShowFailure(status, resourcePrefix);
        }
        catch (FaultException<Proxy.ServiceFault> exception)
        {
            string operation = _viewModel.IsBackgroundUnavailable
                ? nameof(IPlayerPreferencesClient.LoadBoardBackground)
                : nameof(SettingsViewModel.LoadPreferences);
            string resourcePrefix = _viewModel.IsBackgroundUnavailable
                ? LoadBackgroundPrefix : LoadPreferencesPrefix;
            ReportPreferencesFailure(exception, operation, resourcePrefix);
        }
    }

    private async void OnProfilePicturesPreferenceChanged(object sender, RoutedEventArgs e)
    {
        try
        {
            ShowFailure(await _viewModel.ChangePieceStyle(
                profilePicturesCheckBox.IsChecked == true), PieceStylePrefix);
        }
        catch (FaultException<Proxy.ServiceFault> exception)
        {
            ReportPreferencesFailure(exception, nameof(SettingsViewModel.ChangePieceStyle),
                PieceStylePrefix);
        }
        finally
        {
            BindingOperations.GetBindingExpression(profilePicturesCheckBox,
                CheckBox.IsCheckedProperty)
                ?.UpdateTarget();
        }
    }

    private async void OnCustomBackgroundPreferenceChanged(object sender, RoutedEventArgs e)
    {
        try
        {
            ShowFailure(await _viewModel.ChangeCustomBackground(
                customBackgroundCheckBox.IsChecked == true), CustomBackgroundPrefix);
        }
        catch (FaultException<Proxy.ServiceFault> exception)
        {
            ReportPreferencesFailure(exception, nameof(SettingsViewModel.ChangeCustomBackground),
                CustomBackgroundPrefix);
        }
        finally
        {
            BindingOperations.GetBindingExpression(customBackgroundCheckBox,
                CheckBox.IsCheckedProperty)
                ?.UpdateTarget();
        }
    }

    private async void OnChangeBackgroundClick(object sender, RoutedEventArgs e)
    {
        OpenFileDialog picker = new OpenFileDialog
        {
            Title = LocalizationManager.Instance["BoardBackground_SelectImageTitle"],
            Filter = LocalizationManager.Instance["BoardBackground_ImageFilterLabel"]
                + "|*.png;*.jpg;*.jpeg",
            CheckFileExists = true,
            Multiselect = false
        };
        Window? owner = Window.GetWindow(this);
        bool? selected = _showFileDialog(picker, owner);
        if (selected != true)
        {
            return;
        }
        if (BoardBackgroundPolicy.CreatePreview(picker.FileName) == null)
        {
            ShowInvalidImage();
            return;
        }
        if (!_dialogService.Confirm(this,
            "BoardBackground_ConfirmationTitle", "BoardBackground_ConfirmationMessage"))
        {
            return;
        }
        PlayerImageContent image;
        try
        {
            image = await PlayerImageService.ReadImageFile(picker.FileName);
        }
        catch (IOException exception)
        {
            ShowImageReadFailure(exception);
            return;
        }
        catch (UnauthorizedAccessException exception)
        {
            ShowImageReadFailure(exception);
            return;
        }
        try
        {
            PreferencesStatus status = await _viewModel.ChangeBoardBackground(image);
            if (!IsLoaded || !_viewModel.IsCurrentSession())
            {
                return;
            }
            ShowFailure(status, BackgroundImagePrefix);
            if (status == PreferencesStatus.Success)
            {
                _dialogService.ShowInformation(this,
                    "BoardBackground_SuccessTitle", "BoardBackground_SuccessMessage");
            }
        }
        catch (FaultException<Proxy.ServiceFault> exception)
        {
            ReportPreferencesFailure(exception, nameof(SettingsViewModel.ChangeBoardBackground),
                BackgroundImagePrefix);
        }
    }

    private void ReportPreferencesFailure(FaultException<Proxy.ServiceFault> exception,
        string operation, string resourcePrefix)
    {
        ClientRuntime.Errors.RecordFailure(exception, operation, LogLevel.Error);
        if (IsLoaded && _viewModel.IsCurrentSession())
        {
            ShowPreferencesError(resourcePrefix, false);
        }
    }

    private void ShowImageReadFailure(Exception exception)
    {
        ClientRuntime.Errors.RecordFailure(exception,
            nameof(PlayerImageService.ReadImageFile), LogLevel.Warning);
        if (IsLoaded && _viewModel.IsCurrentSession())
        {
            _dialogService.ShowError(this,
                "BoardBackground_ReadErrorTitle", "BoardBackground_ReadErrorMessage");
        }
    }

    private static bool? ShowFileDialog(OpenFileDialog picker, Window? owner)
    {
        return owner == null ? picker.ShowDialog() : picker.ShowDialog(owner);
    }

    private void ShowInvalidImage()
    {
        _dialogService.ShowWarning(this,
            "BoardBackground_ImageNotSupportedTitle", "BoardBackground_ImageNotSupportedMessage");
    }

    private void ShowFailure(PreferencesStatus status, string resourcePrefix)
    {
        if (!IsLoaded || !_viewModel.IsCurrentSession()
            || status is PreferencesStatus.Success or PreferencesStatus.OperationInProgress
                or PreferencesStatus.InvalidSession)
        {
            return;
        }
        resourcePrefix = status switch
        {
            PreferencesStatus.InvalidImage => "BoardBackground_ImageNotSupported",
            PreferencesStatus.InactiveAccount => "LoginScreen_AccountInactive",
            PreferencesStatus.InvalidLocale => "LanguageSettings_NotAvailable",
            PreferencesStatus.InvalidPieceStyle or PreferencesStatus.InvalidTimeZone =>
                "Settings_UnsupportedOptions",
            PreferencesStatus.MissingPreferences => "Settings_MissingPreferences",
            _ => resourcePrefix
        };
        ShowPreferencesError(resourcePrefix, status == PreferencesStatus.ServiceUnavailable);
    }

    private void ShowPreferencesError(string resourcePrefix, bool connectionFailed)
    {
        string messageKey = resourcePrefix
            + (connectionFailed ? ConnectionMessageSuffix : MessageSuffix);
        if (resourcePrefix == LoadPreferencesPrefix && _viewModel.IsLoaded)
        {
            messageKey += PreviousSettingsSuffix;
        }
        _dialogService.ShowError(this, resourcePrefix + TitleSuffix, messageKey);
    }

    private void OnViewModelChanged(object? sender,
        System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_viewModel.IsSaving)
        {
            preferencesLoadingIndicator.SetBinding(ContentControl.ContentProperty,
                new Binding("[Common_Saving]") { Source = LocalizationManager.Instance });
        }
        else if (_viewModel.IsLoading)
        {
            _dialogService.ShowQueryLoading(preferencesLoadingIndicator, _viewModel.IsLoaded);
        }
        preferencesLoadingIndicator.Tag = _viewModel.IsLoading || _viewModel.IsSaving;
        bool hasPreview = _viewModel.BackgroundPreview != null;
        backgroundPreviewImage.Visibility = hasPreview ? Visibility.Visible : Visibility.Collapsed;
        backgroundMaskImage.Visibility = hasPreview ? Visibility.Visible : Visibility.Collapsed;
        noBackgroundTextBlock.Visibility = _viewModel.HasLoadedBackground && !hasPreview
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnBackToMenuClick(object sender, RoutedEventArgs e)
    {
        NavigationService?.Navigate(new MainMenuPage());
    }

    private async void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext == _viewModel && _viewModel.CanChangeLanguage)
        {
            await LanguageChangeService.ConfirmSelection((ComboBox)sender,
                _viewModel.ChangeLanguage);
        }
    }
}
