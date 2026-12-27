using System;
using System.Threading.Tasks;
using ReversiGameSystem.Game;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Features.Matches;

internal sealed class MatchLobbyViewModel
{
    private readonly MatchLobbyClient _lobbyClient;
    private readonly GameplayClient _gameplay;
    private readonly ClientSession _session;
    private readonly string? _sessionToken;
    private readonly object _lifecycleLock = new object();
    private bool _active;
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

    internal event Action? ConnectionStatusChanged;

    internal LobbySnapshot Lobby { get; private set; }

    internal bool IsBusy { get; private set; }

    internal bool IsReconnecting { get; private set; }

    internal bool HasRecoveryExpired { get; private set; }

    internal bool HasRecoveryConnectionFailure { get; private set; }

    internal bool ShouldReturnToMenu { get; private set; }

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
        _lobbyClient.LobbyRestored += OnLobbyRestored;
        _lobbyClient.ConnectionStateChanged += OnConnectionStateChanged;
        _lobbyClient.RecoveryFailed += OnRecoveryFailed;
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
        _lobbyClient.LobbyRestored -= OnLobbyRestored;
        _lobbyClient.ConnectionStateChanged -= OnConnectionStateChanged;
        _lobbyClient.RecoveryFailed -= OnRecoveryFailed;
    }

    private void OnConnectionStateChanged(ChannelConnectionState state)
    {
        if (!IsCurrentSession)
        {
            return;
        }

        IsReconnecting = state == ChannelConnectionState.Reconnecting;
        if (state == ChannelConnectionState.Connected)
        {
            HasRecoveryExpired = false;
            HasRecoveryConnectionFailure = false;
        }

        ConnectionStatusChanged?.Invoke();
    }

    private void OnRecoveryFailed(Exception failure)
    {
        if (!IsCurrentSession)
        {
            return;
        }

        IsReconnecting = false;
        HasRecoveryExpired = true;
        HasRecoveryConnectionFailure = RemoteCall.IsConnectionFailure(failure);
        ConnectionStatusChanged?.Invoke();
    }

    private void OnLobbyRestored(LobbySnapshot lobby)
    {
        if (!IsCurrentSession || lobby.MatchId != Lobby.MatchId)
        {
            return;
        }
        Lobby = lobby;
        ConnectionStatusChanged?.Invoke();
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
        if (!TurnTimePolicy.IsValid(seconds))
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
        if (!IsCurrentSession || state.MatchId != Lobby.MatchId)
        {
            return;
        }

        if (state.State == ConfirmedMatchState.InProgress)
        {
            MatchStarted?.Invoke();
        }
        else if (state.State == ConfirmedMatchState.Cancelled)
        {
            ShouldReturnToMenu = true;
            LobbyClosed?.Invoke();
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
