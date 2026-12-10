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
            ShowFailure(await _viewModel.LoadPreferences());
        }
        catch (FaultException<Proxy.ServiceFault> exception)
        {
            ReportPreferencesFailure(exception, nameof(SettingsViewModel.LoadPreferences),
                "Settings_LoadErrorMessage");
        }
    }

    private async void OnProfilePicturesPreferenceChanged(object sender, RoutedEventArgs e)
    {
        try
        {
            ShowFailure(await _viewModel.ChangePieceStyle(
                profilePicturesCheckBox.IsChecked == true));
        }
        catch (FaultException<Proxy.ServiceFault> exception)
        {
            ReportPreferencesFailure(exception, nameof(SettingsViewModel.ChangePieceStyle),
                "Settings_SaveErrorMessage");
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
                customBackgroundCheckBox.IsChecked == true));
        }
        catch (FaultException<Proxy.ServiceFault> exception)
        {
            ReportPreferencesFailure(exception, nameof(SettingsViewModel.ChangeCustomBackground),
                "Settings_SaveErrorMessage");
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
        catch (IOException)
        {
            ShowInvalidImage();
            return;
        }
        catch (UnauthorizedAccessException)
        {
            ShowInvalidImage();
            return;
        }
        try
        {
            PreferencesStatus status = await _viewModel.ChangeBoardBackground(image);
            if (!IsLoaded || !_viewModel.IsCurrentSession())
            {
                return;
            }
            ShowFailure(status);
            if (status == PreferencesStatus.Success)
            {
                _dialogService.ShowInformation(this,
                    "BoardBackground_SuccessTitle", "BoardBackground_SuccessMessage");
            }
        }
        catch (FaultException<Proxy.ServiceFault> exception)
        {
            ReportPreferencesFailure(exception, nameof(SettingsViewModel.ChangeBoardBackground),
                "BoardBackground_UpdateErrorMessage");
        }
    }

    private void ReportPreferencesFailure(FaultException<Proxy.ServiceFault> exception,
        string operation, string messageKey)
    {
        if (IsLoaded && _viewModel.IsCurrentSession())
        {
            ClientRuntime.Errors.ReportOperationFailure(exception, operation, messageKey);
        }
        else
        {
            ClientRuntime.Errors.RecordFailure(exception, operation, LogLevel.Error);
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

    private void ShowFailure(PreferencesStatus status)
    {
        if (!IsLoaded || !_viewModel.IsCurrentSession())
        {
            return;
        }
        if (status != PreferencesStatus.Success && status != PreferencesStatus.OperationInProgress)
        {
            string prefix = status == PreferencesStatus.ServiceUnavailable
                ? "Settings_ServerConnectionFailed" : "Settings_PersistenceError";
            _dialogService.ShowError(this, prefix + "Title", prefix + "Message");
        }
    }

    private void OnViewModelChanged(object? sender,
        System.ComponentModel.PropertyChangedEventArgs e)
    {
        bool hasPreview = _viewModel.BackgroundPreview != null;
        backgroundPreviewImage.Visibility = hasPreview ? Visibility.Visible : Visibility.Collapsed;
        backgroundMaskImage.Visibility = hasPreview ? Visibility.Visible : Visibility.Collapsed;
        noBackgroundTextBlock.Visibility = hasPreview ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnBackToMenuClick(object sender, RoutedEventArgs e)
    {
        NavigationService?.Navigate(new MainMenuPage());
    }

    private async void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext == _viewModel && _viewModel.CanEdit)
        {
            await LanguageChangeService.ConfirmSelection((ComboBox)sender,
                _viewModel.ChangeLanguage);
        }
    }
}
