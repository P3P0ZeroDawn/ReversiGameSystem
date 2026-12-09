using System;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Game;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views.Controls;

namespace ReversiGameSystem.Views;

public partial class AvailableMatchesPage : Page
{
    private const int SpectatorSectionMinimumHeight = 60;
    private const int SpectatorSectionRowWeight = 2;
    private const string MatchListConnectionFailedMessageKey =
        "AvailableMatches_ConnectionFailedMessage";

    private readonly string? _guestName;
    private readonly MatchCatalogClient? _providedCatalog;
    private readonly DialogService _dialogService = new DialogService(LocalizationManager.Instance);

    private bool _loading;
    private MatchCatalogClient? _catalogClient;
    private ObservableMatchesViewModel? _observation;
    private MatchJoiningViewModel? _joining;

    public AvailableMatchesPage() : this(null, null)
    {
    }

    public AvailableMatchesPage(string guestName) : this(null, guestName)
    {
    }

    internal AvailableMatchesPage(MatchCatalogClient? catalogClient, string? guestName)
    {
        _providedCatalog = catalogClient;
        _guestName = guestName;
        InitializeComponent();
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
        if (guestName != null)
        {
            UpdateGuestIdentity();
            guestIdentityPanel.Visibility = Visibility.Visible;
        }
    }

    private async void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        ClientSession session = ClientRuntime.CurrentSession;
        bool canObserve = _guestName == null && !session.IsGuest && session.AccountId.HasValue;
        MatchCatalogClient catalogClient = _providedCatalog
            ?? ClientRuntime.GetMatchCatalogClient(_guestName != null);
        _catalogClient = catalogClient;
        _catalogClient.AvailableMatchesChanged += OnAvailableMatchesChanged;
        _catalogClient.ObservableMatchesChanged += OnObservableMatchesChanged;
        _joining = new MatchJoiningViewModel(
            _catalogClient,
            ClientRuntime.GetMatchLobbyClient(_guestName != null),
            session);
        availableMatchesItemsControl.SetBinding(ItemsControl.ItemsSourceProperty,
            new Binding(nameof(MatchJoiningViewModel.Matches)) { Source = _joining });
        _observation = new ObservableMatchesViewModel(
            session,
            canObserve ? _catalogClient : null);
        ConfigureSpectatorSection(canObserve);

        if (!await OpenCatalogChannel(catalogClient))
        {
            return;
        }

        if (!IsLoaded)
        {
            _ = catalogClient.StopCatalog();
            return;
        }

