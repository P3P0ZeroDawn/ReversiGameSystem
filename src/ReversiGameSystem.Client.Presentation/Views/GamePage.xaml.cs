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
    private const string GameChatTitleKey = "Game_ChatTitle";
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
    private const string GeneralDateTimeFormat = "g";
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

    internal GamePage(
        GameplayClient gameplay, MatchChatClient chat, long matchId, string? guestName)
    {
        _guestName = guestName;
        _viewModel = new GameViewModel(gameplay, chat, matchId, guestName != null,
            new DispatcherSynchronizationContext(Dispatcher));
        _viewModel.UnexpectedRecoveryFailure += OnUnexpectedGameplayFailure;
        _viewModel.ChatHistoryFailed += OnChatHistoryFailed;
        InitializeComponent();
        chatMessageTextBox.MaxLength = ChatMessagePolicy.MaximumLength;
        DataContext = _viewModel;
        chatPanel.Visibility = Visibility.Hidden;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        _clock.Tick += OnClockTick;
    }

    internal bool IsShowingConclusion { get; private set; }

    private async void OnLoaded(object sender, RoutedEventArgs arguments)
    {
        _viewModel.PropertyChanged += OnViewModelChanged;
        gameBoardControl.SquareSelected += OnSquareSelected;
        await _viewModel.ActivateMatch();
        if (!IsLoaded)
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
            if (IsLoaded && !_conclusionShown && status != ProfileStatus.Success)
            {
                _dialogs.ShowWarning(this,
                    "Game_PlayerPicturesUnavailableTitle",
                    "Game_PlayerPicturesUnavailableMessage");
            }
            if (IsLoaded)
            {
                RenderMatch();
            }
        }
        catch (Exception exception) when (RemoteCall.IsDeclaredFault(exception)
            || exception is IOException or NotSupportedException or FormatException)
        {
            if (IsLoaded && !_conclusionShown)
            {
                ClientRuntime.Errors.ReportOperationFailure(
                    exception, nameof(GameViewModel.LoadPlayerPictures));
            }
            else
            {
                ClientRuntime.Errors.RecordFailure(exception,
                    nameof(GameViewModel.LoadPlayerPictures), LogLevel.Error);
            }
        }
    }

    private async void OnUnloaded(object sender, RoutedEventArgs arguments)
    {
        _clock.Stop();
        _viewModel.PropertyChanged -= OnViewModelChanged;
        gameBoardControl.SquareSelected -= OnSquareSelected;
        await _viewModel.DeactivateMatch();
    }

    private static void OnUnexpectedGameplayFailure(Exception exception)
    {
        if (Application.Current is App application)
        {
            application.ReportBackgroundFailure(exception, RecoveryOperation);
        }
        else
        {
            throw new InvalidOperationException("The client failure boundary is unavailable.",
                exception);
        }
    }

    private void OnClockTick(object? sender, EventArgs arguments)
    {
        _viewModel.UpdateClock(DateTime.UtcNow);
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
        MatchStatus status = await _viewModel.PlacePiece(arguments.Position);
        if (IsLoaded && status != MatchStatus.Success && status != MatchStatus.ServiceUnavailable
            && status != MatchStatus.StaleMatchStateVersion && status != MatchStatus.NotPlayersTurn)
        {
            _dialogs.ShowWarning(this, GameTitleKey,
                RemoteMatchMessages.GetMessageResourceKey(status));
        }
    }

    private void RenderMessages()
    {
        if (_conclusionShown || !_viewModel.IsChatVisible)
        {
            return;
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
        if (!IsLoaded || _conclusionShown || status == ChatStatus.Success
            || status == ChatStatus.ServiceUnavailable)
        {
            return;
        }
        if (status == ChatStatus.PlayerMuted && _viewModel.MuteEndsAtUtc.HasValue)
        {
            string endTime = _viewModel.MuteEndsAtUtc.Value.ToLocalTime().ToString(
                GeneralDateTimeFormat,
                CultureInfo.GetCultureInfo(LocalizationManager.Instance.CultureName));
            _dialogs.ShowWarning(this, ChatPlayerMutedTitleKey, ChatPlayerMutedMessageKey, endTime);
        }
        else
        {
            _dialogs.ShowError(this, GameChatTitleKey,
                RemoteMatchMessages.GetMessageResourceKey(status));
        }
    }

    private void OnChatHistoryFailed(Exception exception, string operation)
    {
        ReportChatFailure(exception, operation, "Chat_HistoryUnavailableMessage");
    }

    private void ReportChatFailure(Exception exception, string operation, string messageKey)
    {
        if (IsLoaded && !_conclusionShown)
        {
            ClientRuntime.Errors.ReportOperationFailure(exception, operation, messageKey);
        }
        else
        {
            ClientRuntime.Errors.RecordFailure(exception, operation, LogLevel.Error);
        }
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
            ClientRuntime.Errors.ReportOperationFailure(exception, nameof(InstructionsService));
        }
    }

    private async void OnLanguageSelectionChanged(
        object sender, SelectionChangedEventArgs arguments)
    {
        await LanguageChangeService.ConfirmSelection((ComboBox)sender);
    }

    private void ShowConclusion()
    {
        if (!_viewModel.IsFinished || _conclusionShown || _forfeitingMatch
            || _viewModel.IsLeaving || !IsLoaded)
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
            && status != MatchStatus.MatchNotInProgress)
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
