using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Resources;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Features.Gameplay;
using ReversiGameSystem.Game;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Profiles;
using ReversiGameSystem.Services;
using ReversiGameSystem.Validation;
using ChatMessage = ReversiGameSystem.Chat.ChatMessage;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Views;

public partial class GamePage : Page
{
    private const string RecoveryOperation = "GameplayConnectionRecovery";
    private const int ClockRefreshSeconds = 1;
    private const string AbandonMatchServerConnectionFailedTitleKey =
        "AbandonMatch_ServerConnectionFailedTitle";
    private const string AbandonMatchSuccessMessageKey = "AbandonMatch_SuccessMessage";
    private const string ChatMessageFormatKey = "Chat_MessageFormat";
    private const string ChatNoMessagesMessageKey = "Chat_NoMessagesMessage";
    private const string ChatPlayerMutedMessageKey = "Chat_PlayerMutedMessage";
    private const string ChatPlayerMutedTitleKey = "Chat_PlayerMutedTitle";
    private const string GameContinueMatchButtonKey = "Game_ContinueMatchButton";
    private const string GameCurrentTurnFormatKey = "Game_CurrentTurnFormat";
    private const string GameDarkPiecesNameKey = "Game_DarkPiecesName";
    private const string GameDrawResultMessageKey = "Game_DrawResultMessage";
    private const string GameInactivityResultMessageKey = "Game_InactivityResultMessage";
    private const string GameInconclusiveTitleKey = "Game_InconclusiveTitle";
    private const string GameConnectionLostResultMessageKey = "Game_ConnectionLostResultMessage";
    private const string GameServerConnectionFailedTitleKey = "Game_ServerConnectionFailedTitle";
    private const string GameReconnectionFailedMessageKey = "Game_ReconnectionFailedMessage";
    private const string GameLeaveConfirmationMessageKey = "Game_LeaveConfirmationMessage";
    private const string GameLeaveConfirmationTitleKey = "Game_LeaveConfirmationTitle";
    private const string GameLeaveMatchButtonKey = "Game_LeaveMatchButton";
    private const string GameLightPiecesNameKey = "Game_LightPiecesName";
    private const string GameMatchFinishedStatusKey = "Game_MatchFinishedStatus";
    private const string GameMatchResultTitleKey = "Game_MatchResultTitle";
    private const string GamePersistencePendingMessageKey = "Game_PersistencePendingMessage";
    private const string GamePresenceConnectedKey = "Game_PresenceConnected";
    private const string GamePresenceDisconnectedKey = "Game_PresenceDisconnected";
    private const string GamePresenceUnknownKey = "Game_PresenceUnknown";
    private const string GameScoreFormatKey = "Game_ScoreFormat";
    private const string GameTitleKey = "Game_Title";
    private const string GameVictoryMessageKey = "Game_VictoryMessage";
    private const string GameVictoryTitleKey = "Game_VictoryTitle";
    private const string MatchHistoryBackButtonKey = "MatchHistory_BackButton";
    private const string RemoteMatchCloseViewKey = "RemoteMatch_CloseView";
    private const string RemoteMatchMovesUnavailableKey = "RemoteMatch_MovesUnavailable";
    private readonly GameViewModel _viewModel;
    private readonly string? _guestName;
    private readonly DialogService _dialogs = new DialogService(LocalizationManager.Instance);
    private readonly InstructionsService _instructions =
        new InstructionsService(key => LocalizationManager.Instance[key]);
    private readonly DispatcherTimer _clock = new DispatcherTimer
    {
        Interval = TimeSpan.FromSeconds(ClockRefreshSeconds)
    };
    private bool _conclusionShown;
    private bool _reconnectionFailureShown;
    private bool _forfeitingMatch;
    private bool _chatFailureShown;

    internal GamePage(
        GameplayClient gameplay, MatchChatClient chat, long matchId, string? guestName)
    {
        _guestName = guestName;
        _viewModel = new GameViewModel(gameplay, chat, matchId, guestName != null,
            new DispatcherSynchronizationContext(Dispatcher));
        _viewModel.RecoveryOperationFailed += OnGameplayRecoveryFailure;
        _viewModel.ChatHistoryFailed += OnChatHistoryFailed;
        _viewModel.ChatQueryRejected += OnChatQueryRejected;
        InitializeComponent();
        chatMessageTextBox.MaxLength = ChatMessagePolicy.MaximumLength;
        DataContext = _viewModel;
        chatPanel.Visibility = Visibility.Hidden;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        _clock.Tick += OnClockTick;
    }

