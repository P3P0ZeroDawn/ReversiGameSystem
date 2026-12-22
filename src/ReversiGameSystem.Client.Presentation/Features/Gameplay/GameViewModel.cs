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
    private const string GeneralDateTimeFormat = "g";
    private MatchPlayerPictures? _playerPictures;
    private readonly GameplayClient _gameplay;
    private readonly MatchChatClient _chat;
    private readonly SynchronizationContext _presentationContext;
    private readonly long _matchId;
    private readonly bool _isGuest;
    private bool _active;
    private bool _loading;
    private bool _placing;
    private bool _sending;
    private bool _leaving;
    private bool _chatReady;
    private bool _recovering;
    private bool _recoveryFailed;
    private bool _muted;
    private string _statusMessageResourceKey = string.Empty;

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
    internal event Action<Exception>? UnexpectedRecoveryFailure;
    internal event Action<Exception, string>? ChatHistoryFailed;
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
            return IsParticipant && !IsFinished && State.State == ConfirmedMatchState.InProgress;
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
            return _active && IsParticipant && !_placing && !IsRecovering && !_recoveryFailed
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
                string? conclusionKey = State.Conclusion?.Reason switch
                {
                    RemoteMatchEndReason.Abandonment => AbandonmentReasonKey,
                    RemoteMatchEndReason.ConnectionLost => ConnectionLostReasonKey,
                    _ => null
                };
                if (conclusionKey != null)
                {
                    text = localization[conclusionKey];
                }
            }
            else if (IsRecovering || _recoveryFailed)
            {
                string key = IsRecovering ? ReconnectingMessageKey : ReconnectionFailedMessageKey;
                text = localization[key];
            }
            else if (_muted && MuteEndsAtUtc.HasValue)
            {
                string endTime = MuteEndsAtUtc.Value.ToLocalTime().ToString(GeneralDateTimeFormat,
                    CultureInfo.GetCultureInfo(localization.CultureName));
                text = string.Format(localization[PlayerMutedMessageKey], endTime);
            }
            else if (_statusMessageResourceKey.Length > 0)
            {
                text = localization[_statusMessageResourceKey];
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
            _statusMessageResourceKey =
                RemoteMatchMessages.GetMessageResourceKey(status, _isGuest);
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
                _statusMessageResourceKey = string.Empty;
            }
            else
            {
                _statusMessageResourceKey =
                    RemoteMatchMessages.GetMessageResourceKey(status, _isGuest);
            }
        }
        finally
        {
            _placing = false;
            NotifyPropertyChanged();
        }
        return status;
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
            _statusMessageResourceKey = status == ChatStatus.PlayerMuted
                ? string.Empty : RemoteMatchMessages.GetMessageResourceKey(status, _isGuest);
            if (status == ChatStatus.Success)
            {
                MessageText = string.Empty;
            }
            else if (status == ChatStatus.ServiceUnavailable)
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
            if (status == MatchStatus.MatchNotInProgress)
            {
                await LoadMatch();
            }
            _statusMessageResourceKey =
                    RemoteMatchMessages.GetMessageResourceKey(status, _isGuest);
        }
        finally
        {
            _leaving = false;
            NotifyPropertyChanged(nameof(CanLeave));
            NotifyPropertyChanged(nameof(StatusText));
        }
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
            _presentationContext.Post(_ => { RefreshMatch(); }, null);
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
            _recovering = false;
            _recoveryFailed = false;
            if (!_loading && IsReady && !IsFinished && IsChatVisible && !_chatReady)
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
            UnexpectedRecoveryFailure?.Invoke(failure);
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
