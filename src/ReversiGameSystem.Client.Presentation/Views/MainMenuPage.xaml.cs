using System;
using System.Globalization;
using System.Resources;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Features.Authentication;
using ReversiGameSystem.Features.Friendships;
using ReversiGameSystem.Features.Leaderboards;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Game;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Leaderboards;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Views;

public partial class MainMenuPage : Page
{
    private const int LeaderboardEntryLimit = 10;

    private readonly string? _guestName;
    private readonly SessionViewModel _sessionViewModel;
    private readonly DialogService _dialogService =
        new DialogService(LocalizationManager.Instance);
    private readonly InstructionsService _instructionsService;
    private readonly FriendshipViewModel _friendsViewModel;
    private bool _friendsSubscribed;
    private readonly LeaderboardViewModel _leaderboardViewModel;

    public MainMenuPage() : this(new FriendshipViewModel(
        ClientRuntime.FriendshipService, ClientRuntime.CurrentSession))
    {
    }

    internal MainMenuPage(FriendshipViewModel friendsViewModel)
        : this(friendsViewModel,
            new LeaderboardViewModel(ClientRuntime.LeaderboardService, ClientRuntime.Errors),
            new SessionViewModel(ClientRuntime.SessionService, ClientRuntime.CurrentSession))
    {
    }

    internal MainMenuPage(FriendshipViewModel friendsViewModel,
        LeaderboardViewModel leaderboardViewModel, SessionViewModel sessionViewModel,
        InstructionsService? instructionsService = null)
    {
        _instructionsService = instructionsService
            ?? new InstructionsService(key => LocalizationManager.Instance[key]);
        _leaderboardViewModel = leaderboardViewModel
            ?? throw new ArgumentNullException(nameof(leaderboardViewModel));
        _sessionViewModel = sessionViewModel
            ?? throw new ArgumentNullException(nameof(sessionViewModel));
        _friendsViewModel = friendsViewModel
            ?? throw new ArgumentNullException(nameof(friendsViewModel));
        InitializeComponent();
        topWinnersItemsControl.DataContext = _leaderboardViewModel;
        friendsItemsControl.SetBinding(ItemsControl.ItemsSourceProperty,
            new Binding(nameof(FriendshipViewModel.Friends)) { Source = _friendsViewModel });
        pendingRequestsBorder.DataContext = _friendsViewModel;
    }

    public MainMenuPage(string guestName) : this()
    {
        _guestName = guestName;
        UpdateGuestIdentity();
        guestIdentityPanel.Visibility = Visibility.Visible;
        friendsCardBorder.Visibility = Visibility.Collapsed;
        matchHistoryButton.Visibility = Visibility.Collapsed;
        myProfileButton.Visibility = Visibility.Collapsed;
        settingsButton.Visibility = Visibility.Collapsed;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        _sessionViewModel.StartSessionOperations();
        _leaderboardViewModel.EnableLeaderboardLoading(_guestName == null);
        RenderLeaderboard();
        if (_guestName == null)
        {
            _friendsViewModel.IsActive = true;
            SubscribeFriends();
            await LoadFriends();
        }

        if (!IsLoaded)
        {
            return;
        }
        await LoadLeaderboard();
    }

    private async Task LoadLeaderboard()
    {
        _dialogService.ShowQueryLoading(leaderboardLoadingIndicator,
            _leaderboardViewModel.Rows.Length > 0);
        leaderboardStatusTextBlock.Visibility = Visibility.Collapsed;
        topWinnersEmptyTextBlock.Visibility = Visibility.Collapsed;
        try
        {
            LeaderboardStatus status = await _leaderboardViewModel.LoadLeaderboard(
                LeaderboardEntryLimit);
            if (!IsLoaded)
            {
                return;
            }
            if (status is LeaderboardStatus.Inactive or LeaderboardStatus.Busy)
            {
                return;
            }
            if (status != LeaderboardStatus.Success)
            {
                ShowLeaderboardError(status == LeaderboardStatus.ServiceUnavailable);
                return;
            }
            RenderLeaderboard();
            await LoadLeaderboardPictures();
        }
        catch (CommunicationException exception)
        {
            ShowLeaderboardError(exception is not FaultException);
            ClientRuntime.Errors.RecordFailure(exception,
                nameof(LeaderboardViewModel.LoadLeaderboard), LogLevel.Error);
        }
        catch (TimeoutException exception)
        {
            ShowLeaderboardError(true);
            ClientRuntime.Errors.RecordFailure(exception,
                nameof(LeaderboardViewModel.LoadLeaderboard), LogLevel.Error);
        }
        finally
        {
            leaderboardLoadingIndicator.Tag = false;
        }
    }

