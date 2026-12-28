using System;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Infrastructure;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Matches;

[CallbackBehavior(UseSynchronizationContext = false, ConcurrencyMode = ConcurrencyMode.Multiple)]
internal sealed class MatchLobbyClient : IDisposable, Proxy.IMatchLobbyServiceCallback
{
    private const int ReconnectionWindowSeconds = 30;
    private const string CorrelationHeader = "CorrelationId";
    private const string DiagnosticsNamespace = "urn:reversi:diagnostics:v1";
    private static readonly TimeSpan ReconnectionWindow =
        TimeSpan.FromSeconds(ReconnectionWindowSeconds);
    private readonly string _sessionToken;
    private readonly ILogger<MatchLobbyClient> _logger;
    private readonly object _lobbyDataLock = new object();
    private readonly DuplexChannel<Proxy.MatchLobbyServiceClient, Proxy.IMatchLobbyService>
        _channel;

    private LobbySnapshot? _currentLobby;
    private string? _invitationEmailCorrelationId;
    private bool _hasLobbySubscription;

    internal MatchLobbyClient(string sessionToken, ILogger<MatchLobbyClient> logger)
        : this(sessionToken, null, logger)
    {
    }

    internal MatchLobbyClient(string sessionToken, string? endpoint,
        ILogger<MatchLobbyClient> logger)
    {
        _sessionToken = sessionToken;
        _logger = logger;
        Proxy.MatchLobbyServiceClient CreateClient()
        {
            Proxy.MatchLobbyServiceClient client;
            if (endpoint == null)
            {
                client = ServerConnectionFactory.CreateLobbyClient(new InstanceContext(this));
            }
            else
            {
                client = new Proxy.MatchLobbyServiceClient(new InstanceContext(this),
                    DuplexChannel<Proxy.MatchLobbyServiceClient, Proxy.IMatchLobbyService>
                        .CreateOverrideBinding(endpoint), new EndpointAddress(endpoint));
            }
            return client;
        }
        _channel = new DuplexChannel<Proxy.MatchLobbyServiceClient, Proxy.IMatchLobbyService>(
            CreateClient, logger);
        _channel.RecoveryFailed += failure =>
            RemoteCall.ReportSessionRejection(failure, _sessionToken);
        _channel.ChannelCreated += () =>
        {
            _hasLobbySubscription = false;
        };
    }

    internal event Action<MatchStateSnapshot>? MatchStarted;

    internal event Action<long>? LobbyClosed;

    internal event Action<LobbySnapshot>? LobbyRestored;

    internal event Action<ChannelConnectionState>? ConnectionStateChanged
    {
        add
        {
            _channel.ConnectionStateChanged += value;
        }
        remove
        {
            _channel.ConnectionStateChanged -= value;
        }
    }

    internal event Action<Exception>? RecoveryFailed
    {
        add
        {
            _channel.RecoveryFailed += value;
        }
        remove
        {
            _channel.RecoveryFailed -= value;
        }
    }

    internal string? InvitationEmailCorrelationId
    {
        get
        {
            lock (_lobbyDataLock)
            {
                return _invitationEmailCorrelationId;
            }
        }
    }

    internal Task StopLobby()
    {
        _hasLobbySubscription = false;
        return _channel.DeactivateSubscription();
    }

    internal void NotifyNetworkLost()
    {
        _channel.NotifyNetworkLost();
    }

    internal void NotifyNetworkRecovered()
    {
        _channel.NotifyNetworkRecovered();
    }

    private async Task OpenLobbyChannel(Proxy.MatchLobbyServiceClient client, long matchId)
    {
        if (!_hasLobbySubscription)
        {
            await client.OpenLobbyChannelAsync(_sessionToken, matchId).ConfigureAwait(false);
            _hasLobbySubscription = true;
        }
    }

    internal LobbySnapshot ReadCurrentLobby()
    {
        lock (_lobbyDataLock)
        {
            return _currentLobby
                ?? throw new InvalidOperationException("The lobby has not been loaded.");
        }
    }

    internal Task<MatchStatus> CreateMatch(
        int turnDurationSeconds, CancellationToken cancellation = default)
    {
        lock (_lobbyDataLock)
        {
            _invitationEmailCorrelationId = null;
        }
        return CreateLobbyMatch(
            client => client.CreateMatchAsync(
                _sessionToken, CreateConfiguration(turnDurationSeconds)),
            cancellation, nameof(CreateMatch));
    }

    internal Task<MatchStatus> InviteToMatch(
        long friendAccountId, int turnDurationSeconds, CancellationToken cancellation = default)
    {
        lock (_lobbyDataLock)
        {
            _invitationEmailCorrelationId = null;
        }
        async Task<Proxy.LobbySnapshot> CreateInvitation(Proxy.MatchLobbyServiceClient client)
        {
            string correlationId = OperationContext.Current.OutgoingMessageHeaders
                .GetHeader<string>(CorrelationHeader, DiagnosticsNamespace);
            Proxy.LobbySnapshot lobby = await client.InviteToMatchAsync(
                _sessionToken, friendAccountId, CreateConfiguration(turnDurationSeconds))
                .ConfigureAwait(false);
            lock (_lobbyDataLock)
            {
                _invitationEmailCorrelationId = correlationId;
            }
            _logger.LogInformation(
                "Private match {MatchId} created; its invitation email was queued. "
                    + "EmailCorrelationId: {EmailCorrelationId}", lobby.MatchId, correlationId);
            return lobby;
        }
        return CreateLobbyMatch(CreateInvitation, cancellation, nameof(InviteToMatch));
    }

