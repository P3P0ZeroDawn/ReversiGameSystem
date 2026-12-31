using System;
using System.ComponentModel;
using System.ServiceModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Views;

public partial class MatchHistoryPage : Page
{
    private readonly DialogService _dialogService = new DialogService(LocalizationManager.Instance);
    private MatchHistoryViewModel? _viewModel;

    public MatchHistoryPage()
    {
        InitializeComponent();
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    private async void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        emptyHistoryTextBlock.Visibility = Visibility.Collapsed;
        ClientSession session = ClientRuntime.CurrentSession;
        GameplayClient? gameplay = session.AccountId.HasValue && !session.IsGuest
            ? ClientRuntime.GetGameplayClient(false) : null;
        MatchHistoryViewModel viewModel = new MatchHistoryViewModel(session, gameplay);
        _viewModel = viewModel;
        viewModel.PropertyChanged += OnHistoryChanged;
        historyItemsControl.SetBinding(ItemsControl.ItemsSourceProperty,
            new Binding(nameof(MatchHistoryViewModel.Matches)) { Source = viewModel });
        _dialogService.ShowQueryLoading(historyLoadingIndicator, viewModel.Matches.Length > 0);
        try
        {
            MatchStatus status = await viewModel.LoadHistory();
            if (viewModel.IsCurrentSession() && status != MatchStatus.Success)
            {
                ShowFailure(status, "MatchHistory_ConnectionFailedMessage");
            }
            else if (viewModel.IsCurrentSession() && viewModel.HasExcludedMatches)
            {
                historyLoadingIndicator.Tag = false;
                _dialogService.ShowWarning(this, "MatchHistory_ExcludedMatchesTitle",
                    "MatchHistory_ExcludedMatchesMessage");
            }
            else if (viewModel.IsCurrentSession() && viewModel.HasInconclusiveMatches)
            {
                historyLoadingIndicator.Tag = false;
                _dialogService.ShowInformation(this, "MatchHistory_InconclusiveMatchesTitle",
                    "MatchHistory_InconclusiveMatchesMessage");
            }
        }
        catch (OperationCanceledException) when (!viewModel.IsCurrentSession())
        {
            viewModel.StopLoadingHistory();
        }
        catch (FaultException<ReversiGameSystem.ServerProxy.ServiceFault> exception)
        {
            OnHistoryFailure(exception, nameof(MatchHistoryViewModel.LoadHistory),
                "MatchHistory_LoadFailureMessage");
        }
        finally
        {
            historyLoadingIndicator.Tag = false;
        }
    }

    private void OnHistoryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_viewModel != null)
        {
            historyItemsControl.IsEnabled = !_viewModel.IsBusy;
            emptyHistoryTextBlock.Visibility = _viewModel.IsHistoryEmpty
                ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private async void OnViewMatchClick(object sender, RoutedEventArgs e)
    {
        MatchHistoryViewModel? viewModel = _viewModel;
        if (sender is not Button { Tag: long matchId } || viewModel == null || viewModel.IsBusy)
        {
            return;
        }
        _dialogService.ShowQueryLoading(historyLoadingIndicator, false);
        try
        {
            MatchStatus status = await viewModel.LoadRecording(matchId);
            if (!viewModel.IsCurrentSession())
            {
                return;
            }
            if (status == MatchStatus.Success)
            {
                MatchRecording recording = viewModel.ReadRecording(matchId);
                NavigationService?.Navigate(new MatchInformationPage(recording));
            }
            else
            {
                ShowFailure(status, "MatchHistory_RecordingConnectionFailedMessage");
            }
        }
        catch (OperationCanceledException) when (!viewModel.IsCurrentSession())
        {
            viewModel.StopLoadingHistory();
        }
        catch (FaultException<ReversiGameSystem.ServerProxy.ServiceFault> exception)
        {
            OnHistoryFailure(exception, nameof(MatchHistoryViewModel.LoadRecording),
                "MatchHistory_RecordingFailureMessage");
        }
        finally
        {
            historyLoadingIndicator.Tag = false;
        }
    }

    private void OnHistoryFailure(Exception exception, string operation, string messageKey)
    {
        historyLoadingIndicator.Tag = false;
        if (IsLoaded && _viewModel?.IsCurrentSession() == true)
        {
            if (operation == nameof(MatchHistoryViewModel.LoadHistory))
            {
                emptyHistoryTextBlock.Visibility = Visibility.Collapsed;
                _dialogService.ShowError(this, "MatchHistory_RetrievalErrorTitle", messageKey);
            }
            else
            {
                _dialogService.ShowError(this, "MatchHistory_RecordingFailureTitle", messageKey);
            }
        }
        ClientRuntime.Errors.RecordFailure(exception, operation, LogLevel.Error);
    }

    private void ShowFailure(MatchStatus status, string connectionMessageKey)
    {
        historyLoadingIndicator.Tag = false;
        if (status == MatchStatus.InvalidSession)
        {
            return;
        }
        string messageKey = status == MatchStatus.ServiceUnavailable
            ? connectionMessageKey : RemoteMatchMessages.GetMessageResourceKey(status, false);
        if (connectionMessageKey == "MatchHistory_ConnectionFailedMessage")
        {
            emptyHistoryTextBlock.Visibility = Visibility.Collapsed;
            _dialogService.ShowError(this, "MatchHistory_RetrievalErrorTitle", messageKey);
            return;
        }
        _dialogService.ShowError(this, "MatchHistory_RecordingFailureTitle",
            messageKey);
    }

    private void OnBackToMenuClick(object sender, RoutedEventArgs e)
    {
        NavigationService?.Navigate(new MainMenuPage());
    }

    private async void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        await LanguageChangeService.ConfirmSelection((ComboBox)sender);
        _viewModel?.RefreshLanguage();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        if (_viewModel != null)
        {
            _viewModel.PropertyChanged -= OnHistoryChanged;
            _viewModel.StopLoadingHistory();
        }
    }
}