    private async Task LoadLeaderboardPictures()
    {
        if (ClientRuntime.CurrentSession.IsGuest
            || ClientRuntime.CurrentSession.SessionToken == null || !IsLoaded)
        {
            return;
        }
        await _leaderboardViewModel.LoadPlayerPictures(
            ClientRuntime.ProfileService, ClientRuntime.CurrentSession);
    }

    private async Task LoadFriendPictures()
    {
        if (ClientRuntime.CurrentSession.IsGuest
            || ClientRuntime.CurrentSession.SessionToken == null || !IsLoaded
            || !_friendsViewModel.IsCurrentSession())
        {
            return;
        }
        await _friendsViewModel.LoadFriendPictures(
            ClientRuntime.ProfileService, ClientRuntime.Errors);
    }

    private void ReportMenuFailure(Exception exception, string operation,
        string titleKey, string messageKey)
    {
        ClientRuntime.Errors.RecordFailure(exception, operation, LogLevel.Error);
        if (IsLoaded)
        {
            _dialogService.ShowError(this, titleKey, messageKey);
        }
    }

    private void RenderLeaderboard()
    {
        topWinnersItemsControl.ItemsSource = _leaderboardViewModel.Rows;
        leaderboardStatusTextBlock.Visibility = Visibility.Collapsed;
        if (_leaderboardViewModel.IsLoaded && _leaderboardViewModel.HasExcludedMatches)
        {
            _dialogService.ShowQueryFailure(leaderboardStatusTextBlock,
                "Leaderboard_ExcludedMatchesMessage");
        }
        topWinnersEmptyTextBlock.Visibility = _leaderboardViewModel.IsLoaded
            && !_leaderboardViewModel.HasExcludedMatches && _leaderboardViewModel.Rows.Length == 0
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowLeaderboardError(bool connectionFailed)
    {
        if (!IsLoaded)
        {
            return;
        }
        leaderboardLoadingIndicator.Tag = false;
        topWinnersEmptyTextBlock.Visibility = Visibility.Collapsed;
        string messageKey = connectionFailed
            ? "Leaderboard_LoadFailureMessageConnection" : "Leaderboard_LoadFailureMessage";
        _dialogService.ShowQueryFailure(leaderboardStatusTextBlock,
            messageKey);
    }

    private void SubscribeFriends()
    {
        if (_friendsSubscribed)
        {
            return;
        }
        ClientRuntime.FriendshipService.FriendsChanged += OnFriendsChanged;
        ClientRuntime.FriendshipService.ConnectionStateChanged +=
            OnFriendshipConnectionStateChanged;
        ClientRuntime.FriendshipService.MembershipChanged += OnMembershipChanged;
        ClientRuntime.FriendshipService.RequestsChanged += OnPendingRequestsChanged;
        _friendsSubscribed = true;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _sessionViewModel.StopSessionOperations();
        _leaderboardViewModel.StopLoadingLeaderboard();
        _friendsViewModel.IsActive = false;
        if (_friendsSubscribed)
        {
            ClientRuntime.FriendshipService.FriendsChanged -= OnFriendsChanged;
            ClientRuntime.FriendshipService.ConnectionStateChanged -=
                OnFriendshipConnectionStateChanged;
            ClientRuntime.FriendshipService.MembershipChanged -= OnMembershipChanged;
            ClientRuntime.FriendshipService.RequestsChanged -= OnPendingRequestsChanged;
            _friendsSubscribed = false;
            _ = ClientRuntime.FriendshipService.StopFriends();
        }
    }

    private async Task LoadFriends()
    {
        if (!IsLoaded || !_friendsViewModel.IsCurrentSession())
        {
            return;
        }
        _dialogService.ShowQueryLoading(friendsLoadingIndicator,
            _friendsViewModel.Friends.Length > 0);
        refreshFriendsButton.IsEnabled = false;
        friendsStatusTextBlock.Text = string.Empty;
        try
        {
            FriendshipStatus status = await _friendsViewModel.LoadFriends();
            friendsLoadingIndicator.Tag = _friendsViewModel.IsLoadingFriends
                || _friendsViewModel.IsSubmitting;
            if (!IsLoaded)
            {
                return;
            }
            RenderFriendQueryResult(status);
            if (status == FriendshipStatus.Success && IsLoaded)
            {
                await LoadFriendPictures();
            }
        }
        catch (Exception exception) when (RemoteCall.IsServiceResponseFailure(exception))
        {
            friendsLoadingIndicator.Tag = false;
            if (IsLoaded && _friendsViewModel.IsCurrentSession())
            {
                ShowFriendsUnavailable("Friends_RefreshUnavailable");
            }
            ClientRuntime.Errors.RecordFailure(exception, nameof(LoadFriends), LogLevel.Error);
        }
        finally
        {
            friendsLoadingIndicator.Tag = _friendsViewModel.IsLoadingFriends
                || _friendsViewModel.IsSubmitting;
            refreshFriendsButton.IsEnabled = !_friendsViewModel.IsLoadingFriends;
        }
    }

    private void RenderFriendQueryResult(FriendshipStatus status)
    {
        string unavailableKey = status switch
        {
            FriendshipStatus.Success => string.Empty,
            FriendshipStatus.InvalidSession or FriendshipStatus.MissingSessionToken
                or FriendshipStatus.InactiveAccount => "Friends_SessionUnavailable",
            FriendshipStatus.ServiceUnavailable => "Friends_LoadFailureMessageConnection",
            FriendshipStatus.SubmissionInProgress => "Friends_Loading",
            _ => throw new InvalidOperationException(
                "The friends query returned an unsupported status.")
        };
        if (status == FriendshipStatus.Success)
        {
            RenderFriends();
        }
        else
        {
            ShowFriendsUnavailable(unavailableKey);
        }
    }

    private void OnMembershipChanged()
    {
        Dispatcher.BeginInvoke(new Action(OnMembershipInvalidated));
    }

    private async void OnMembershipInvalidated()
    {
        if (IsLoaded && _friendsSubscribed)
        {
            await LoadFriends();
        }
    }

    private async void OnRefreshFriendsClick(object sender, RoutedEventArgs e)
    {
        await LoadFriends();
        await LoadPendingRequests();
    }

    private void OnPendingRequestsChanged()
    {
        Dispatcher.BeginInvoke(new Action(OnPendingRequestsInvalidated));
    }

    private async void OnPendingRequestsInvalidated()
    {
        if (IsLoaded && _friendsSubscribed)
        {
            await LoadPendingRequests();
        }
    }

    private async Task LoadPendingRequests()
    {
        if (!IsLoaded || !_friendsSubscribed)
        {
            return;
        }
        try
        {
            FriendshipStatus status = await _friendsViewModel.LoadPendingRequests();
            if (!IsLoaded || !_friendsViewModel.IsCurrentSession())
            {
                return;
            }
            if (status == FriendshipStatus.ServiceUnavailable
                && string.IsNullOrWhiteSpace(friendsStatusTextBlock.Text))
            {
                ShowFriendsUnavailable("Friends_UpdatesUnavailableConnection");
            }
        }
        catch (Exception exception) when (RemoteCall.IsServiceResponseFailure(exception))
        {
            if (IsLoaded && _friendsViewModel.IsCurrentSession()
                && string.IsNullOrWhiteSpace(friendsStatusTextBlock.Text))
            {
                ShowFriendsUnavailable("Friends_UpdatesUnavailable");
            }
            ClientRuntime.Errors.RecordFailure(exception,
                nameof(FriendshipViewModel.LoadPendingRequests), LogLevel.Error);
        }
    }

    private void OnFriendsChanged()
    {
        Dispatcher.BeginInvoke(new Action(OnFriendListInvalidated));
    }

    private async void OnFriendListInvalidated()
    {
        if (IsLoaded && _friendsSubscribed)
        {
            RenderFriends();
            await LoadFriendPictures();
        }
    }

    private void OnFriendshipConnectionStateChanged(ChannelConnectionState state)
    {
        if (state is not (ChannelConnectionState.Reconnecting
            or ChannelConnectionState.Failed
            or ChannelConnectionState.Connected))
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(UpdateFriendshipConnectionView));

        void UpdateFriendshipConnectionView()
        {
            if (!_friendsSubscribed)
            {
                return;
            }

            if (state == ChannelConnectionState.Connected)
            {
                RenderFriends();
                OnPendingRequestsChanged();
            }
            else
            {
                ShowFriendsUnavailable("Friends_PresenceUnavailable");
            }
        }
    }

