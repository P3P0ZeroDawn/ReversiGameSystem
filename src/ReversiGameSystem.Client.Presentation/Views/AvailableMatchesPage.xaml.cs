using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Game;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Views;

public partial class AvailableMatchesPage : Page
{
    private const int SpectatorSectionMinimumHeight = 60;
    private const int SpectatorSectionRowWeight = 2;

    private readonly string? _guestName;
    private readonly DialogService _dialogService = new DialogService(LocalizationManager.Instance);

    private bool _loading;
    private ObservableMatchesViewModel? _observation;
    private MatchJoiningViewModel? _joining;

    public AvailableMatchesPage()
    {
        InitializeComponent();
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    public AvailableMatchesPage(string guestName) : this()
    {
        _guestName = guestName;
        UpdateGuestIdentity();
        guestIdentityPanel.Visibility = Visibility.Visible;
    }

    private async void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        ClientSession session = ClientRuntime.CurrentSession;
        bool canObserve = _guestName == null && !session.IsGuest && session.AccountId.HasValue;
        _joining = new MatchJoiningViewModel(
            ClientRuntime.GetMatchLobbyClient(_guestName != null), session);
        availableMatchesItemsControl.SetBinding(ItemsControl.ItemsSourceProperty,
            new Binding(nameof(MatchJoiningViewModel.Matches)) { Source = _joining });
        _observation = new ObservableMatchesViewModel(session,
            canObserve ? ClientRuntime.GetGameplayClient(false) : null);
        spectatorSection.Visibility = canObserve ? Visibility.Visible : Visibility.Collapsed;
        spectatorTitle.Visibility = spectatorSection.Visibility;
        spectatorRow.MinHeight = canObserve ? SpectatorSectionMinimumHeight : 0;
        spectatorRow.Height = canObserve
            ? new GridLength(SpectatorSectionRowWeight, GridUnitType.Star) : new GridLength(0);
        Binding observableMatches =
            new Binding(nameof(ObservableMatchesViewModel.ObservableMatches))
        {
            Source = _observation
        };
        spectatableMatchesItemsControl.SetBinding(
            ItemsControl.ItemsSourceProperty, observableMatches);
        await LoadMatches();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        _joining?.StopJoiningMatches();
        _observation?.StopLoadingMatches();
        _loading = false;
    }

    private void OnBackToMenuClick(object sender, RoutedEventArgs e)
    {
        NavigationService?.Navigate(_guestName == null
            ? new MainMenuPage()
            : new MainMenuPage(_guestName));
    }

    private async void OnJoinWithCodeClick(object sender, RoutedEventArgs e)
    {
        string initialText = string.Empty;
        while (true)
        {
            TextInputDialogOptions options = new TextInputDialogOptions(
                "AvailableMatches_CodeDialogTitle",
                "AvailableMatches_CodeDialogMessage",
                "AvailableMatches_CodeDialogLabel")
            {
                ConfirmButtonKey = "AvailableMatches_JoinButton",
                RequireText = true,
                MaximumLength = MatchCodePolicy.Length,
                InitialText = initialText
            };

            TextInputDialogWindow dialog = new TextInputDialogWindow(
                options, LocalizationManager.Instance) { Owner = Window.GetWindow(this) };
            if (dialog.ShowDialog() != true)
            {
                return;
            }
            initialText = dialog.EnteredText;
            string code = MatchCodePolicy.Normalize(initialText);
            if (!MatchCodePolicy.IsValid(code))
            {
                ShowJoinWarning("InvalidMatchCode");
                continue;
            }
            await JoinRemoteMatch(code);
            return;
        }
    }

    private async Task LoadMatches()
    {
        MatchJoiningViewModel? joining = _joining;
        ObservableMatchesViewModel? observation = _observation;
        if (_loading || joining == null)
        {
            return;
        }
        _loading = true;
        IsEnabled = false;
        try
        {
            MatchStatus status = await LoadJoinableMatches(joining);
            if (status == MatchStatus.Success && observation?.CanObserve == true)
            {
                await LoadObservableMatches(observation);
            }
        }
        catch (OperationCanceledException) when (!joining.IsCurrentSession())
        {
            joining.StopJoiningMatches();
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            ReportMatchListFailure(exception, nameof(LoadMatches), joining);
        }
        finally
        {
            if (ReferenceEquals(joining, _joining))
            {
                _loading = false;
                IsEnabled = true;
            }
        }
    }

