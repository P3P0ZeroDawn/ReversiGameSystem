using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Game;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Profiles;
using ReversiGameSystem.Services;
using ReversiGameSystem.Validation;
using ChatMessage = ReversiGameSystem.Chat.ChatMessage;
using MatchInformation = ReversiGameSystem.Matches.MatchInformation;

namespace ReversiGameSystem.Features.Gameplay;

internal sealed class GameViewModel : INotifyPropertyChanged
{
    internal const int CreatorSeat = 1;
    internal const int OpponentSeat = 2;
    private const string UnansweredMoveMessageKey = "Game_UnansweredMoveMessage";
    private const string RecoveredConnectionMessageKey = "Game_RecoveredConnectionMessage";
    private const string UpdatedBoardMessageKey = "Game_UpdatedBoardMessage";
    private const char BlackCell = 'B';
    private const char WhiteCell = 'W';
    private const char EmptyCell = '.';
    private const string ReconnectingMessageKey = "Game_Reconnecting";
    private const string ReconnectionFailedMessageKey = "Game_ReconnectionFailed";
    private const string PlayerMutedMessageKey = "Chat_PlayerMutedMessage";
    private const string AbandonmentReasonKey = "MatchHistory_AbandonmentReason";
    private const string ConnectionLostReasonKey = "MatchHistory_ConnectionLostReason";
    private const string UnavailablePlayerNameKey = "AccountInformation_UnavailableValue";
    private const string SystemPlayerNameKey = "Game_SystemPlayerName";
    private MatchPlayerPictures? _playerPictures;
    private readonly GameplayClient _gameplay;
    private readonly MatchChatClient _chat;
    private readonly SynchronizationContext _presentationContext;
    private readonly long _matchId;
    private readonly bool _isGuest;
    private bool _active;
    private bool _loading;
    private bool _placing;
    private bool _checkingExpiredTurn;
    private bool _needsStateRefresh;
    private bool _sending;
    private bool _leaving;
    private bool _chatReady;
    private bool _recovering;
    private bool _recoveryFailed;
    private bool _muted;
    private static readonly TimeSpan SendingNoticeDelay = TimeSpan.FromMilliseconds(500);
    private BoardPosition? _pendingPosition;
    private long _pendingVersion;
    private bool _showSendingNotice;
    private string _statusMessageResourceKey = string.Empty;
    private string _recoveryMessageResourceKey = ReconnectingMessageKey;