    internal bool IsShowingConclusion { get; private set; }

    private bool CanShowGameplayFeedback
    {
        get
        {
            return IsLoaded && !_conclusionShown;
        }
    }

    private bool CanShowConclusion
    {
        get
        {
            return CanShowGameplayFeedback && _viewModel.IsFinished
                && !_forfeitingMatch && !_viewModel.IsLeaving;
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs arguments)
    {
        _viewModel.PropertyChanged += OnViewModelChanged;
        gameBoardControl.SquareSelected += OnSquareSelected;
        if (!await LoadInitialMatch())
        {
            return;
        }

        RenderMatch();
        if (_conclusionShown || !IsLoaded)
        {
            return;
        }

        RenderMessages();
        _clock.Start();
        await LoadPlayerPictures();
    }

    private async Task LoadPlayerPictures()
    {
        try
        {
            ProfileStatus status = await _viewModel.LoadPlayerPictures(
                ClientRuntime.ProfileService, ClientRuntime.CurrentSession);
            RenderPlayerPictureResult(status);
        }
        catch (Exception exception) when (RemoteCall.IsDeclaredFault(exception)
            || exception is IOException or NotSupportedException or FormatException)
        {
            ReportPlayerPictureFailure(exception);
        }
    }

    private void RenderPlayerPictureResult(ProfileStatus status)
    {
        if (CanShowGameplayFeedback && status is not
            (ProfileStatus.Success or ProfileStatus.InvalidSession))
        {
            string key = status == ProfileStatus.ServiceUnavailable
                ? "Game_PlayerPicturesConnectionMessage" : "Game_PlayerPicturesUnavailableMessage";
            _dialogs.ShowWarning(this, "Game_PlayerPicturesUnavailableTitle", key);
        }
        if (IsLoaded)
        {
            RenderMatch();
        }
    }

    private void ReportPlayerPictureFailure(Exception exception)
    {
        ClientRuntime.Errors.RecordFailure(exception,
            nameof(GameViewModel.LoadPlayerPictures), LogLevel.Warning);
        if (CanShowGameplayFeedback)
        {
            string key = exception is FaultException<Proxy.ServiceFault>
                ? "Game_PlayerPicturesServerMessage" : "Game_PlayerPicturesUnavailableMessage";
            _dialogs.ShowWarning(this, "Game_PlayerPicturesUnavailableTitle", key);
        }
    }

    private async void OnUnloaded(object sender, RoutedEventArgs arguments)
    {
        _clock.Stop();
        _viewModel.PropertyChanged -= OnViewModelChanged;
        gameBoardControl.SquareSelected -= OnSquareSelected;
        await _viewModel.DeactivateMatch();
    }

    private void OnGameplayRecoveryFailure(Exception exception)
    {
        ReportGameplayFailure(exception, RecoveryOperation, "Game_RecoveryServerMessage");
        if (CanShowGameplayFeedback)
        {
            NavigateToMenu();
        }
    }

    private async void OnClockTick(object? sender, EventArgs arguments)
    {
        DateTime nowUtc = DateTime.UtcNow;
        _viewModel.UpdateClock(nowUtc);
        try
        {
            MatchStatus status = await _viewModel.RefreshExpiredTurn(nowUtc);
            await ApplyPlacementResult(status);
        }
        catch (FaultException<Proxy.ServiceFault> exception)
        {
            ReportGameplayFailure(exception, nameof(GameViewModel.RefreshExpiredTurn),
                "Game_TurnRefreshFailedMessage");
        }
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs arguments)
    {
        if (!IsLoaded)
        {
            return;
        }
        if (string.IsNullOrEmpty(arguments.PropertyName))
        {
            RenderMatch();
            RenderMessages();
        }
        else if (arguments.PropertyName == nameof(GameViewModel.MessageHistory))
        {
            RenderMessages();
        }
    }

    private void RenderMatch()
    {
        if (_conclusionShown)
        {
            return;
        }
        chatPanel.Visibility = _viewModel.IsChatVisible ? Visibility.Visible : Visibility.Hidden;
        if (!_viewModel.IsReady)
        {
            return;
        }
        MatchStateSnapshot state = _viewModel.State;
        LocalizationManager localization = LocalizationManager.Instance;
        DiscColor localColor =
            _viewModel.Information.AssignedSeatNumber == GameViewModel.OpponentSeat
                ? DiscColor.White : DiscColor.Black;
        gameBoardControl.SystemPlayerColor = _viewModel.SystemPlayerColor;
        gameBoardControl.BlackPlayerPicture = _viewModel.BlackPlayerPicture;
        gameBoardControl.WhitePlayerPicture = _viewModel.WhitePlayerPicture;
        RenderPlayerIndicators(state, localColor);
        RenderBoard(state, localColor);
        RenderParticipantConnection(creatorConnectionTextBlock, GameViewModel.CreatorSeat);
        RenderParticipantConnection(opponentConnectionTextBlock, GameViewModel.OpponentSeat);
        string leaveKey = _viewModel.IsFinished
            ? MatchHistoryBackButtonKey : RemoteMatchCloseViewKey;
        if (!_viewModel.IsFinished && _viewModel.IsParticipant)
        {
            leaveKey = GameLeaveMatchButtonKey;
        }
        leaveMatchButton.Content = localization[leaveKey];
        ShowConclusion();
        ShowReconnectionFailure();
    }

    private void RenderPlayerIndicators(MatchStateSnapshot state, DiscColor localColor)
    {
        LocalizationManager localization = LocalizationManager.Instance;
        creatorNameTextBlock.Text = _viewModel.GetPlayerDisplayName(GameViewModel.CreatorSeat);
        opponentNameTextBlock.Text = _viewModel.GetPlayerDisplayName(GameViewModel.OpponentSeat);
        creatorScoreTextBlock.Text = string.Format(
            localization[GameScoreFormatKey], state.BlackPieceCount);
        opponentScoreTextBlock.Text = string.Format(
            localization[GameScoreFormatKey], state.WhitePieceCount);
        turnTextBlock.Text = state.CurrentTurnSeatNumber.HasValue
            ? string.Format(localization[GameCurrentTurnFormatKey],
                _viewModel.GetPlayerDisplayName(state.CurrentTurnSeatNumber.Value))
            : localization[GameMatchFinishedStatusKey];
        creatorPieceViewbox.Child = gameBoardControl.CreatePlayerPiece(DiscColor.Black, localColor);
        opponentPieceViewbox.Child = gameBoardControl.CreatePlayerPiece(
            DiscColor.White, localColor);
    }

    private void RenderBoard(MatchStateSnapshot state, DiscColor localColor)
    {
        ReversiBoard board = GameViewModel.CreateBoard(state);
        if (_viewModel.CanPlacePiece)
        {
            gameBoardControl.ShowInteractiveBoard(
                board, localColor, board.GetValidMoves(localColor));
        }
        else
        {
            gameBoardControl.ShowBoard(board, localColor);
        }
        gameBoardControl.ShowPendingPosition(_viewModel.PendingPosition);
    }

    private void RenderParticipantConnection(TextBlock textBlock, int seatNumber)
    {
        bool isSystem = _viewModel.Information.Participants.Any(
            player => player.SeatNumber == seatNumber && player.IsSystem);
        textBlock.Visibility = isSystem ? Visibility.Hidden : Visibility.Visible;
        ParticipantConnectionState state = _viewModel.ReadParticipantConnection(seatNumber);
        string resourceKey = GamePresenceUnknownKey;
        Brush foreground = Brushes.Gray;
        if (state == ParticipantConnectionState.Connected)
        {
            resourceKey = GamePresenceConnectedKey;
            foreground = Brushes.ForestGreen;
        }
        else if (state == ParticipantConnectionState.Disconnected)
        {
            resourceKey = GamePresenceDisconnectedKey;
            foreground = Brushes.IndianRed;
        }
        textBlock.Text = LocalizationManager.Instance[resourceKey];
        textBlock.Foreground = foreground;
    }

    private async void OnSquareSelected(object? sender, BoardSquareSelectedEventArgs arguments)
    {
        MatchStatus status;
        try
        {
            status = await _viewModel.PlacePiece(arguments.Position);
        }
        catch (FaultException<Proxy.ServiceFault> exception)
        {
            ReportGameplayFailure(exception, nameof(GameViewModel.PlacePiece),
                "Game_MoveServerFailureMessage");
            await RefreshUncertainMatch();
            return;
        }
        await ApplyPlacementResult(status);
    }

    private bool CanShowPlacementFeedback(MatchStatus status)
    {
        return CanShowGameplayFeedback && status is not (MatchStatus.Success
            or MatchStatus.ServiceUnavailable or MatchStatus.StaleMatchStateVersion
            or MatchStatus.NotPlayersTurn or MatchStatus.InvalidSession);
    }

    private async Task ApplyPlacementResult(MatchStatus status)
    {
        if (!CanShowPlacementFeedback(status))
        {
            return;
        }
        _dialogs.ShowWarning(this, GameTitleKey,
            RemoteMatchMessages.GetMessageResourceKey(status));
        if (status is MatchStatus.InvalidMatchStateVersion or MatchStatus.MissingPlacement)
        {
            await RefreshUncertainMatch();
        }
        else if (status is MatchStatus.MatchNotFound or MatchStatus.InvalidMatchId
            or MatchStatus.MatchNotInProgress)
        {
            NavigateToMenu();
        }
    }

    private void RenderMessages()
    {
        if (_conclusionShown || !_viewModel.IsChatVisible)
        {
            return;
        }
        if (_viewModel.IsChatReady)
        {
            _chatFailureShown = false;
        }
        chatMessagesListBox.Items.Clear();
        foreach (ChatMessage message in _viewModel.MessageHistory)
        {
            chatMessagesListBox.Items.Add(string.Format(
                LocalizationManager.Instance[ChatMessageFormatKey],
                _viewModel.GetPlayerDisplayName(message.SenderSeatNumber), message.Content));
        }
        if (chatMessagesListBox.Items.Count == 0)
        {
            string messageKey = _viewModel.IsChatReady
                ? ChatNoMessagesMessageKey : "Chat_HistoryUnavailableStatus";
            chatMessagesListBox.Items.Add(LocalizationManager.Instance[messageKey]);
        }
        chatMessagesListBox.ScrollIntoView(
            chatMessagesListBox.Items[chatMessagesListBox.Items.Count - 1]);
    }

    private void OnChatScrollChanged(object sender, ScrollChangedEventArgs arguments)
    {
        if (arguments.ExtentHeightChange != 0 && arguments.OriginalSource is ScrollViewer scroll)
        {
            scroll.ScrollToEnd();
        }
    }

    private async void OnSendMessageClick(object sender, RoutedEventArgs arguments)
    {
        await SendChatMessage();
    }

    private async void OnChatMessageKeyDown(object sender, KeyEventArgs arguments)
    {
        if (arguments.Key == Key.Enter)
        {
            arguments.Handled = true;
            await SendChatMessage();
        }
    }

    private async Task SendChatMessage()
    {
        if (!_viewModel.CanSendMessage)
        {
            return;
        }
        if (sendMessageButton.IsKeyboardFocused)
        {
            chatMessageTextBox.Focus();
        }
        ChatStatus status;
        try
        {
            status = await _viewModel.SendChatMessage();
        }
        catch (FaultException<Proxy.ServiceFault> exception)
        {
            ReportChatFailure(exception, nameof(GameViewModel.SendChatMessage),
                "Chat_SendUnconfirmedMessage");
            return;
        }
        await ApplyChatSubmissionResult(status);
    }

    private async Task ApplyChatSubmissionResult(ChatStatus status)
    {
        if (!CanShowGameplayFeedback || status == ChatStatus.Success
            || status == ChatStatus.InvalidSession)
        {
            return;
        }
        if (status is ChatStatus.MatchNotInProgress or ChatStatus.MatchNotFound)
        {
            await RefreshUncertainMatch();
            return;
        }
        if (status == ChatStatus.ServiceUnavailable)
        {
            if (!_viewModel.IsRecovering)
            {
                _dialogs.ShowError(this, "Chat_SendFailureTitle", "Chat_SendConnectionMessage");
            }
        }
        else if (status == ChatStatus.PlayerMuted && _viewModel.MuteEndsAtUtc.HasValue)
        {
            string endTime = LocalDateTimeFormatter.Format(_viewModel.MuteEndsAtUtc.Value,
                CultureInfo.GetCultureInfo(LocalizationManager.Instance.CultureName));
            _dialogs.ShowWarning(this, ChatPlayerMutedTitleKey, ChatPlayerMutedMessageKey, endTime);
        }
        else
        {
            _dialogs.ShowError(this, SelectChatFailureTitle(status),
                RemoteMatchMessages.GetMessageResourceKey(status));
        }
    }

    private void OnChatHistoryFailed(Exception exception, string operation)
    {
        if (exception is FaultException<Proxy.SessionFault> sessionFault
            && sessionFault.Detail.Reason == Proxy.SessionFailure.InvalidSession)
        {
            return;
        }
        string key = exception is FaultException<Proxy.ServiceFault>
            ? "Chat_HistoryUnavailableMessage" : "Chat_RecoveryFailedMessage";
        ReportChatFailure(exception, operation, key);
    }

    private void ReportChatFailure(Exception exception, string operation, string messageKey)
    {
        ClientRuntime.Errors.RecordFailure(exception, operation, LogLevel.Error);
        if (IsLoaded && !_conclusionShown && !_chatFailureShown)
        {
            _chatFailureShown = true;
            string titleKey = messageKey == "Chat_SendUnconfirmedMessage"
                ? "Chat_SendFailureTitle" : "Chat_HistoryFailureTitle";
            _dialogs.ShowError(this, titleKey, messageKey);
        }
    }

    private void OnChatQueryRejected(ChatStatus status)
    {
        if (!IsLoaded || _conclusionShown || _chatFailureShown
            || status == ChatStatus.InvalidSession || _viewModel.IsRecovering)
        {
            return;
        }
        if (status is ChatStatus.MatchNotInProgress or ChatStatus.MatchNotFound)
        {
            _ = RefreshUncertainMatch();
            return;
        }
        _chatFailureShown = true;
        string key = status == ChatStatus.ServiceUnavailable
            ? "Chat_HistoryConnectionMessage" : RemoteMatchMessages.GetMessageResourceKey(status);
        _dialogs.ShowError(this, "Chat_HistoryFailureTitle", key);
    }

    private static string SelectChatFailureTitle(ChatStatus status)
    {
        string key = status switch
        {
            ChatStatus.EmptyMessage => "Chat_EmptyMessageTitle",
            ChatStatus.MessageTooLong => "Chat_MessageTooLongTitle",
            ChatStatus.MessageBlocked => "Chat_MessageBlockedTitle",
            ChatStatus.PlayerMuted => ChatPlayerMutedTitleKey,
            ChatStatus.Unauthorized => "Chat_UnauthorizedTitle",
            ChatStatus.RateLimitExceeded => "Chat_RateLimitTitle",
            _ => "Chat_SendFailureTitle"
        };
        return key;
    }

    private void OnInformationClick(object sender, RoutedEventArgs arguments)
    {
        if (!_viewModel.IsReady)
        {
            _dialogs.ShowInformation(this, GameTitleKey, RemoteMatchMovesUnavailableKey);
            return;
        }
        string colorKey = _viewModel.Information.AssignedSeatNumber == GameViewModel.OpponentSeat
            ? GameLightPiecesNameKey : GameDarkPiecesNameKey;
        try
        {
            InstructionsContent content = _instructions.LoadForMatch(
                LocalizationManager.Instance[colorKey], _viewModel.Information.TurnDurationSeconds);
            DialogService.ShowMessage(this, content.Title, content.Message);
        }
        catch (Exception exception) when (exception is MissingManifestResourceException
            or MissingSatelliteAssemblyException or FormatException)
        {
            ReportGameplayFailure(exception, nameof(InstructionsService),
                "Game_InstructionsUnavailableMessage");
        }
    }

    private async void OnLanguageSelectionChanged(
        object sender, SelectionChangedEventArgs arguments)
    {
        await LanguageChangeService.ConfirmSelection((ComboBox)sender);
    }

    private void ShowConclusion()
    {
        if (!CanShowConclusion)
        {
            return;
        }
        RemoteMatchConclusion? conclusion = _viewModel.State.Conclusion;
        if (conclusion == null)
        {
            return;
        }
        _conclusionShown = true;
        string message = GameDrawResultMessageKey;
        string title = GameMatchResultTitleKey;
        object[] arguments = Array.Empty<object>();
        if (conclusion.Reason == RemoteMatchEndReason.ConnectionLost
            || _viewModel.State.State == ConfirmedMatchState.Inconclusive)
        {
            message = GameConnectionLostResultMessageKey;
            title = GameInconclusiveTitleKey;
        }
        else if (conclusion.WinnerSeatNumber.HasValue)
        {
            message = conclusion.Reason == RemoteMatchEndReason.Inactivity
                ? GameInactivityResultMessageKey : GameVictoryMessageKey;
            title = conclusion.Reason == RemoteMatchEndReason.Inactivity
                ? GameMatchResultTitleKey : GameVictoryTitleKey;
            arguments = new object[]
                {
                    _viewModel.GetPlayerDisplayName(conclusion.WinnerSeatNumber.Value)
                };
        }
        ShowConclusionMessage(title, message, arguments);
        NavigateToMenu();
    }

    private void ShowConclusionMessage(string titleKey, string messageKey,
        params object[] arguments)
    {
        LocalizationManager localization = LocalizationManager.Instance;
        string message = string.Format(CultureInfo.CurrentCulture,
            localization[messageKey], arguments);
        if (_viewModel.State.Conclusion?.IsPersistencePending == true)
        {
            message += Environment.NewLine + Environment.NewLine
                + localization[GamePersistencePendingMessageKey];
        }
        _clock.Stop();
        IsShowingConclusion = true;
        try
        {
            DialogService.ShowMessage(this, localization[titleKey], message);
        }
        finally
        {
            IsShowingConclusion = false;
        }
    }

    private async void OnLeaveMatchClick(object sender, RoutedEventArgs arguments)
    {
        if (_viewModel.IsLeaving)
        {
            return;
        }
        if (_viewModel.IsRecovering || _viewModel.RecoveryFailed || _viewModel.IsFinished)
        {
            NavigateToMenu();
            return;
        }
        if (!ConfirmLeavingMatch())
        {
            return;
        }
        if (!_viewModel.CanForfeit)
        {
            NavigateToMenu();
            return;
        }
        await ForfeitMatchAndLeave();
    }

    private bool ConfirmLeavingMatch()
    {
        string messageKey = RemoteMatchCloseViewKey;
        string confirmKey = RemoteMatchCloseViewKey;
        object[] messageArguments = Array.Empty<object>();
        if (_viewModel.CanForfeit)
        {
            messageKey = GameLeaveConfirmationMessageKey;
            confirmKey = GameLeaveMatchButtonKey;
            int opponent = _viewModel.Information.AssignedSeatNumber == GameViewModel.CreatorSeat
                ? GameViewModel.OpponentSeat : GameViewModel.CreatorSeat;
            messageArguments = new object[] { _viewModel.GetPlayerDisplayName(opponent) };
        }
        ConfirmationDialogOptions options = new ConfirmationDialogOptions(
            GameLeaveConfirmationTitleKey, messageKey, confirmKey, GameContinueMatchButtonKey)
        {
            MessageArguments = messageArguments
        };
        return _dialogs.Confirm(this, options);
    }

    private async Task ForfeitMatchAndLeave()
    {
        MatchStatus status;
        _forfeitingMatch = true;
        try
        {
            status = await _viewModel.ForfeitMatch();
        }
        catch (FaultException<Proxy.ServiceFault> exception)
        {
            ReportGameplayFailure(exception, nameof(GameViewModel.ForfeitMatch),
                "AbandonMatch_PersistenceErrorMessage");
            await RefreshUncertainMatch();
            return;
        }
        finally
        {
            _forfeitingMatch = false;
        }
        if (IsLoaded && status == MatchStatus.Success)
        {
            _conclusionShown = true;
            ShowConclusionMessage(GameMatchResultTitleKey,
                AbandonMatchSuccessMessageKey);
            NavigateToMenu();
        }
        else if (IsLoaded && status != MatchStatus.ServiceUnavailable
            && status != MatchStatus.MatchNotInProgress && status != MatchStatus.InvalidSession)
        {
            _dialogs.ShowError(this, AbandonMatchServerConnectionFailedTitleKey,
                RemoteMatchMessages.GetMessageResourceKey(status));
        }
    }

    private void NavigateToMenu()
    {
        NavigationService?.Navigate(_guestName == null
            ? new MainMenuPage() : new MainMenuPage(_guestName));
    }

    private void ShowReconnectionFailure()
    {
        if (_reconnectionFailureShown || _conclusionShown || !_viewModel.RecoveryFailed
            || !IsLoaded)
        {
            return;
        }

        _reconnectionFailureShown = true;
        _dialogs.ShowError(
            this,
            GameServerConnectionFailedTitleKey,
            GameReconnectionFailedMessageKey);
        NavigateToMenu();
    }
}