    private Task<MatchStatus> CreateLobbyMatch(
        Func<Proxy.MatchLobbyServiceClient, Task<Proxy.LobbySnapshot>> openLobby,
        CancellationToken cancellation, string operationName)
    {
        async Task UpdateLobby(Proxy.MatchLobbyServiceClient client)
        {
            Proxy.LobbySnapshot lobby = await openLobby(client).ConfigureAwait(false);
            _hasLobbySubscription = true;
            lock (_lobbyDataLock)
            {
                _currentLobby = MapLobby(lobby);
            }

            _channel.RegisterActiveSubscription(
                (channelClient, token) =>
                    RestoreLobbySubscription(channelClient, lobby.MatchId, token),
                ReconnectionWindow);
        }

        return SendMatchOperation(UpdateLobby, cancellation, operationName);
    }

    private async Task RestoreLobbySubscription(
        Proxy.MatchLobbyServiceClient client,
        long matchId,
        CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        await client.OpenLobbyChannelAsync(_sessionToken, matchId).ConfigureAwait(false);
        _hasLobbySubscription = true;
        Proxy.LobbySnapshot? snapshot = await client.GetLobbyStateAsync(_sessionToken, matchId)
            .ConfigureAwait(false);
        if (snapshot == null || snapshot.State == Proxy.MatchState.Cancelled)
        {
            LobbyClosed?.Invoke(matchId);
            return;
        }

        if (snapshot.State == Proxy.MatchState.InProgress)
        {
            MatchStarted?.Invoke(CreateStartedMatchSnapshot(matchId));
            return;
        }

        if (snapshot.State == Proxy.MatchState.Waiting)
        {
            LobbySnapshot restored = MapLobby(snapshot);
            lock (_lobbyDataLock)
            {
                _currentLobby = restored;
            }
            LobbyRestored?.Invoke(restored);
        }
    }

    internal Task<MatchStatus> JoinMatch(
        string matchCode, CancellationToken cancellation = default)
    {
        async Task UpdateLobby(Proxy.MatchLobbyServiceClient client)
        {
            Proxy.LobbySnapshot lobby = await client.JoinMatchAsync(_sessionToken, matchCode)
                .ConfigureAwait(false);
            lock (_lobbyDataLock)
            {
                _currentLobby = MapLobby(lobby);
            }
        }
        return SendMatchOperation(UpdateLobby, cancellation, nameof(JoinMatch));
    }

    internal Task<MatchStatus> ChangeTurnDuration(
        long matchId, int turnDurationSeconds, CancellationToken cancellation = default)
    {
        async Task UpdateLobby(Proxy.MatchLobbyServiceClient client)
        {
            await OpenLobbyChannel(client, matchId).ConfigureAwait(false);
            Proxy.LobbySnapshot lobby = await client.ChangeTurnDurationAsync(
                _sessionToken, matchId, turnDurationSeconds)
                .ConfigureAwait(false);
            lock (_lobbyDataLock)
            {
                _currentLobby = MapLobby(lobby);
            }
        }
        return SendMatchOperation(UpdateLobby, cancellation, nameof(ChangeTurnDuration));
    }

    internal Task<MatchStatus> CancelMatch(long matchId, CancellationToken cancellation = default)
    {
        return SendMatchOperation(
            client => client.CancelMatchAsync(_sessionToken, matchId), cancellation,
            nameof(CancelMatch));
    }

    internal Task<MatchStatus> StartSystemMatch(
        long matchId, CancellationToken cancellation = default)
    {
        async Task StartMatch(Proxy.MatchLobbyServiceClient client)
        {
            Proxy.MatchStateSnapshot state = await client.StartSystemMatchAsync(
                _sessionToken, matchId)
                .ConfigureAwait(false);
            OnMatchStarted(state);
        }
        return SendMatchOperation(StartMatch, cancellation, nameof(StartSystemMatch));
    }

    public void OnMatchStarted(Proxy.MatchStateSnapshot state)
    {
        MatchStarted?.Invoke(MatchContractMapper.MapState(state));
    }

    public void OnLobbyClosed(long matchId)
    {
        LobbyClosed?.Invoke(matchId);
    }
    private static MatchStateSnapshot CreateStartedMatchSnapshot(long matchId)
    {
        return new MatchStateSnapshot(
            matchId,
            0,
            ConfirmedMatchState.InProgress,
            Array.Empty<ConfirmedBoardCell>(),
            0,
            0,
            null);
    }

    private static Proxy.MatchConfiguration CreateConfiguration(int seconds)
    {
        return new Proxy.MatchConfiguration
        {
            TurnDurationSeconds = seconds,
            OpponentKind = Proxy.OpponentKind.Human,
            CountsTowardStatistics = false
        };
    }
    private static LobbySnapshot MapLobby(Proxy.LobbySnapshot lobby)
    {
        return new LobbySnapshot(
            lobby.MatchId,
            lobby.MatchCode,
            lobby.Configuration.TurnDurationSeconds);
    }
    private async Task<MatchStatus> SendMatchOperation(
        Func<Proxy.MatchLobbyServiceClient, Task> operation, CancellationToken cancellation,
        string operationName)
    {
        MatchStatus status;
        try
        {
            await _channel.SendServiceCall(operation, cancellation, operationName)
                .ConfigureAwait(false);
            status = MatchStatus.Success;
        }
        catch (CommunicationException exception)
            when (MatchContractMapper.CanMapFailure(exception))
        {
            RemoteCall.ReportSessionRejection(exception, _sessionToken);
            status = MatchContractMapper.MapFailure(exception);
        }
        catch (CommunicationException exception) when (exception is not FaultException)
        {
            status = MatchStatus.ServiceUnavailable;
        }
        catch (TimeoutException)
        {
            status = MatchStatus.ServiceUnavailable;
        }
        return status;
    }

    public void Dispose()
    {
        _channel.Dispose();
    }
}
