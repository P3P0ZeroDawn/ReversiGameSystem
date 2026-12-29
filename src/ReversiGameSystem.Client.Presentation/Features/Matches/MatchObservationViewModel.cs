using System;
using System.ComponentModel;
using System.Linq;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using ReversiGameSystem.Features.Gameplay;
using ReversiGameSystem.Game;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using MatchInformation = ReversiGameSystem.Matches.MatchInformation;

namespace ReversiGameSystem.Features.Matches;

internal sealed class MatchObservationViewModel : INotifyPropertyChanged
{
    private readonly GameplayClient _gameplay;
    private readonly ClientSession _session;
    private readonly string? _sessionToken;
    private readonly long _matchId;
    private readonly SynchronizationContext _context;
    private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
    private readonly CancellationToken _cancellationToken;
    private bool _closed;
    private MatchInformation? _information;
    private MatchStateSnapshot? _state;
    private bool _active;
    private bool _loadingMoves;
    private bool _reloadMoves;
    private string _connectionMessageResourceKey = string.Empty;
    private MatchMove[] _moves = Array.Empty<MatchMove>();

    internal MatchObservationViewModel(GameplayClient gameplay, ClientSession session, long matchId)
    {
        _gameplay = gameplay;
        _session = session;
        _cancellationToken = _lifetime.Token;
        _sessionToken = session.SessionToken;
        _matchId = matchId;
        _context = SynchronizationContext.Current ?? new SynchronizationContext();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    internal event Action<Exception, string>? QueryFailed;
    internal event Action<MatchStatus>? QueryRejected;
    internal event Action<Exception>? RecoveryFailed;
    internal bool IsFinished
    {
        get
        {
            return _state?.State is ConfirmedMatchState.Finished
                or ConfirmedMatchState.Inconclusive;
        }
    }

    public MatchInformation Information
    {
        get
        {
            return _information ?? throw new InvalidOperationException(
                "Match information has not been loaded.");
        }
        private set { _information = value; }
    }
    public MatchStateSnapshot State
    {
        get
        {
            return _state ?? throw new InvalidOperationException(
                "Match state has not been loaded.");
        }
        private set { _state = value; }
    }
    public bool IsReady { get; private set; }
    internal bool HasMoveHistoryFailure { get; private set; }

    public string ConnectionMessage
    {
        get
        {
            return string.IsNullOrEmpty(_connectionMessageResourceKey) ? string.Empty
                : LocalizationManager.Instance[_connectionMessageResourceKey];
        }
    }
    internal string[] ReadMoveDescriptions()
    {
        return _moves.Select(move => string.Format(
            LocalizationManager.Instance["MatchInformation_MoveFormat"], move.MoveNumber,
            GetPlayerName(move.SeatNumber),
            string.Concat((char)('A' + move.Column), move.Row + 1))).ToArray();
    }

    internal async Task<MatchStatus> StartObservingMatch()
    {
        if (_session.IsGuest || !_session.AccountId.HasValue || !IsCurrentSession())
        {
            return MatchStatus.Unauthorized;
        }
        _active = true;
        _gameplay.StateChanged += OnStateChanged;
        _gameplay.ConnectionStateChanged += OnConnectionStateChanged;
        _gameplay.ChannelRecovered += OnChannelRecovered;
        _gameplay.RecoveryFailed += OnRecoveryFailed;
        MatchStatus status = await _gameplay.StartObserving(
            _matchId,
            MatchConnectionPolicy.ReconnectionWindow,
            _cancellationToken);
        if (!IsCurrentSession())
        {
            return MatchStatus.InvalidSession;
        }
        if (status == MatchStatus.Success)
        {
            Information = _gameplay.ReadMatchInformation(_matchId);
            State = _gameplay.ReadMatchState(_matchId);
            IsReady = true;
            await RefreshMoveHistory();
            if (IsCurrentSession())
            {
                State = _gameplay.ReadMatchState(_matchId);
                NotifyChanged();
            }
        }
        return status;
    }

    internal async Task<MatchStatus> LoadMoveHistory()
    {
        MatchStatus status = await _gameplay.LoadMoveHistory(_matchId, _cancellationToken);
        if (!IsCurrentSession())
        {
            return MatchStatus.InvalidSession;
        }
        HasMoveHistoryFailure = status != MatchStatus.Success;
        if (status == MatchStatus.Success)
        {
            _moves = _gameplay.ReadMoveHistory(_matchId);
            NotifyChanged();
        }
        return status;
    }

    internal async Task RefreshMoveHistory()
    {
        if (_loadingMoves)
        {
            _reloadMoves = true;
            return;
        }
        if (!IsCurrentSession())
        {
            return;
        }
        _loadingMoves = true;
        try
        {
            MatchStatus status;
            do
            {
                _reloadMoves = false;
                status = await LoadMoveHistory();
                if (status is not (MatchStatus.Success or MatchStatus.InvalidSession))
                {
                    QueryRejected?.Invoke(status);
                }
            }
            while (_reloadMoves && status == MatchStatus.Success);
        }
        catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
        {
            return;
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            HasMoveHistoryFailure = true;
            QueryFailed?.Invoke(exception, nameof(LoadMoveHistory));
        }
        finally
        {
            _loadingMoves = false;
        }
    }

    internal string GetPlayerName(int seatNumber)
    {
        MatchParticipant? player = Information.Participants
            .FirstOrDefault(participant => participant.SeatNumber == seatNumber);
        if (player == null)
        {
            return string.Empty;
        }
        string name = player.IsSystem ? LocalizationManager.Instance["Game_SystemPlayerName"]
            : player.DisplayName;
        if (player.IsGuest)
        {
            name = GuestNameFormatter.Format(player.DisplayName);
        }
        return name;
    }

    internal ReversiBoard ReadBoard()
    {
        return MatchBoardMapper.MapBoard(State.Board);
    }

    internal bool IsCurrentSession()
    {
        return !_cancellationToken.IsCancellationRequested
            && _session.SessionToken == _sessionToken;
    }

    internal void StopObservingMatch()
    {
        if (_closed)
        {
            return;
        }
        _closed = true;
        _active = false;
        _lifetime.Cancel();
        _gameplay.StateChanged -= OnStateChanged;
        _gameplay.ConnectionStateChanged -= OnConnectionStateChanged;
        _gameplay.ChannelRecovered -= OnChannelRecovered;
        _gameplay.RecoveryFailed -= OnRecoveryFailed;
        _ = _gameplay.StopMatch(_matchId);
        _lifetime.Dispose();
    }

    private void OnStateChanged(MatchStateSnapshot state)
    {
        _context.Post(_ => ApplyState(state), null);
    }

    private void ApplyState(MatchStateSnapshot state)
    {
        if (!_active || IsFinished || !IsReady || !IsCurrentSession() || state.MatchId != _matchId
            || state.Version <= State.Version)
        {
            return;
        }
        State = state;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(State)));
    }

    private void OnConnectionStateChanged(ChannelConnectionState state)
    {
        _context.Post(_ => ApplyConnectionState(state), null);
    }

    private void ApplyConnectionState(ChannelConnectionState state)
    {
        if (!_active || !IsCurrentSession() || IsFinished)
        {
            return;
        }

        if (state == ChannelConnectionState.Reconnecting)
        {
            _connectionMessageResourceKey = "Spectator_Reconnecting";
            NotifyChanged();
        }
    }

    private void OnChannelRecovered()
    {
        _context.Post(_ => ApplyChannelRecovered(), null);
    }

    private void ApplyChannelRecovered()
    {
        if (!_active || !IsCurrentSession() || IsFinished)
        {
            return;
        }

        _connectionMessageResourceKey = string.Empty;
        if (IsReady && _gameplay.HasMatchState(_matchId))
        {
            MatchStateSnapshot latest = _gameplay.ReadMatchState(_matchId);
            if (latest.Version > State.Version)
            {
                State = latest;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(State)));
            }

            _ = RefreshMoveHistory();
        }

        NotifyChanged();
    }

    private void OnRecoveryFailed(Exception failure)
    {
        _context.Post(_ => ApplyRecoveryFailure(failure), null);
    }

    private void ApplyRecoveryFailure(Exception failure)
    {
        if (!_active || !IsCurrentSession() || IsFinished)
        {
            return;
        }

        _connectionMessageResourceKey = string.Empty;
        RecoveryFailed?.Invoke(failure);
    }

    private void NotifyChanged()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}
