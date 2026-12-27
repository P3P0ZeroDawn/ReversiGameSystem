using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Features.Friendships;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Profiles;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Views;

internal partial class AddFriendsWindow : Window
{
    private readonly DialogService _dialogService = new DialogService(LocalizationManager.Instance);
    private readonly FriendshipViewModel _viewModel;
    private readonly PlayerProfileClient? _profiles;
    private bool _ready;
    private bool _queryFailureShown;

    internal AddFriendsWindow() : this(new FriendshipViewModel(
        ClientRuntime.FriendshipService, ClientRuntime.CurrentSession))
    {
        _profiles = ClientRuntime.ProfileService;
    }

    internal AddFriendsWindow(FriendshipViewModel viewModel)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        resultsItemsControl.SetBinding(ItemsControl.ItemsSourceProperty,
            new Binding(nameof(FriendshipViewModel.Players)) { Source = _viewModel });
        Loaded += OnLoaded;
        Closed += OnClosed;
        Closing += OnClosing;
    }

    internal AddFriendsWindow(FriendshipViewModel viewModel, PlayerProfileClient profiles)
        : this(viewModel)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
    }

    internal PlayerAccount? SelectedPlayer { get; private set; }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        _viewModel.PropertyChanged += OnSearchActivityChanged;
        searchTextBox.Focus();
        _viewModel.IsActive = true;
        _ready = true;
        await LoadCandidates();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _viewModel.PropertyChanged -= OnSearchActivityChanged;
        _viewModel.IsActive = false;
        _ready = false;
    }

    private void OnSearchActivityChanged(object? sender, PropertyChangedEventArgs arguments)
    {
        if (arguments.PropertyName != nameof(FriendshipViewModel.IsSearching))
        {
            return;
        }
        if (_viewModel.IsSearching)
        {
            noResultsTextBlock.Visibility = Visibility.Collapsed;
            _dialogService.ShowQueryLoading(searchLoadingIndicator, _viewModel.Players.Length > 0);
        }
        else
        {
            searchLoadingIndicator.Tag = _viewModel.IsSubmitting;
        }
    }

    private async Task LoadCandidates()
    {
        noResultsTextBlock.Visibility = Visibility.Collapsed;
        try
        {
            FriendshipStatus status = await _viewModel.FindPlayers(searchTextBox.Text);
            RenderSearchQueryResult(status);
            if (status == FriendshipStatus.Success && IsLoaded && _profiles != null)
            {
                await _viewModel.LoadSearchPictures(_profiles, ClientRuntime.Errors);
            }
        }
        catch (Exception exception) when (RemoteCall.IsServiceResponseFailure(exception))
        {
            if (IsLoaded && _viewModel.IsCurrentSession())
            {
                ShowSearchFailure(false);
            }
            ClientRuntime.Errors.RecordFailure(
                exception, nameof(FriendshipViewModel.FindPlayers), LogLevel.Error);
        }
    }

    private void RenderSearchQueryResult(FriendshipStatus status)
    {
        if (!IsLoaded || !_viewModel.IsCurrentSession()
            || status is FriendshipStatus.SubmissionInProgress
                or FriendshipStatus.InvalidSession or FriendshipStatus.MissingSessionToken)
        {
            return;
        }
        if (status == FriendshipStatus.Success)
        {
            _queryFailureShown = false;
            string messageKey = string.IsNullOrWhiteSpace(searchTextBox.Text)
                ? "AddFriends_SearchPromptMessage" : "AddFriends_NoResultsMessage";
            noResultsTextBlock.Text = LocalizationManager.Instance[messageKey];
            noResultsTextBlock.Visibility = _viewModel.Players.Length == 0
                ? Visibility.Visible : Visibility.Collapsed;
        }
        else if (status == FriendshipStatus.InactiveAccount)
        {
            _dialogService.ShowError(this, "LoginScreen_AccountInactiveTitle",
                "LoginScreen_AccountInactiveMessage");
        }
        else
        {
            ShowSearchFailure(status == FriendshipStatus.ServiceUnavailable);
        }
    }

    private void ShowSearchFailure(bool connectionFailed)
    {
        noResultsTextBlock.Visibility = Visibility.Collapsed;
        string messageKey = _viewModel.Players.Length > 0
            ? "Friends_SearchPreviousFailureMessage" : "Friends_SearchFailureMessage";
        if (connectionFailed)
        {
            messageKey += "Connection";
        }
        if (!_queryFailureShown)
        {
            _queryFailureShown = true;
            _dialogService.ShowError(this, "Friends_SearchFailureTitle", messageKey);
        }
    }

    private async void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_ready)
        {
            await LoadCandidates();
        }
    }

    private async void OnSendRequestClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not PlayerSearchItem player
            || _viewModel.IsSubmitting)
        {
            return;
        }
        PlayerAccount recipient = player.Account;
        IsEnabled = false;
        searchLoadingIndicator.SetBinding(ContentControl.ContentProperty,
            new Binding("[Common_Saving]") { Source = LocalizationManager.Instance });
        searchLoadingIndicator.Tag = true;
        try
        {
            FriendshipStatus status = await _viewModel.SendFriendRequest(recipient.AccountId);
            searchLoadingIndicator.Tag = _viewModel.IsSearching;
            if (!IsLoaded || !_viewModel.IsCurrentSession())
            {
                return;
            }
            if (status == FriendshipStatus.Success)
            {
                _dialogService.ShowInformation(this, "FriendRequest_SentTitle",
                    "FriendRequest_SentMessage", recipient.Username);
            }
            else if (status != FriendshipStatus.SubmissionInProgress)
            {
                _dialogService.ShowFriendshipChangeFailure(
                    this, status, "FriendRequest", recipient.Username);
            }
        }
        catch (Exception exception) when (RemoteCall.IsServiceResponseFailure(exception))
        {
            searchLoadingIndicator.Tag = _viewModel.IsSearching;
            ClientRuntime.Errors.RecordFailure(exception,
                nameof(FriendshipViewModel.SendFriendRequest), LogLevel.Error);
            if (IsLoaded && _viewModel.IsCurrentSession())
            {
                _dialogService.ShowError(this, "FriendRequest_PersistenceErrorTitle",
                    "FriendRequest_PersistenceErrorMessage", recipient.Username);
            }
        }
        finally
        {
            searchLoadingIndicator.Tag = _viewModel.IsSearching;
            IsEnabled = true;
        }
    }

    private void OnProfileClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.DataContext is PlayerSearchItem player)
        {
            SelectedPlayer = player.Account;
            DialogResult = true;
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        e.Cancel = _viewModel.IsSubmitting && !DialogService.IsSessionEnding(this);
    }

    private void OnTitleMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }
}