    private void ShowFriendsUnavailable(string key)
    {
        if (_friendsViewModel.IsLoadingFriends)
        {
            return;
        }
        _friendsViewModel.RefreshConfirmedFriends();
        friendsListPanel.Visibility = Visibility.Visible;
        friendsEmptyTextBlock.Visibility = Visibility.Collapsed;
        _dialogService.ShowQueryFailure(friendsStatusTextBlock, key);
    }

    private void RenderFriends()
    {
        if (!_friendsViewModel.IsConnected)
        {
            ShowFriendsUnavailable("Friends_PresenceUnavailable");
            return;
        }
        _friendsViewModel.RefreshConfirmedFriends();
        friendsListPanel.Visibility = Visibility.Visible;
        friendsEmptyTextBlock.Visibility = _friendsViewModel.Friends.Length == 0
            ? Visibility.Visible : Visibility.Collapsed;
        friendsStatusTextBlock.Text = string.Empty;
    }

    private async void OnInviteFriendClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button
            || button.Tag is not long friendAccountId
            || button.DataContext is not FriendItem)
        {
            return;
        }

        MatchSettingsDialogWindow settings = new MatchSettingsDialogWindow(
            LocalizationManager.Instance, _dialogService, TurnTimePolicy.DefaultSeconds)
        {
            Owner = Window.GetWindow(this)
        };
        if (settings.ShowDialog() != true)
        {
            return;
        }
        MatchLobbyClient client = ClientRuntime.GetMatchLobbyClient(false);
        MatchCreationViewModel creation = new MatchCreationViewModel(
            client, ClientRuntime.CurrentSession);
        IsEnabled = false;
        try
        {
            Task<MatchStatus> request = creation.InviteToMatch(friendAccountId,
                settings.SelectedTurnTimeSeconds.ToString(CultureInfo.InvariantCulture));
            MatchStatus status = await _dialogService.ShowRequestProgress(
                this, request, "InviteMatch_PreparingTitle");
            if (!IsLoaded || !creation.IsCurrentSession)
            {
                return;
            }
            if (status == MatchStatus.Success)
            {
                NavigationService?.Navigate(new WaitingForOpponentPage(
                    client, creation.ReadCreatedLobby(), null));
            }
            else
            {
                _dialogService.ShowLobbyFailure(this, status, "InviteMatch");
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            ReportInvitationFailure(exception, creation);
        }
        finally
        {
            creation.StopPreparingLobby();
            IsEnabled = true;
        }
    }

    private void ReportInvitationFailure(Exception exception, MatchCreationViewModel creation)
    {
        ClientRuntime.Errors.RecordFailure(exception,
            nameof(MatchCreationViewModel.InviteToMatch), LogLevel.Error);
        if (IsLoaded && creation.IsCurrentSession)
        {
            _dialogService.ShowError(this, "InviteMatch_PersistenceErrorTitle",
                "InviteMatch_PersistenceErrorMessage");
        }
    }

    private void OnAddFriendsClick(object sender, RoutedEventArgs e)
    {
        AddFriendsWindow dialog = new AddFriendsWindow { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true)
        {
            PlayerAccount account = dialog.SelectedPlayer
                ?? throw new InvalidOperationException(
                    "A selected profile must contain its account.");
            NavigationService?.Navigate(new AccountInformationPage(
                account, AccountInformationReturnTarget.AddFriends));
        }
    }

    private void OnFriendRequestsClick(object sender, RoutedEventArgs e)
    {
        FriendRequestsWindow dialog = new FriendRequestsWindow { Owner = Window.GetWindow(this) };
        dialog.ShowDialog();
    }

    private void OnLeaderboardProfileClick(object sender, RoutedEventArgs e)
    {
        if (_leaderboardViewModel.CanViewProfiles
            && sender is Button button && button.DataContext is LeaderboardItem player)
        {
            NavigationService?.Navigate(new AccountInformationPage(
                player.Entry.Account, AccountInformationReturnTarget.MainMenu));
        }
    }

    private void OnFriendProfileClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.DataContext is FriendItem friend)
        {
            PlayerAccount account = new PlayerAccount(
                friend.AccountId, friend.Username, friend.HasProfileImage);
            NavigationService?.Navigate(new AccountInformationPage(
                account, AccountInformationReturnTarget.Friends));
        }
    }

    private async void OnRemoveFriendClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not FriendItem friend
            || _friendsViewModel.IsSubmitting)
        {
            return;
        }
        ConfirmationDialogOptions options = new ConfirmationDialogOptions(
            "FriendRemoval_ConfirmationTitle", "FriendRemoval_ConfirmationMessage",
            "FriendRemoval_ConfirmButton", "Common_CancelButton")
        {
            MessageArguments = new object[] { friend.Username }
        };
        if (!_dialogService.Confirm(this, options))
        {
            return;
        }
        await RemoveFriend(friend);
    }

    private async Task RemoveFriend(FriendItem friend)
    {
        IsEnabled = false;
        friendsLoadingIndicator.SetBinding(ContentControl.ContentProperty,
            new Binding("[Common_Saving]") { Source = LocalizationManager.Instance });
        friendsLoadingIndicator.Tag = true;
        bool reloadFriends = false;
        try
        {
            FriendshipStatus status = await _friendsViewModel.RemoveFriend(friend.AccountId);
            friendsLoadingIndicator.Tag = _friendsViewModel.IsLoadingFriends;
            if (!IsLoaded || !_friendsViewModel.IsCurrentSession())
            {
                return;
            }
            if (status == FriendshipStatus.Success)
            {
                _dialogService.ShowInformation(this, "FriendRemoval_SuccessTitle",
                    "FriendRemoval_SuccessMessage", friend.Username);
                RenderFriends();
            }
            else if (status != FriendshipStatus.SubmissionInProgress)
            {
                _dialogService.ShowFriendshipChangeFailure(
                    this, status, "FriendRemoval", friend.Username);
                reloadFriends = status == FriendshipStatus.FriendshipNotFound;
            }
        }
        catch (Exception exception) when (RemoteCall.IsServiceResponseFailure(exception))
        {
            friendsLoadingIndicator.Tag = _friendsViewModel.IsLoadingFriends;
            ClientRuntime.Errors.RecordFailure(exception,
                nameof(FriendshipViewModel.RemoveFriend), LogLevel.Error);
            if (IsLoaded && _friendsViewModel.IsCurrentSession())
            {
                _dialogService.ShowError(this, "FriendRemoval_PersistenceErrorTitle",
                    "FriendRemoval_PersistenceErrorMessage", friend.Username);
            }
        }
        finally
        {
            friendsLoadingIndicator.Tag = _friendsViewModel.IsLoadingFriends;
            IsEnabled = true;
        }
        if (reloadFriends)
        {
            await LoadFriends();
        }
    }

    private void OnCreateGameClick(object sender, RoutedEventArgs e)
    {
        NavigationService?.Navigate(_guestName == null
            ? new MatchCreationPage()
            : new MatchCreationPage(_guestName));
    }

    private void OnJoinGameClick(object sender, RoutedEventArgs e)
    {
        NavigationService?.Navigate(_guestName == null
            ? new AvailableMatchesPage()
            : new AvailableMatchesPage(_guestName));
    }

    private void OnMatchHistoryClick(object sender, RoutedEventArgs e)
    {
        NavigationService?.Navigate(new MatchHistoryPage());
    }

    private async void OnLogoutClick(object sender, RoutedEventArgs e)
    {
        IsEnabled = false;
        try
        {
            SessionStatus status = await _sessionViewModel.CloseCurrentSession();
            if (!IsLoaded)
            {
                return;
            }
            if (status == SessionStatus.ServiceUnavailable)
            {
                _dialogService.ShowError(this,
                    "Session_CloseFailedTitle", "Session_CloseFailedMessage");
                return;
            }
            if (ClientRuntime.CurrentSession.SessionToken == null)
            {
                NavigationService?.Navigate(new LoginScreenPage());
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            ReportMenuFailure(exception, nameof(SessionViewModel.CloseCurrentSession),
                "Session_CloseFailedTitle", "Session_CloseServerFailureMessage");
        }
        finally
        {
            IsEnabled = true;
        }
    }

    private void OnMyProfileClick(object sender, RoutedEventArgs e)
    {
        NavigationService?.Navigate(new AccountInformationPage());
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        NavigationService?.Navigate(new SettingsPage());
    }

    private void OnInstructionsClick(object sender, RoutedEventArgs e)
    {
        try
        {
            InstructionsContent content = _instructionsService.LoadGeneral();
            DialogService.ShowMessage(this, content.Title, content.Message);
        }
        catch (Exception exception) when (exception is MissingManifestResourceException
            or MissingSatelliteAssemblyException)
        {
            ReportMenuFailure(exception, nameof(InstructionsService.LoadGeneral),
                "Instructions_UnavailableTitle", "Instructions_UnavailableMessage");
        }
    }

    private async void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        string previousCulture = LocalizationManager.Instance.CultureName;
        await LanguageChangeService.ConfirmSelection((ComboBox)sender);
        if (LocalizationManager.Instance.CultureName != previousCulture)
        {
            UpdateGuestIdentity();
            if (_guestName == null)
            {
                RenderFriends();
            }
            _leaderboardViewModel.RefreshLanguage();
            RenderLeaderboard();
        }
    }

    private void UpdateGuestIdentity()
    {
        if (_guestName == null)
        {
            return;
        }

        string displayName = GuestNameFormatter.Format(_guestName);
        guestNameTextBlock.Text = displayName;
        guestNameTextBlock.ToolTip = displayName;
    }
}
