using System;
using System.Threading.Tasks;
using ReversiGameSystem.Game;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Features.Matches;

internal sealed class MatchLobbyViewModel
{
    private static readonly TimeSpan NormalPollingInterval = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan RecoveryPollingInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ReconnectionWindow = TimeSpan.FromSeconds(30);

    private readonly MatchLobbyClient _lobbyClient;
    private readonly GameplayClient _gameplay;
    private readonly ClientSession _session;
    private readonly string? _sessionToken;
    private readonly object _lifecycleLock = new object();
    private DateTime? _reconnectingStartedUtc;
    private bool _active;
    private bool _checkingConnection;
    private int _activation;

    internal MatchLobbyViewModel(MatchLobbyClient lobbyClient, GameplayClient gameplay,
        ClientSession session, LobbySnapshot lobby)
    {
        _lobbyClient = lobbyClient ?? throw new ArgumentNullException(nameof(lobbyClient));
        _gameplay = gameplay ?? throw new ArgumentNullException(nameof(gameplay));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        Lobby = lobby ?? throw new ArgumentNullException(nameof(lobby));
        _sessionToken = session.SessionToken;
    }

    internal event Action? MatchStarted;
    internal event Action? LobbyClosed;
    internal LobbySnapshot Lobby { get; private set; }
    internal bool IsBusy { get; private set; }
    internal bool IsReconnecting
    {
        get
        {
            return _reconnectingStartedUtc.HasValue;
        }
    }
    internal bool HasRecoveryExpired { get; private set; }
    internal bool ShouldReturnToMenu { get; private set; }
    internal TimeSpan PollingInterval
    {
        get
        {
            return IsReconnecting ? RecoveryPollingInterval : NormalPollingInterval;
        }
    }

    internal bool IsCurrentSession
    {
        get
        {
            lock (_lifecycleLock)
            {
                return _active && !string.IsNullOrEmpty(_sessionToken)
                    && _session.SessionToken == _sessionToken;
            }
        }
    }

    internal void StartMonitoringLobby()
    {
        lock (_lifecycleLock)
        {
            if (_active)
            {
                return;
            }
            _active = true;
            _activation++;
        }
        _lobbyClient.MatchStarted += OnMatchState;
        _gameplay.StateChanged += OnMatchState;
        _lobbyClient.LobbyClosed += OnLobbyClosed;
        if (_gameplay.HasMatchState(Lobby.MatchId))
        {
            OnMatchState(_gameplay.ReadMatchState(Lobby.MatchId));
        }
    }

    internal void StopMonitoringLobby()
    {
        lock (_lifecycleLock)
        {
            _active = false;
            _activation++;
        }
        _lobbyClient.MatchStarted -= OnMatchState;
        _gameplay.StateChanged -= OnMatchState;
        _lobbyClient.LobbyClosed -= OnLobbyClosed;
    }

    internal async Task<MatchStatus> CheckLobbyConnection()
    {
        if (!IsCurrentSession)
        {
            return MatchStatus.InvalidSession;
        }
        if (_checkingConnection)
        {
            return MatchStatus.SubmissionInProgress;
        }
        int activation = _activation;
        _checkingConnection = true;
        try
        {
            MatchStatus status = await _gameplay.LoadMatchState(Lobby.MatchId);
            if (!IsCurrentSession || activation != _activation)
            {
                return MatchStatus.InvalidSession;
            }
            UpdateLobbyConnectionStatus(status, DateTime.UtcNow);
            if (status == MatchStatus.Success)
            {
                OnMatchState(_gameplay.ReadMatchState(Lobby.MatchId));
            }
            return status;
        }
        finally
        {
            _checkingConnection = false;
        }
    }

    internal void UpdateLobbyConnectionStatus(MatchStatus status, DateTime nowUtc)
    {
        switch (status)
        {
            case MatchStatus.Success:
            case MatchStatus.MatchNotInProgress:
                _reconnectingStartedUtc = null;
                HasRecoveryExpired = false;
                break;
            case MatchStatus.MatchNotWaiting:
                ShouldReturnToMenu = true;
                break;
            default:
                if (!_reconnectingStartedUtc.HasValue)
                {
                    _reconnectingStartedUtc = nowUtc;
                }
                HasRecoveryExpired = nowUtc - _reconnectingStartedUtc.Value >= ReconnectionWindow;
                break;
        }
    }

    internal async Task<MatchStatus> StartSystemMatch()
    {
        if (!IsCurrentSession)
        {
            return MatchStatus.InvalidSession;
        }
        if (IsBusy)
        {
            return MatchStatus.SubmissionInProgress;
        }
        int activation = _activation;
        IsBusy = true;
        try
        {
            MatchStatus status = await _lobbyClient.StartSystemMatch(Lobby.MatchId);
            return IsCurrentSession && activation == _activation
                ? status : MatchStatus.InvalidSession;
        }
        finally
        {
            IsBusy = false;
        }
    }

    internal async Task<MatchStatus> ChangeTurnDuration(int seconds)
    {
        if (!IsCurrentSession)
        {
            return MatchStatus.InvalidSession;
        }
        if (IsBusy)
        {
            return MatchStatus.SubmissionInProgress;
        }
        if (seconds < TurnTimePolicy.MinimumSeconds || seconds > TurnTimePolicy.MaximumSeconds)
        {
            return MatchStatus.InvalidTurnDuration;
        }
        int activation = _activation;
        IsBusy = true;
        try
        {
            MatchStatus status = await _lobbyClient.ChangeTurnDuration(Lobby.MatchId, seconds);
            if (!IsCurrentSession || activation != _activation)
            {
                return MatchStatus.InvalidSession;
            }
            if (status == MatchStatus.Success)
            {
                Lobby = _lobbyClient.ReadCurrentLobby();
            }
            ShouldReturnToMenu = status == MatchStatus.MatchNotWaiting;
            return status;
        }
        finally
        {
            IsBusy = false;
        }
    }

    internal async Task<MatchStatus> CancelMatch()
    {
        if (!IsCurrentSession)
        {
            return MatchStatus.InvalidSession;
        }
        if (IsBusy)
        {
            return MatchStatus.SubmissionInProgress;
        }
        int activation = _activation;
        IsBusy = true;
        try
        {
            MatchStatus status = await _lobbyClient.CancelMatch(Lobby.MatchId);
            if (!IsCurrentSession || activation != _activation)
            {
                return MatchStatus.InvalidSession;
            }
            ShouldReturnToMenu = status == MatchStatus.Success;
            return status;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OnMatchState(MatchStateSnapshot state)
    {
        if (IsCurrentSession && state.MatchId == Lobby.MatchId
            && state.State == ConfirmedMatchState.InProgress)
        {
            MatchStarted?.Invoke();
        }
    }

    private void OnLobbyClosed(long matchId)
    {
        if (IsCurrentSession && matchId == Lobby.MatchId)
        {
            LobbyClosed?.Invoke();
        }
    }
}
