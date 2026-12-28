using System;
using System.ServiceModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Accounts;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Views;

public partial class WaitingForOpponentPage : Page
{
    private const string ReconnectingKey = "WaitingForOpponent_Reconnecting";
    private const string LobbyClosedTitleKey = "WaitingForOpponent_LobbyClosedTitle";
    private const string LobbyClosedMessageKey = "WaitingForOpponent_LobbyClosedMessage";
    private const string SystemMatchPrefix = "SystemMatch";
    private const string MatchSettingsPrefix = "MatchSettings";
    private const string CancellationPrefix = "MatchCancellation";
    private readonly IAccountClient _accounts;
    private readonly GameplayClient _gameplayClient;
    private readonly MatchLobbyClient _lobbyClient;
    private readonly MatchLobbyViewModel _viewModel;
    private readonly string? _guestName;
    private readonly DialogService _dialogs =
        new DialogService(LocalizationManager.Instance);
    private bool _navigated;
    private bool _terminalNoticeShown;
    private int? _pendingTurnDuration;

    internal WaitingForOpponentPage(MatchLobbyClient client, LobbySnapshot lobby, string? guestName,
        IAccountClient? accounts = null)
    {
        InitializeComponent();
        _lobbyClient = client;
        _accounts = accounts ?? ClientRuntime.AccountService;
        _gameplayClient = ClientRuntime.GetGameplayClient(guestName != null);
        _viewModel = new MatchLobbyViewModel(
            client, _gameplayClient, ClientRuntime.CurrentSession, lobby);
        _guestName = guestName;
        matchCodeTextBlock.Text = lobby.MatchCode;
        UpdateTurnTimeText();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private bool CanShowLobbyFeedback
    {
        get
        {
            return !_navigated && !_terminalNoticeShown && IsLoaded && _viewModel.IsCurrentSession;
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _viewModel.MatchStarted += OnMatchStarted;
        _viewModel.LobbyClosed += OnLobbyClosed;
        _viewModel.ConnectionStatusChanged += OnConnectionStatusChanged;
        _viewModel.StartMonitoringLobby();
        RenderConnectionStatus();
        await TrackInvitationEmail();
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        _invitationTracking?.Cancel();
        _viewModel.StopMonitoringLobby();
        _viewModel.MatchStarted -= OnMatchStarted;
        _viewModel.LobbyClosed -= OnLobbyClosed;
        _viewModel.ConnectionStatusChanged -= OnConnectionStatusChanged;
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
        _invitationTracking?.Cancel();
        _navigated = true;
        NavigationService?.Navigate(new GamePage(_gameplayClient,
            ClientRuntime.GetMatchChatClient(_guestName != null),
            _viewModel.Lobby.MatchId, _guestName));
    }

    private void OnLobbyClosed()
    {
        Dispatcher.BeginInvoke(new Action(HandleLobbyClosed));
    }

    private void HandleLobbyClosed()
    {
        if (!CanShowLobbyFeedback)
        {
            return;
        }

        _invitationTracking?.Cancel();
        _terminalNoticeShown = true;
        _dialogs.ShowInformation(this, LobbyClosedTitleKey, LobbyClosedMessageKey);
        ReturnToMenu();
    }

    private void OnConnectionStatusChanged()
    {
        Dispatcher.BeginInvoke(new Action(ApplyConnectionStatus));
    }

    private void ApplyConnectionStatus()
    {
        if (_navigated || !IsLoaded || !_viewModel.IsCurrentSession)
        {
            return;
        }

        RenderConnectionStatus();
        UpdateTurnTimeText();
        if (_viewModel.ShouldReturnToMenu)
        {
            ReturnToMenu();
        }
        else if (_viewModel.HasRecoveryExpired && !_terminalNoticeShown)
        {
            _invitationTracking?.Cancel();
            _terminalNoticeShown = true;
            string messageKey = _viewModel.HasRecoveryConnectionFailure
                ? "WaitingForOpponent_RecoveryConnectionMessage"
                : "WaitingForOpponent_RecoveryServerMessage";
            _dialogs.ShowError(this, "WaitingForOpponent_RecoveryFailedTitle", messageKey);
            ReturnToMenu();
        }
    }

    private void RenderConnectionStatus()
    {
        modifySettingsButton.IsEnabled = !_viewModel.IsReconnecting;
        connectionStatusTextBlock.Text = _viewModel.IsReconnecting
            ? LocalizationManager.Instance[ReconnectingKey] : string.Empty;
        connectionStatusTextBlock.Visibility = _viewModel.IsReconnecting
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnPlayAgainstSystemClick(object sender, RoutedEventArgs args)
    {
        if (!CanShowLobbyFeedback)
        {
            return;
        }
        BeginLobbyAction("Common_Starting");
        try
        {
            MatchStatus status = await _viewModel.StartSystemMatch();
            if (status != MatchStatus.Success && CanShowLobbyFeedback)
            {
                lobbyProgressIndicator.Tag = false;
                _dialogs.ShowLobbyFailure(this, status, SystemMatchPrefix);
            }
        }
        catch (FaultException<ReversiGameSystem.ServerProxy.ServiceFault> exception)
        {
            ReportLobbyFailure(exception, nameof(MatchLobbyViewModel.StartSystemMatch),
                SystemMatchPrefix);
        }
        finally
        {
            EndLobbyAction();
        }
    }

    private async void OnModifySettingsClick(object sender, RoutedEventArgs args)
    {
        if (!CanShowLobbyFeedback || !_dialogs.TrySelectTurnDuration(this,
            _pendingTurnDuration ?? _viewModel.Lobby.TurnDurationSeconds,
            out int selectedTurnDuration) || !CanShowLobbyFeedback)
        {
            return;
        }
        if (selectedTurnDuration == _viewModel.Lobby.TurnDurationSeconds)
        {
            _pendingTurnDuration = null;
            return;
        }
        _pendingTurnDuration = selectedTurnDuration;
        BeginLobbyAction("Common_Saving");
        try
        {
            MatchStatus status = await _viewModel.ChangeTurnDuration(selectedTurnDuration);
            lobbyProgressIndicator.Tag = false;

            if (!CanShowLobbyFeedback)
            {
                return;
            }

            if (status == MatchStatus.Success)
            {
                UpdateTurnTimeText();
                _dialogs.ShowInformation(this, "MatchSettings_SuccessTitle",
                    "MatchSettings_SuccessMessage", _viewModel.Lobby.TurnDurationSeconds);
                return;
            }

            _dialogs.ShowLobbyFailure(this, status, MatchSettingsPrefix);
            if (status == MatchStatus.MatchNotWaiting)
            {
                ReturnToMenu();
            }
        }
        catch (FaultException<ReversiGameSystem.ServerProxy.ServiceFault> exception)
        {
            lobbyProgressIndicator.Tag = false;
            ReportLobbyFailure(exception, nameof(MatchLobbyViewModel.ChangeTurnDuration),
                MatchSettingsPrefix);
        }
        finally
        {
            EndLobbyAction();
        }
    }

    private async void OnCancelClick(object sender, RoutedEventArgs args)
    {
        if (!CanShowLobbyFeedback)
        {
            return;
        }
        BeginLobbyAction("Common_Cancelling");
        try
        {
            MatchStatus status = await _viewModel.CancelMatch();
            if (!CanShowLobbyFeedback)
            {
                return;
            }
            if (status == MatchStatus.Success)
            {
                ReturnToMenu();
            }
            else
            {
                lobbyProgressIndicator.Tag = false;
                _dialogs.ShowLobbyFailure(this, status, CancellationPrefix);
            }
        }
        catch (FaultException<ReversiGameSystem.ServerProxy.ServiceFault> exception)
        {
            ReportLobbyFailure(exception, nameof(MatchLobbyViewModel.CancelMatch),
                CancellationPrefix);
        }
        finally
        {
            EndLobbyAction();
        }
    }

    private void BeginLobbyAction(string messageKey)
    {
        IsEnabled = false;
        lobbyProgressIndicator.Content = LocalizationManager.Instance[messageKey];
        lobbyProgressIndicator.Tag = true;
    }

    private void EndLobbyAction()
    {
        lobbyProgressIndicator.Content = LocalizationManager.Instance["Common_Checking"];
        lobbyProgressIndicator.Tag = _invitationTracking != null;
        IsEnabled = true;
    }

    private void ReportLobbyFailure(Exception exception, string operation, string operationPrefix)
    {
        lobbyProgressIndicator.Tag = false;
        ClientRuntime.Errors.RecordFailure(exception, operation, LogLevel.Error);
        if (CanShowLobbyFeedback)
        {
            _dialogs.ShowError(this, operationPrefix + "_PersistenceErrorTitle",
                operationPrefix + "_PersistenceErrorMessage");
        }
    }

    private void ReturnToMenu()
    {
        if (_navigated || !IsLoaded || !_viewModel.IsCurrentSession)
        {
            return;
        }
        _invitationTracking?.Cancel();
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
            RenderInvitationStatus();
        }
    }

    private void UpdateTurnTimeText()
    {
        if (_pendingTurnDuration == _viewModel.Lobby.TurnDurationSeconds)
        {
            _pendingTurnDuration = null;
        }
        turnTimeTextBlock.Text = string.Format(
            LocalizationManager.Instance["WaitingForOpponent_TurnTimeFormat"],
            _viewModel.Lobby.TurnDurationSeconds);
    }
}