    private async Task<MatchStatus> LoadJoinableMatches(MatchJoiningViewModel joining)
    {
        MatchStatus status = await joining.LoadAvailableMatches();
        if (!CanUpdateMatchLists(joining))
        {
            return MatchStatus.InvalidSession;
        }
        string messageKey = status == MatchStatus.Success
            ? "AvailableMatches_EmptyMessage"
            : RemoteMatchMessages.GetMessageResourceKey(status, _guestName != null);
        emptyMatchesTextBlock.SetBinding(TextBlock.TextProperty,
            new Binding("[" + messageKey + "]") { Source = LocalizationManager.Instance });
        if (status != MatchStatus.Success)
        {
            _dialogService.ShowError(this, "AvailableMatches_RetrievalErrorTitle", messageKey);
        }
        return status;
    }

    private async Task LoadObservableMatches(ObservableMatchesViewModel observation)
    {
        MatchStatus status = await observation.LoadObservableMatches();
        if (IsLoaded && observation.IsCurrentSession() && status != MatchStatus.Success)
        {
            _dialogService.ShowError(this, "AvailableMatches_RetrievalErrorTitle",
                RemoteMatchMessages.GetMessageResourceKey(status, false));
        }
    }

    private async void OnRefreshMatchesClick(object sender, RoutedEventArgs e)
    {
        await LoadMatches();
    }

    private async void OnJoinMatchClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button
            || button.Tag is not string matchCode
            || button.DataContext is not JoinableMatchItem item)
        {
            return;
        }

        ConfirmationDialogOptions options = new ConfirmationDialogOptions(
            "JoinMatch_ConfirmationTitle",
            "JoinMatch_ConfirmationMessage",
            "AvailableMatches_JoinButton",
            "Common_CancelButton")
        {
            MessageArguments = new object[] { item.Match.CreatorDisplayName }
        };
        if (!_dialogService.Confirm(this, options))
        {
            return;
        }

        await JoinRemoteMatch(matchCode);
    }

    private async Task JoinRemoteMatch(string code)
    {
        MatchJoiningViewModel? joining = _joining;
        if (joining == null)
        {
            return;
        }
        IsEnabled = false;
        try
        {
            MatchStatus status = await joining.JoinMatch(code);
            if (!CanUpdateMatchLists(joining))
            {
                return;
            }
            if (status == MatchStatus.Success)
            {
                LobbySnapshot lobby = joining.ReadJoinedLobby();
                NavigationService?.Navigate(new GamePage(
                    ClientRuntime.GetGameplayClient(_guestName != null),
                    ClientRuntime.GetMatchChatClient(_guestName != null),
                    lobby.MatchId, _guestName));
            }
            else
            {
                _dialogService.ShowError(this, "JoinMatch_PersistenceErrorTitle",
                    RemoteMatchMessages.GetMessageResourceKey(status, _guestName != null));
                await LoadMatches();
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            ReportMatchListFailure(exception, nameof(JoinRemoteMatch), joining);
        }
        finally
        {
            if (ReferenceEquals(joining, _joining))
            {
                IsEnabled = true;
            }
        }
    }

    private bool CanUpdateMatchLists(MatchJoiningViewModel joining)
    {
        return IsLoaded && ReferenceEquals(joining, _joining) && joining.IsCurrentSession();
    }

    private void ReportMatchListFailure(Exception exception, string operation,
        MatchJoiningViewModel joining)
    {
        if (CanUpdateMatchLists(joining))
        {
            ClientRuntime.Errors.ReportOperationFailure(exception, operation);
        }
        else
        {
            ClientRuntime.Errors.RecordFailure(exception, operation, LogLevel.Error);
        }
    }

    private void ShowJoinWarning(string resourceName)
    {
        _dialogService.ShowWarning(
            this,
            $"JoinMatch_{resourceName}Title",
            $"JoinMatch_{resourceName}Message");
    }

    private void OnSpectateMatchClick(object sender, RoutedEventArgs e)
    {
        if (_observation?.CanObserve != true || !_observation.IsCurrentSession()
            || sender is not Button button || button.Tag is not long matchId)
        {
            return;
        }
        NavigationService?.Navigate(new MatchInformationPage(
            ClientRuntime.GetGameplayClient(false), matchId));
    }

    private async void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        string previousCulture = LocalizationManager.Instance.CultureName;
        await LanguageChangeService.ConfirmSelection((ComboBox)sender);
        if (LocalizationManager.Instance.CultureName != previousCulture)
        {
            UpdateGuestIdentity();
            await LoadMatches();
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