        await LoadMatches(true);
        if (IsLoaded && canObserve && _observation != null)
        {
            await LoadObservableMatches(_observation);
        }
    }

    private void ConfigureSpectatorSection(bool canObserve)
    {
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
    }

    private async Task<bool> OpenCatalogChannel(MatchCatalogClient catalogClient)
    {
        try
        {
            MatchStatus status = await catalogClient.StartCatalog(CancellationToken.None);
            if (!IsLoaded)
            {
                return false;
            }
            if (status != MatchStatus.Success)
            {
                string messageKey = status == MatchStatus.ServiceUnavailable
                    ? MatchListConnectionFailedMessageKey
                    : RemoteMatchMessages.GetMessageResourceKey(status, _guestName != null);
                emptyMatchesTextBlock.SetBinding(TextBlock.TextProperty,
                    new Binding("[" + messageKey + "]") { Source = LocalizationManager.Instance });
                emptyObservableMatchesTextBlock.SetBinding(TextBlock.TextProperty,
                    new Binding("[" + messageKey + "]") { Source = LocalizationManager.Instance });
                _dialogService.ShowError(this, "AvailableMatches_RetrievalErrorTitle", messageKey);
                return false;
            }
            return true;
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            if (IsLoaded)
            {
                ClientRuntime.Errors.ReportOperationFailure(exception,
                    nameof(MatchCatalogClient.StartCatalog),
                    "AvailableMatches_CatalogLoadFailureMessage");
            }
            else
            {
                ClientRuntime.Errors.RecordFailure(exception,
                    nameof(MatchCatalogClient.StartCatalog), LogLevel.Error);
            }
            return false;
        }
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        if (_catalogClient != null)
        {
            _catalogClient.AvailableMatchesChanged -= OnAvailableMatchesChanged;
            _catalogClient.ObservableMatchesChanged -= OnObservableMatchesChanged;
            _ = _catalogClient.StopCatalog();
            _catalogClient = null;
        }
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
                CodeKind = CodeKind.Match,
                InitialText = initialText
            };

            TextInputDialogWindow dialog =
                new TextInputDialogWindow(options, LocalizationManager.Instance)
                {
                    Owner = Window.GetWindow(this)
                };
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
            MatchStatus status = await JoinRemoteMatch(code);
            if (!IsLoaded || status is not (MatchStatus.InvalidMatchCode
                or MatchStatus.MatchNotFound or MatchStatus.MatchCodeUnavailable
                or MatchStatus.MatchNotWaiting or MatchStatus.CannotJoinOwnMatch))
            {
                return;
            }
        }
    }

    private async Task LoadMatches(bool disablePage)
    {
        MatchJoiningViewModel? joining = _joining;
        if (_loading || joining == null)
        {
            return;
        }
        _loading = true;
        if (disablePage)
        {
            IsEnabled = false;
        }
        try
        {
            await LoadJoinableMatches(joining);
        }
        catch (OperationCanceledException) when (!joining.IsCurrentSession())
        {
            joining.StopJoiningMatches();
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            ReportMatchListFailure(exception,
                nameof(MatchJoiningViewModel.LoadAvailableMatches), joining);
        }
        finally
        {
            if (ReferenceEquals(joining, _joining))
            {
                _loading = false;
                if (disablePage)
                {
                    IsEnabled = true;
                }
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
        if (status == MatchStatus.SubmissionInProgress)
        {
            return status;
        }
        string messageKey = status switch
        {
            MatchStatus.Success => "AvailableMatches_EmptyMessage",
            MatchStatus.ServiceUnavailable => MatchListConnectionFailedMessageKey,
            _ => RemoteMatchMessages.GetMessageResourceKey(status, _guestName != null)
        };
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
        if (!observation.CanObserve)
        {
            return;
        }
        try
        {
            emptyObservableMatchesTextBlock.SetBinding(TextBlock.TextProperty,
                new Binding("[AvailableMatches_LoadingMessage]")
                {
                    Source = LocalizationManager.Instance
                });
            MatchStatus status = await observation.LoadObservableMatches();
            if (!IsLoaded
                || !observation.IsCurrentSession()
                || status == MatchStatus.SubmissionInProgress)
            {
                return;
            }

            string messageKey = status switch
            {
                MatchStatus.Success => "AvailableMatches_NoSpectatableMessage",
                MatchStatus.ServiceUnavailable => MatchListConnectionFailedMessageKey,
                _ => RemoteMatchMessages.GetMessageResourceKey(status, false)
            };
            emptyObservableMatchesTextBlock.SetBinding(TextBlock.TextProperty,
                new Binding("[" + messageKey + "]") { Source = LocalizationManager.Instance });
            if (status != MatchStatus.Success)
            {
                _dialogService.ShowError(this, "AvailableMatches_RetrievalErrorTitle",
                    messageKey);
            }
        }
        catch (OperationCanceledException) when (!observation.IsCurrentSession())
        {
            observation.StopLoadingMatches();
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            if (IsLoaded && observation.IsCurrentSession())
            {
                emptyObservableMatchesTextBlock.SetBinding(TextBlock.TextProperty,
                    new Binding("[AvailableMatches_RetrievalErrorMessage]")
                    {
                        Source = LocalizationManager.Instance
                    });
                ClientRuntime.Errors.ReportOperationFailure(
                    exception,
                    nameof(ObservableMatchesViewModel.LoadObservableMatches),
                    "AvailableMatches_LoadFailureMessage");
            }
            else
            {
                ClientRuntime.Errors.RecordFailure(
                    exception,
                    nameof(LoadObservableMatches),
                    LogLevel.Error);
            }
        }
    }

    private void OnAvailableMatchesChanged()
    {
        async void RefreshAvailableMatches()
        {
            if (IsLoaded)
            {
                await LoadMatches(false);
            }
        }

        Dispatcher.BeginInvoke(new Action(RefreshAvailableMatches));
    }

    private void OnObservableMatchesChanged()
    {
        async void RefreshObservableMatches()
        {
            if (IsLoaded && _observation != null)
            {
                await LoadObservableMatches(_observation);
            }
        }

        Dispatcher.BeginInvoke(new Action(RefreshObservableMatches));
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

    private async Task<MatchStatus> JoinRemoteMatch(string code)
    {
        MatchJoiningViewModel? joining = _joining;
        if (joining == null)
        {
            return MatchStatus.InvalidSession;
        }
        MatchStatus status = MatchStatus.ServiceUnavailable;
        IsEnabled = false;
        try
        {
            status = await joining.JoinMatch(code);
            if (!CanUpdateMatchLists(joining))
            {
                return MatchStatus.InvalidSession;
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
                await LoadMatches(false);
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            status = MatchStatus.ServiceUnavailable;
            ReportMatchListFailure(exception, nameof(JoinRemoteMatch), joining);
        }
        finally
        {
            if (ReferenceEquals(joining, _joining))
            {
                IsEnabled = true;
            }
        }
        return status;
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
            string messageKey = operation == nameof(MatchJoiningViewModel.LoadAvailableMatches)
                ? "AvailableMatches_JoinableLoadFailureMessage" : "Client_OperationFailedMessage";
            ClientRuntime.Errors.ReportOperationFailure(exception, operation, messageKey);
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
            _joining?.RefreshLanguage();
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
