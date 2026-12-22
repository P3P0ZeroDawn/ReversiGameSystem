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
    private readonly InstructionsService _instructionsService =
        new InstructionsService(key => LocalizationManager.Instance[key]);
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
        LeaderboardViewModel leaderboardViewModel, SessionViewModel sessionViewModel)
    {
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
                ShowLeaderboardError();
                return;
            }
            RenderLeaderboard();
            await LoadLeaderboardPictures();
        }
        catch (CommunicationException exception)
        {
            ReportMenuOperationFailure(exception, nameof(LeaderboardViewModel.LoadLeaderboard));
        }
        catch (TimeoutException exception)
        {
            ReportMenuOperationFailure(exception, nameof(LeaderboardViewModel.LoadLeaderboard));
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

    private void ReportMenuOperationFailure(Exception exception, string operation)
    {
        bool requiresFriendshipSession = operation is nameof(LoadFriends)
            or nameof(FriendshipViewModel.LoadPendingRequests);
        bool isCurrentOperation = !requiresFriendshipSession
            || _friendsViewModel.IsCurrentSession();
        if (IsLoaded && isCurrentOperation)
        {
            string messageKey = operation switch
            {
                nameof(LeaderboardViewModel.LoadLeaderboard) => "Leaderboard_LoadFailureMessage",
                nameof(LoadFriends) => "Friends_LoadFailureMessage",
                nameof(FriendshipViewModel.LoadPendingRequests) => "Friends_RequestsFailureMessage",
                _ => "Client_OperationFailedMessage"
            };
            ClientRuntime.Errors.ReportOperationFailure(exception, operation, messageKey);
        }
        else
        {
            ClientRuntime.Errors.RecordFailure(
                exception, operation, LogLevel.Error);
        }
    }

    private void RenderLeaderboard()
    {
        topWinnersItemsControl.ItemsSource = _leaderboardViewModel.Rows;
        topWinnersEmptyTextBlock.Visibility = _leaderboardViewModel.IsLoaded
            && _leaderboardViewModel.Rows.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowLeaderboardError()
    {
        topWinnersEmptyTextBlock.Visibility = Visibility.Collapsed;
        _dialogService.ShowError(
            this,
            "MainMenu_TopWinnersUnavailableTitle",
            "MainMenu_TopWinnersUnavailableMessage");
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
        refreshFriendsButton.IsEnabled = false;
        friendsStatusTextBlock.Text = LocalizationManager.Instance["Friends_Loading"];
        try
        {
            FriendshipStatus status = await _friendsViewModel.LoadFriends();
            if (!IsLoaded)
            {
                return;
            }
            string unavailableKey = status switch
            {
                FriendshipStatus.Success => string.Empty,
                FriendshipStatus.InvalidSession or FriendshipStatus.MissingSessionToken
                    or FriendshipStatus.InactiveAccount => "Friends_SessionUnavailable",
                FriendshipStatus.ServiceUnavailable => "Friends_PresenceUnavailable",
                FriendshipStatus.SubmissionInProgress => "Friends_Loading",
                _ => throw new InvalidOperationException(
                    "The friends query returned an unsupported status.")
            };
            if (status == FriendshipStatus.Success)
            {
                RenderFriends();
                await LoadFriendPictures();
            }
            else
            {
                ShowFriendsUnavailable(unavailableKey);
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            if (IsLoaded && _friendsViewModel.IsCurrentSession())
            {
                ShowFriendsUnavailable("Friends_RefreshUnavailable");
            }
            ReportMenuOperationFailure(exception, nameof(LoadFriends));
        }
        finally
        {
            refreshFriendsButton.IsEnabled = !_friendsViewModel.IsLoadingFriends;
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
            await _friendsViewModel.LoadPendingRequests();
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            ReportMenuOperationFailure(exception, nameof(FriendshipViewModel.LoadPendingRequests));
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
        _friendsViewModel.RefreshConfirmedFriends();
        friendsListPanel.Visibility = Visibility.Visible;
        friendsEmptyTextBlock.Visibility = Visibility.Collapsed;
        friendsStatusTextBlock.Text = LocalizationManager.Instance[key];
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
            MatchStatus status = await creation.InviteToMatch(friendAccountId,
                settings.SelectedTurnTimeSeconds.ToString(CultureInfo.InvariantCulture));
            if (!IsLoaded)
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
                _dialogService.ShowError(this, "InviteMatch_ErrorTitle",
                    RemoteMatchMessages.GetMessageResourceKey(status, false));
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            ReportMenuOperationFailure(exception, nameof(OnInviteFriendClick));
        }
        finally
        {
            creation.StopPreparingLobby();
            IsEnabled = true;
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
        IsEnabled = false;
        try
        {
            FriendshipStatus status = await _friendsViewModel.RemoveFriend(friend.AccountId);
            if (!IsLoaded)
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
                _dialogService.ShowFriendshipFailure(this, status);
                if (status == FriendshipStatus.FriendshipNotFound)
                {
                    await LoadFriends();
                }
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            if (IsLoaded)
            {
                ClientRuntime.Errors.ReportOperationFailure(
                    exception, nameof(MainMenuPage));
            }
            else
            {
                ClientRuntime.Errors.RecordFailure(
                    exception, nameof(MainMenuPage), LogLevel.Error);
            }
        }
        finally
        {
            IsEnabled = true;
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
            ReportMenuOperationFailure(exception, nameof(OnLogoutClick));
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
            ClientRuntime.Errors.ReportOperationFailure(exception, nameof(InstructionsService));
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
