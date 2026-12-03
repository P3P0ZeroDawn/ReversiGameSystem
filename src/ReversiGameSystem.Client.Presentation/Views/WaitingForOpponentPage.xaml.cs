using System;
using System.ServiceModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Views;

public partial class WaitingForOpponentPage : Page
{
    private const string ReconnectingKey = "Game_Reconnecting";
    private const string ServerConnectionFailedTitleKey =
        "AvailableMatches_ServerConnectionFailedTitle";
    private readonly GameplayClient _gameplayClient;
    private readonly MatchLobbyClient _lobbyClient;
    private readonly MatchLobbyViewModel _viewModel;
    private readonly string? _guestName;
    private readonly DialogService _dialogs =
        new DialogService(LocalizationManager.Instance);
    private readonly DispatcherTimer _keepalive = new DispatcherTimer();
    private bool _navigated;

    internal WaitingForOpponentPage(MatchLobbyClient client, LobbySnapshot lobby, string? guestName)
    {
        InitializeComponent();
        _lobbyClient = client;
        _gameplayClient = ClientRuntime.GetGameplayClient(guestName != null);
        _viewModel = new MatchLobbyViewModel(
            client, _gameplayClient, ClientRuntime.CurrentSession, lobby);
        _keepalive.Interval = _viewModel.PollingInterval;
        _guestName = guestName;
        matchCodeTextBlock.Text = lobby.MatchCode;
        UpdateTurnTimeText();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        _keepalive.Tick += OnKeepalive;
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        _viewModel.MatchStarted += OnMatchStarted;
        _viewModel.LobbyClosed += OnLobbyClosed;
        _viewModel.StartMonitoringLobby();
        _keepalive.Start();
        OnKeepalive(sender, args);
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        _keepalive.Stop();
        _viewModel.StopMonitoringLobby();
        _viewModel.MatchStarted -= OnMatchStarted;
        _viewModel.LobbyClosed -= OnLobbyClosed;
        _ = _lobbyClient.StopLobby();
    }

    private void OnMatchStarted()
    {
        Dispatcher.BeginInvoke(new Action(NavigateToGame));
    }

    private void NavigateToGame()
    {
        if (_navigated || !IsLoaded || !_viewModel.IsCurrentSession)
        {
            return;
        }
        _navigated = true;
        NavigationService?.Navigate(new GamePage(_gameplayClient,
            ClientRuntime.GetMatchChatClient(_guestName != null),
            _viewModel.Lobby.MatchId, _guestName));
    }

    private void OnLobbyClosed()
    {
        Dispatcher.BeginInvoke(new Action(ReturnToMenu));
    }

    private async void OnKeepalive(object? sender, EventArgs args)
    {
        try
        {
            MatchStatus status = await _viewModel.CheckLobbyConnection();
            if (_navigated || !IsLoaded || status == MatchStatus.SubmissionInProgress)
            {
                return;
            }
            RenderConnectionStatus();
            if (_viewModel.ShouldReturnToMenu)
            {
                ReturnToMenu();
            }
            else if (_viewModel.HasRecoveryExpired)
            {
                _keepalive.Stop();
                _dialogs.ShowError(this, ServerConnectionFailedTitleKey,
                    RemoteMatchMessages.GetMessageResourceKey(status, _guestName != null));
                ReturnToMenu();
            }
        }
        catch (FaultException<ReversiGameSystem.ServerProxy.ServiceFault> exception)
        {
            _keepalive.Stop();
            ReportLobbyFailure(exception, nameof(OnKeepalive));
        }
    }

    private void RenderConnectionStatus()
    {
        _keepalive.Interval = _viewModel.PollingInterval;
        modifySettingsButton.IsEnabled = !_viewModel.IsReconnecting;
        connectionStatusTextBlock.Text = _viewModel.IsReconnecting
            ? LocalizationManager.Instance[ReconnectingKey] : string.Empty;
        connectionStatusTextBlock.Visibility = _viewModel.IsReconnecting
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnPlayAgainstSystemClick(object sender, RoutedEventArgs args)
    {
        IsEnabled = false;
        try
        {
            MatchStatus status = await _viewModel.StartSystemMatch();
            if (status != MatchStatus.Success && IsLoaded && !_navigated)
            {
                _dialogs.ShowError(this, ServerConnectionFailedTitleKey,
                    RemoteMatchMessages.GetMessageResourceKey(status, _guestName != null));
            }
        }
        catch (FaultException<ReversiGameSystem.ServerProxy.ServiceFault> exception)
        {
            ReportLobbyFailure(exception, nameof(OnPlayAgainstSystemClick));
        }
        finally
        {
            IsEnabled = true;
        }
    }

    private async void OnModifySettingsClick(object sender, RoutedEventArgs args)
    {
        int selectedTurnDuration = _dialogs.SelectTurnDuration(this, _viewModel.Lobby.TurnDurationSeconds);
        if (selectedTurnDuration == _viewModel.Lobby.TurnDurationSeconds)
        {
            return;
        }

        IsEnabled = false;
        try
        {
            MatchStatus status = await _viewModel.ChangeTurnDuration(selectedTurnDuration);

            if (_navigated || !IsLoaded)
            {
                return;
            }

            if (status == MatchStatus.Success)
            {
                UpdateTurnTimeText();
                return;
            }

            _dialogs.ShowError(
                this,
                "MatchSettings_PersistenceErrorTitle",
                RemoteMatchMessages.GetMessageResourceKey(status, _guestName != null));
            if (status == MatchStatus.MatchNotWaiting)
            {
                ReturnToMenu();
            }
        }
        catch (FaultException<ReversiGameSystem.ServerProxy.ServiceFault> exception)
        {
            ReportLobbyFailure(exception, nameof(OnModifySettingsClick));
        }
        finally
        {
            IsEnabled = true;
        }
    }

    private async void OnCancelClick(object sender, RoutedEventArgs args)
    {
        IsEnabled = false;
        try
        {
            MatchStatus status = await _viewModel.CancelMatch();
            if (_navigated || !IsLoaded)
            {
                return;
            }
            if (status == MatchStatus.Success)
            {
                ReturnToMenu();
            }
            else
            {
                _dialogs.ShowError(this, "JoinMatch_PersistenceErrorTitle",
                    RemoteMatchMessages.GetMessageResourceKey(status, _guestName != null));
            }
        }
        catch (FaultException<ReversiGameSystem.ServerProxy.ServiceFault> exception)
        {
            ReportLobbyFailure(exception, nameof(OnCancelClick));
        }
        finally
        {
            IsEnabled = true;
        }
    }

    private void ReportLobbyFailure(Exception exception, string operation)
    {
        if (!_navigated && IsLoaded)
        {
            ClientRuntime.Errors.ReportOperationFailure(exception, operation);
        }
        else
        {
            ClientRuntime.Errors.RecordFailure(exception, operation, LogLevel.Error);
        }
    }

    private void ReturnToMenu()
    {
        if (_navigated || !IsLoaded)
        {
            return;
        }
        _navigated = true;
        NavigationService?.Navigate(_guestName == null
            ? new MainMenuPage() : new MainMenuPage(_guestName));
    }
    private async void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        await LanguageChangeService.ConfirmSelection((ComboBox)sender);
        if (_viewModel != null)
        {
            UpdateTurnTimeText();
            RenderConnectionStatus();
        }
    }
    private void UpdateTurnTimeText()
    {
        turnTimeTextBlock.Text = string.Format(
            LocalizationManager.Instance["WaitingForOpponent_TurnTimeFormat"],
            _viewModel.Lobby.TurnDurationSeconds);
    }
}
