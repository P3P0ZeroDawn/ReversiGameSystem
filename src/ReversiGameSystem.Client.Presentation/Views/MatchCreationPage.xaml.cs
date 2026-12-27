using System.Linq;
using System.ServiceModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Game;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Views;

public partial class MatchCreationPage : Page
{
    private readonly string? _guestName;
    private readonly MatchLobbyClient _client;
    private MatchCreationViewModel _viewModel;
    private readonly DialogService _dialogService = new DialogService(LocalizationManager.Instance);

    public MatchCreationPage() : this(null)
    {
    }

    public MatchCreationPage(string? guestName)
    {
        InitializeComponent();
        _guestName = guestName;
        _client = ClientRuntime.GetMatchLobbyClient(guestName != null);
        _viewModel = new MatchCreationViewModel(_client, ClientRuntime.CurrentSession);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        turnTimeTextBox.Text = TurnTimePolicy.DefaultSeconds.ToString();
        turnTimeTextBox.Focus();
        turnTimeTextBox.SelectAll();
    }

    private void OnTurnTimePreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = e.Text.Any(character => character < '0' || character > '9');
    }

    private async void OnCreateMatchClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.IsBusy)
        {
            return;
        }
        MatchCreationViewModel creation = _viewModel;
        IsEnabled = false;
        creationProgressIndicator.Tag = true;
        try
        {
            MatchStatus status = await creation.CreateMatch(turnTimeTextBox.Text);
            creationProgressIndicator.Tag = false;
            if (!CanApplyCreationResult(creation))
            {
                return;
            }
            if (status == MatchStatus.InvalidTurnDuration)
            {
                _dialogService.ShowWarning(this, "MatchCreation_InvalidTurnTimeTitle",
                    "MatchCreation_InvalidTurnTimeMessage");
                turnTimeTextBox.Focus();
                turnTimeTextBox.SelectAll();
            }
            else if (status == MatchStatus.Success)
            {
                NavigationService?.Navigate(new WaitingForOpponentPage(
                    _client, creation.ReadCreatedLobby(), _guestName));
            }
            else
            {
                _dialogService.ShowLobbyFailure(this, status, "MatchCreation");
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            creationProgressIndicator.Tag = false;
            ClientRuntime.Errors.RecordFailure(
                exception, nameof(MatchCreationViewModel.CreateMatch), LogLevel.Error);
            if (CanApplyCreationResult(creation))
            {
                _dialogService.ShowError(this, "MatchCreation_PersistenceErrorTitle",
                    "MatchCreation_PersistenceErrorMessage");
            }
        }
        finally
        {
            creationProgressIndicator.Tag = false;
            IsEnabled = true;
        }
    }

    private bool CanApplyCreationResult(MatchCreationViewModel creation)
    {
        return IsLoaded && ReferenceEquals(creation, _viewModel) && creation.IsCurrentSession;
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        _viewModel = new MatchCreationViewModel(_client, ClientRuntime.CurrentSession);
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        _viewModel.StopPreparingLobby();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        NavigateToMenu();
    }

    private async void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        await LanguageChangeService.ConfirmSelection((ComboBox)sender);
    }

    private void NavigateToMenu()
    {
        NavigationService?.Navigate(_guestName == null
            ? new MainMenuPage()
            : new MainMenuPage(_guestName));
    }
}