    internal GameViewModel(GameplayClient gameplay, MatchChatClient chat, long matchId,
        bool isGuest, SynchronizationContext presentationContext)
    {
        _gameplay = gameplay ?? throw new ArgumentNullException(nameof(gameplay));
        _chat = chat ?? throw new ArgumentNullException(nameof(chat));
        _matchId = matchId;
        _isGuest = isGuest;
        _presentationContext = presentationContext
            ?? throw new ArgumentNullException(nameof(presentationContext));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    internal event Action<Exception>? RecoveryOperationFailed;
    internal event Action<Exception, string>? ChatHistoryFailed;
    internal event Action<ChatStatus>? ChatQueryRejected;
    internal MatchStatus LoadStatus { get; private set; }
    public TurnCountdownViewModel Countdown { get; } = new TurnCountdownViewModel();
    public string MessageText { get; set; } = string.Empty;
    public bool IsReady { get; private set; }
    public bool IsRecovering
    {
        get
        {
            return _recovering;
        }
    }
    public bool RecoveryFailed
    {
        get
        {
            return _recoveryFailed;
        }
    }
    private bool CanRefreshExpiredTurn
    {
        get
        {
            return _active && IsReady && !_checkingExpiredTurn && !_placing && !_leaving
                && !IsRecovering && !_recoveryFailed && !_needsStateRefresh;
        }
    }

    public bool IsLeaving
    {
        get
        {
            return _leaving;
        }
    }
    public bool IsMuted
    {
        get
        {
            return _muted;
        }
    }
    public DateTime? MuteEndsAtUtc
    {
        get
        {
            return _chat.MuteEndsAtUtc;
        }
    }
    public MatchInformation Information
    {
        get
        {
            return _gameplay.ReadMatchInformation(_matchId);
        }
    }
    public MatchStateSnapshot State
    {
        get
        {
            return _gameplay.ReadMatchState(_matchId);
        }
    }
    public bool IsFinished
    {
        get
        {
            return _gameplay.HasMatchState(_matchId)
                && (State.State == ConfirmedMatchState.Finished
                    || State.State == ConfirmedMatchState.Inconclusive);
        }
    }
    public BitmapSource? BlackPlayerPicture
    {
        get
        {
            return _playerPictures?.BlackPlayerPicture;
        }
    }

    public BitmapSource? WhitePlayerPicture
    {
        get
        {
            return _playerPictures?.WhitePlayerPicture;
        }
    }

    public bool IsParticipant
    {
        get
        {
            return IsReady && Information.AssignedSeatNumber.HasValue;
        }
    }
    public bool CanForfeit
    {
        get
        {
            return IsParticipant && !_needsStateRefresh && !IsFinished
                && State.State == ConfirmedMatchState.InProgress;
        }
    }
    public DiscColor SystemPlayerColor
    {
        get
        {
            DiscColor color = DiscColor.Empty;
            if (IsReady)
            {
                foreach (MatchParticipant participant in Information.Participants)
                {
                    if (participant.IsSystem)
                    {
                        color = participant.SeatNumber == CreatorSeat
                            ? DiscColor.Black : DiscColor.White;
                        break;
                    }
                }
            }
            return color;
        }
    }

    public bool IsChatVisible
    {
        get
        {
            return IsReady && !_isGuest
                && !Information.Participants.Any(player => player.IsSystem || player.IsGuest);
        }
    }
    public bool CanWriteMessage
    {
        get
        {
            return _active && IsChatVisible && _chatReady && !_muted
                && !IsRecovering && !_recoveryFailed && !IsFinished;
        }
    }
    public bool IsChatReady
    {
        get
        {
            return _chatReady;
        }
    }
    public bool CanSendMessage
    {
        get
        {
            return CanWriteMessage && !_sending;
        }
    }
    public bool IsMessageReadOnly
    {
        get
        {
            return _sending;
        }
    }
    public bool CanLeave
    {
        get
        {
            return !_leaving;
        }
    }
    public bool CanPlacePiece
    {
        get
        {
            return _active && IsParticipant && !_placing && !_needsStateRefresh
                && !IsRecovering && !_recoveryFailed
                && State.State == ConfirmedMatchState.InProgress
                && State.CurrentTurnSeatNumber == Information.AssignedSeatNumber;
        }
    }
    public string StatusText
    {
        get
        {
            string text = string.Empty;
            LocalizationManager localization = LocalizationManager.Instance;
            if (IsFinished)
            {
                text = ReadFinishedMatchStatus();
            }
            else if (IsRecovering || _recoveryFailed)
            {
                string key = IsRecovering
                    ? _recoveryMessageResourceKey : ReconnectionFailedMessageKey;
                text = localization[key];
            }
            else if (_needsStateRefresh)
            {
                text = localization["Game_WaitingForBoardMessage"];
            }
            else if (_placing && _showSendingNotice)
            {
                text = localization["Game_SendingMoveMessage"];
            }
            else if (_checkingExpiredTurn)
            {
                text = localization["Game_CheckingTurnMessage"];
            }
            else
            {
                text = ReadIdleStatusText();
            }
            return text;
        }
    }
    public ChatMessage[] MessageHistory
    {
        get
        {
            return _chat.ReadMessages(_matchId);
        }
    }

    private string ReadIdleStatusText()
    {
        LocalizationManager localization = LocalizationManager.Instance;
        string text = string.Empty;
        if (_muted && MuteEndsAtUtc.HasValue)
        {
            string endTime = LocalDateTimeFormatter.Format(MuteEndsAtUtc.Value,
                CultureInfo.GetCultureInfo(localization.CultureName));
            text = string.Format(localization[PlayerMutedMessageKey], endTime);
        }
        else if (_statusMessageResourceKey.Length > 0)
        {
            string key = _statusMessageResourceKey;
            text = key is UpdatedBoardMessageKey or RecoveredConnectionMessageKey
                ? ReadConfirmedTurnText(key) : localization[key];
        }
        return text;
    }

    private string ReadConfirmedTurnText(string key)
    {
        LocalizationManager localization = LocalizationManager.Instance;
        if (CanPlacePiece)
        {
            key += "Ready";
        }
        else if (State.CurrentTurnSeatNumber.HasValue)
        {
            key += "Opponent";
        }
        return localization[key];
    }

    private string ReadFinishedMatchStatus()
    {
        string? key = State.Conclusion?.Reason switch
        {
            RemoteMatchEndReason.Abandonment => AbandonmentReasonKey,
            RemoteMatchEndReason.ConnectionLost => ConnectionLostReasonKey,
            _ => null
        };
        return key == null ? string.Empty : LocalizationManager.Instance[key];
    }

    internal async Task<ProfileStatus> LoadPlayerPictures(
        PlayerProfileClient profiles, ClientSession session)
    {
        if (!_active || !IsReady)
        {
            return ProfileStatus.InvalidSession;
        }
        _playerPictures = new MatchPlayerPictures(Information.Participants);
        ProfileStatus status = await _playerPictures.LoadPlayerPictures(profiles, session);
        NotifyPropertyChanged();
        return status;
    }

    internal async Task ActivateMatch()
    {
        if (_active)
        {
            return;
        }
        _active = true;
        _recovering = false;
        _recoveryFailed = false;
        _statusMessageResourceKey = string.Empty;
        _gameplay.StateChanged += OnMatchStateChanged;
        _gameplay.ParticipantConnectionChanged += OnParticipantConnectionChanged;
        _gameplay.ConnectionStateChanged += OnGameplayConnectionStateChanged;
        _gameplay.RecoveryFailed += OnGameplayRecoveryFailed;
        _chat.MessagesChanged += OnMessagesChanged;
        _chat.ConnectionStateChanged += OnChatConnectionStateChanged;
        _chat.RecoveryFailed += OnChatRecoveryFailed;
        _chat.MuteChanged += OnMuteChanged;
        LocalizationManager.Instance.PropertyChanged += OnCultureChanged;
        await LoadMatch();
    }

    internal async Task DeactivateMatch()
    {
        _active = false;
        _playerPictures?.StopLoadingPlayerPictures();
        _gameplay.StateChanged -= OnMatchStateChanged;
        _gameplay.ParticipantConnectionChanged -= OnParticipantConnectionChanged;
        _gameplay.ConnectionStateChanged -= OnGameplayConnectionStateChanged;
        _gameplay.RecoveryFailed -= OnGameplayRecoveryFailed;
        _chat.MessagesChanged -= OnMessagesChanged;
        _chat.ConnectionStateChanged -= OnChatConnectionStateChanged;
        _chat.RecoveryFailed -= OnChatRecoveryFailed;
        _chat.MuteChanged -= OnMuteChanged;
        LocalizationManager.Instance.PropertyChanged -= OnCultureChanged;
        _recovering = false;
        _chatReady = false;
        NotifyPropertyChanged();
        await _gameplay.StopMatch(_matchId);
        await _chat.StopMatchChat();
    }

    private async Task LoadMatch()
    {
        if (_loading || IsRecovering || _recoveryFailed)
        {
            return;
        }
        _loading = true;
        try
        {
            MatchStatus status = await _gameplay.StartMatch(
                _matchId,
                MatchConnectionPolicy.ReconnectionWindow,
                CancellationToken.None);
            LoadStatus = status;
            IsReady = status == MatchStatus.Success;
            if (IsReady && _active)
            {
                await LoadChat(CancellationToken.None);
            }
            else
            {
                _statusMessageResourceKey =
                    RemoteMatchMessages.GetMessageResourceKey(status, _isGuest);
            }
        }
        finally
        {
            _loading = false;
            UpdateClock(DateTime.UtcNow);
            NotifyPropertyChanged();
        }
    }

    private async Task LoadChat(CancellationToken cancellation = default)
    {
        if (!IsChatVisible)
        {
            return;
        }
        string operation = nameof(MatchChatClient.StartMatchChat);
        try
        {
            ChatStatus status = await _chat.StartMatchChat(_matchId, cancellation);
            if (status == ChatStatus.Success)
            {
                operation = nameof(MatchChatClient.LoadChatHistory);
                status = await _chat.LoadChatHistory(_matchId, cancellation);
            }
            _chatReady = status == ChatStatus.Success;
            if (status != ChatStatus.Success)
            {
                ChatQueryRejected?.Invoke(status);
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            _chatReady = false;
            ChatHistoryFailed?.Invoke(exception, operation);
        }
        finally
        {
            NotifyPropertyChanged();
        }
    }

    internal void UpdateClock(DateTime nowUtc)
    {
        if (IsReady)
        {
            Countdown.Update(State, Information.TurnDurationSeconds, nowUtc);
        }
        bool muted = MuteEndsAtUtc > nowUtc;
        if (_muted != muted)
        {
            _muted = muted;
            NotifyPropertyChanged(nameof(IsMuted));
            NotifyPropertyChanged(nameof(CanWriteMessage));
            NotifyPropertyChanged(nameof(CanSendMessage));
            NotifyPropertyChanged(nameof(StatusText));
        }
    }

    internal static ReversiBoard CreateBoard(MatchStateSnapshot state)
    {
        string[] rows = new string[ReversiBoard.Size];
        for (int row = 0; row < rows.Length; row++)
        {
            char[] cells = new char[ReversiBoard.Size];
            for (int column = 0; column < cells.Length; column++)
            {
                cells[column] = state.Board[row * ReversiBoard.Size + column] switch
                {
                    ConfirmedBoardCell.Black => BlackCell,
                    ConfirmedBoardCell.White => WhiteCell,
                    _ => EmptyCell
                };
            }
            rows[row] = new string(cells);
        }
        return ReversiBoard.FromRows(rows);
    }

    internal BoardPosition? PendingPosition
    {
        get
        {
            return _placing && State.Version == _pendingVersion ? _pendingPosition : null;
        }
    }

    private async Task ShowSendingNotice(CancellationToken cancellation)
    {
        try
        {
            await Task.Delay(SendingNoticeDelay, cancellation);
            _showSendingNotice = true;
            NotifyPropertyChanged();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            _showSendingNotice = false;
        }
    }

    internal async Task<MatchStatus> PlacePiece(BoardPosition position)
    {
        if (!CanPlacePiece)
        {
            return MatchStatus.NotPlayersTurn;
        }
        MatchStateSnapshot state = State;
        ReversiBoard board = CreateBoard(state);
        DiscColor localColor = Information.AssignedSeatNumber == OpponentSeat
            ? DiscColor.White : DiscColor.Black;
        if (!board.GetValidMoves(localColor).Contains(position))
        {
            return MatchStatus.InvalidPosition;
        }

        _placing = true;
        _statusMessageResourceKey = string.Empty;
        _pendingPosition = position;
        _pendingVersion = state.Version;
        _showSendingNotice = false;
        using CancellationTokenSource noticeCancellation = new CancellationTokenSource();
        Task notice = ShowSendingNotice(noticeCancellation.Token);
        NotifyPropertyChanged();
        MatchStatus status;
        try
        {
            MatchPlacement placement = new MatchPlacement
            {
                MatchId = _matchId,
                ExpectedVersion = state.Version,
                Row = position.Row,
                Column = position.Column
            };
            status = await _gameplay.PlacePiece(placement, CancellationToken.None);
            if (status is MatchStatus.StaleMatchStateVersion or MatchStatus.NotPlayersTurn)
            {
                await LoadMatch();
                if (LoadStatus == MatchStatus.Success && !IsRecovering)
                {
                    _statusMessageResourceKey = UpdatedBoardMessageKey;
                }
            }
            else if (status == MatchStatus.Success)
            {
                _statusMessageResourceKey = string.Empty;
            }
            else if (status == MatchStatus.ServiceUnavailable)
            {
                MarkUnansweredMove();
            }
        }
        catch (FaultException<ServerProxy.ServiceFault>)
        {
            _needsStateRefresh = true;
            throw;
        }
        finally
        {
            noticeCancellation.Cancel();
            await notice;
            _placing = false;
            _pendingPosition = null;
            _showSendingNotice = false;
            NotifyPropertyChanged();
        }
        return status;
    }

    private void MarkUnansweredMove()
    {
        _recoveryMessageResourceKey = UnansweredMoveMessageKey;
        if (_statusMessageResourceKey != RecoveredConnectionMessageKey)
        {
            _statusMessageResourceKey = UnansweredMoveMessageKey;
        }
    }

    internal async Task<ChatStatus> SendChatMessage()
    {
        UpdateClock(DateTime.UtcNow);
        ChatStatus status = ChatStatus.Unauthorized;
        if (_muted)
        {
            return ChatStatus.PlayerMuted;
        }
        if (!CanSendMessage)
        {
            return status;
        }
        string message = MessageText.Trim();
        if (message.Length == 0)
        {
            return ChatStatus.EmptyMessage;
        }
        if (message.Length > ChatMessagePolicy.MaximumLength)
        {
            return ChatStatus.MessageTooLong;
        }
        _sending = true;
        NotifyPropertyChanged();
        try
        {
            status = await _chat.SendChatMessage(_matchId, message, CancellationToken.None);
            if (status == ChatStatus.Success)
            {
                MessageText = string.Empty;
            }
            else if (status is ChatStatus.ServiceUnavailable or ChatStatus.MatchNotInProgress
                or ChatStatus.MatchNotFound)
            {
                _chatReady = false;
            }
        }
        finally
        {
            _sending = false;
            UpdateClock(DateTime.UtcNow);
            NotifyPropertyChanged();
        }
        return status;
    }

    internal async Task<MatchStatus> ForfeitMatch()
    {
        if (!CanForfeit)
        {
            return MatchStatus.MatchNotInProgress;
        }
        _leaving = true;
        NotifyPropertyChanged(nameof(CanLeave));
        MatchStatus status;
        try
        {
            status = await _gameplay.ForfeitMatch(_matchId, CancellationToken.None);
            if (status == MatchStatus.ServiceUnavailable)
            {
                _recoveryMessageResourceKey = "AbandonMatch_ServerConnectionFailedMessage";
            }
            if (status == MatchStatus.MatchNotInProgress)
            {
                await LoadMatch();
            }
            _statusMessageResourceKey = string.Empty;
        }
        catch (FaultException<ServerProxy.ServiceFault>)
        {
            _needsStateRefresh = true;
            throw;
        }
        finally
        {
            _leaving = false;
            NotifyPropertyChanged(nameof(CanLeave));
            NotifyPropertyChanged(nameof(StatusText));
        }
        return status;
    }

    internal async Task<MatchStatus> RefreshExpiredTurn(DateTime nowUtc)
    {
        if (!CanRefreshExpiredTurn || !IsTurnExpired(nowUtc))
        {
            return MatchStatus.Success;
        }
        _checkingExpiredTurn = true;
        NotifyPropertyChanged();
        try
        {
            MatchStatus status = await _gameplay.LoadMatchState(_matchId);
            if (status == MatchStatus.Success && !IsFinished)
            {
                _statusMessageResourceKey = UpdatedBoardMessageKey;
            }
            return status;
        }
        catch (FaultException<ServerProxy.ServiceFault>)
        {
            _needsStateRefresh = true;
            throw;
        }
        finally
        {
            _checkingExpiredTurn = false;
            NotifyPropertyChanged();
        }
    }

    private bool IsTurnExpired(DateTime nowUtc)
    {
        return !IsFinished && State.CurrentTurnSeatNumber.HasValue
            && State.TurnStartedAtUtc is DateTime startedAtUtc
            && nowUtc >= startedAtUtc.AddSeconds(Information.TurnDurationSeconds);
    }

    internal async Task<MatchStatus> RefreshAfterUncertainOperation()
    {
        _needsStateRefresh = true;
        NotifyPropertyChanged();
        MatchStatus status = await _gameplay.LoadMatchState(_matchId);
        if (status == MatchStatus.Success)
        {
            _needsStateRefresh = false;
        }
        NotifyPropertyChanged();
        return status;
    }

    internal string GetPlayerDisplayName(int seatNumber)
    {
        string name = LocalizationManager.Instance[UnavailablePlayerNameKey];
        if (IsReady)
        {
            MatchParticipant? player = Information.Participants
                .FirstOrDefault(participant => participant.SeatNumber == seatNumber);
            if (player != null)
            {
                name = player.IsSystem
                    ? LocalizationManager.Instance[SystemPlayerNameKey]
                    : player.DisplayName;
                if (player.IsGuest)
                {
                    name = GuestNameFormatter.Format(player.DisplayName);
                }
            }
        }
        return name;
    }

    internal ParticipantConnectionState ReadParticipantConnection(int seatNumber)
    {
        return _gameplay.ReadParticipantConnection(_matchId, seatNumber);
    }

    private void OnMatchStateChanged(MatchStateSnapshot state)
    {
        if (state.MatchId == _matchId)
        {
            _presentationContext.Post(_ => ApplyConfirmedMatchState(), null);
        }
    }

    private void ApplyConfirmedMatchState()
    {
        if (_active)
        {
            _needsStateRefresh = false;
            RefreshMatch();
        }
    }

    private void OnParticipantConnectionChanged(long matchId)
    {
        if (matchId == _matchId)
        {
            _presentationContext.Post(_ => { RefreshMatch(); }, null);
        }
    }

    private void OnMessagesChanged(long matchId)
    {
        if (matchId == _matchId)
        {
            _presentationContext.Post(_ => { RefreshMessages(); }, null);
        }
    }

    private void OnChatConnectionStateChanged(ChannelConnectionState state)
    {
        _presentationContext.Post(_ => ApplyChatConnectionState(state), null);
    }

    private void ApplyChatConnectionState(ChannelConnectionState state)
    {
        if (!_active || IsFinished || !IsChatVisible)
        {
            return;
        }
        if (state != ChannelConnectionState.Connected)
        {
            _chatReady = false;
        }
        else if (!_loading)
        {
            _chatReady = true;
        }
        NotifyPropertyChanged();
    }

    private void OnChatRecoveryFailed(Exception exception)
    {
        _presentationContext.Post(_ => ApplyChatRecoveryFailure(exception), null);
    }

    private void ApplyChatRecoveryFailure(Exception exception)
    {
        if (_active && !IsFinished)
        {
            _chatReady = false;
            ChatHistoryFailed?.Invoke(exception, nameof(MatchChatClient.StartMatchChat));
            NotifyPropertyChanged();
        }
    }

    private void OnMuteChanged()
    {
        _presentationContext.Post(_ => { RefreshMatch(); }, null);
    }

    private void OnGameplayConnectionStateChanged(ChannelConnectionState state)
    {
        _presentationContext.Post(_ => ApplyGameplayConnectionState(state), null);
    }

    private void ApplyGameplayConnectionState(ChannelConnectionState state)
    {
        if (!_active || IsFinished)
        {
            return;
        }

        if (state == ChannelConnectionState.Reconnecting)
        {
            _recovering = true;
            _recoveryFailed = false;
            _chatReady = false;
        }
        else if (state == ChannelConnectionState.Connected)
        {
            if (_recovering)
            {
                _statusMessageResourceKey = RecoveredConnectionMessageKey;
            }
            _recoveryMessageResourceKey = ReconnectingMessageKey;
            _recovering = false;
            _recoveryFailed = false;
            if (!_loading && IsChatVisible && !_chatReady)
            {
                _ = LoadChat(CancellationToken.None);
            }
        }
        else if (state == ChannelConnectionState.Failed)
        {
            _recovering = false;
        }

        RefreshMatch();
    }

    private void OnGameplayRecoveryFailed(Exception failure)
    {
        _presentationContext.Post(_ => HandleGameplayRecoveryFailure(failure), null);
    }

    private void HandleGameplayRecoveryFailure(Exception failure)
    {
        if (!_active || IsFinished)
        {
            return;
        }

        _recovering = false;
        if (failure is System.ServiceModel.FaultException<ServerProxy.ServiceFault>)
        {
            _active = false;
            _playerPictures?.StopLoadingPlayerPictures();
            _chatReady = false;
            _recoveryFailed = false;
            _statusMessageResourceKey = string.Empty;
            RecoveryOperationFailed?.Invoke(failure);
            return;
        }

        _recoveryFailed = true;
        RefreshMatch();
    }

    private void OnCultureChanged(object? sender, PropertyChangedEventArgs arguments)
    {
        if (arguments.PropertyName == nameof(LocalizationManager.CultureName))
        {
            RefreshMatch();
            RefreshMessages();
        }
    }

    private void RefreshMatch()
    {
        if (_active)
        {
            UpdateClock(DateTime.UtcNow);
            NotifyPropertyChanged();
        }
    }

    private void RefreshMessages()
    {
        if (_active)
        {
            NotifyPropertyChanged(nameof(MessageHistory));
        }
    }

    private void NotifyPropertyChanged(string propertyName = "")
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
