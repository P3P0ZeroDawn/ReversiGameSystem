using System;
using System.Collections.Generic;
using System.Linq;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Infrastructure;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Matches;

[CallbackBehavior(UseSynchronizationContext = false, ConcurrencyMode = ConcurrencyMode.Multiple)]
internal sealed class GameplayClient : IDisposable, Proxy.IGameplayMatchServiceCallback
{
    private static readonly TimeSpan DefaultReconnectionWindow = TimeSpan.FromSeconds(30);
    private readonly string _sessionToken;
    private readonly object _matchDataLock = new object();
    private readonly DuplexChannel<Proxy.GameplayMatchServiceClient, Proxy.IGameplayMatchService>
        _channel;

    private MatchRecord[] _matchHistory = Array.Empty<MatchRecord>();
    private bool _hasExcludedHistoryMatches;
    private bool _hasInconclusiveHistoryMatches;
    private readonly Dictionary<long, MatchRecording> _recordings =
        new Dictionary<long, MatchRecording>();
    private readonly HashSet<long> _observedMatches = new HashSet<long>();
    private readonly Dictionary<long, MatchMove[]> _moves = new Dictionary<long, MatchMove[]>();
    private readonly HashSet<long> _subscribedMatches = new HashSet<long>();
    private readonly Dictionary<long, MatchStateSnapshot> _states =
        new Dictionary<long, MatchStateSnapshot>();
    private readonly Dictionary<long, MatchInformation> _information =
        new Dictionary<long, MatchInformation>();
    private readonly Dictionary<long, Dictionary<int, ParticipantConnectionState>>
        _participantConnections =
            new Dictionary<long, Dictionary<int, ParticipantConnectionState>>();

    internal GameplayClient(string sessionToken, ILogger<GameplayClient> logger)
        : this(sessionToken, null, logger)
    {
    }

    internal GameplayClient(string sessionToken, string? endpoint, ILogger<GameplayClient> logger)
    {
        _sessionToken = sessionToken;
        Proxy.GameplayMatchServiceClient CreateClient()
        {
            Proxy.GameplayMatchServiceClient client;
            if (endpoint == null)
            {
                client = ServerConnectionFactory.CreateGameplayClient(new InstanceContext(this));
            }
            else
            {
                client = new Proxy.GameplayMatchServiceClient(new InstanceContext(this),
                    DuplexChannel<Proxy.GameplayMatchServiceClient, Proxy.IGameplayMatchService>
                        .CreateOverrideBinding(endpoint), new EndpointAddress(endpoint));
            }
            return client;
        }
        _channel = new DuplexChannel<Proxy.GameplayMatchServiceClient, Proxy.IGameplayMatchService>(
            CreateClient, logger);
        _channel.ChannelCreated += OnChannelCreated;
        _channel.RecoveryFailed += failure =>
            RemoteCall.ReportSessionRejection(failure, _sessionToken);
        _channel.ConnectionLost += () => ConnectionLost?.Invoke();
    }

    internal bool HasExcludedHistoryMatches
    {
        get
        {
            lock (_matchDataLock)
            {
                return _hasExcludedHistoryMatches;
            }
        }
    }

    internal bool HasInconclusiveHistoryMatches
    {
        get
        {
            lock (_matchDataLock)
            {
                return _hasInconclusiveHistoryMatches;
            }
        }
    }

    internal event Action<MatchStateSnapshot>? StateChanged;

    internal event Action<long>? ParticipantConnectionChanged;

    internal event Action? ConnectionLost;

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

    internal event Action? ChannelRecovered
    {
        add
        {
            _channel.ChannelRecovered += value;
        }
        remove
        {
            _channel.ChannelRecovered -= value;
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

    internal void NotifyNetworkLost()
    {
        _channel.NotifyNetworkLost();
    }

    internal void NotifyNetworkRecovered()
    {
        _channel.NotifyNetworkRecovered();
    }

    internal Task<MatchStatus> StartMatch(
        long matchId,
        TimeSpan? reconnectionWindow = null,
        CancellationToken cancellation = default)
    {
        async Task RestorePlayerMatch(Proxy.GameplayMatchServiceClient client,
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            bool hasInformation;
            lock (_matchDataLock)
            {
                hasInformation = _information.ContainsKey(matchId);
            }

            if (!hasInformation)
            {
                Proxy.MatchInformation information = await client.GetMatchInformationAsync(
                    _sessionToken,
                    matchId).ConfigureAwait(false);
                lock (_matchDataLock)
                {
                    _information[matchId] = MatchContractMapper.MapInformation(information);
                }
            }

            await RestoreGameplayState(client, matchId).ConfigureAwait(false);
        }

        return ExecuteGameplayCall(
            () => _channel.ActivateSubscription(
                RestorePlayerMatch,
                reconnectionWindow ?? DefaultReconnectionWindow,
                cancellation));
    }

    internal Task<MatchStatus> StartObserving(
        long matchId,
        TimeSpan? reconnectionWindow = null,
        CancellationToken cancellation = default)
    {
        async Task RestoreObserver(Proxy.GameplayMatchServiceClient client, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            await ObserveAndStoreState(client, matchId).ConfigureAwait(false);
        }

        return ExecuteGameplayCall(
            () => _channel.ActivateSubscription(
                RestoreObserver,
                reconnectionWindow ?? DefaultReconnectionWindow,
                cancellation));
    }

    internal Task StopMatch(long matchId)
    {
        lock (_matchDataLock)
        {
            _observedMatches.Remove(matchId);
            _subscribedMatches.Remove(matchId);
        }

        return _channel.DeactivateSubscription();
    }

    private void OnChannelCreated()
    {
        lock (_matchDataLock)
        {
            _subscribedMatches.Clear();
        }
    }

    private async Task OpenGameplayChannel(Proxy.GameplayMatchServiceClient client, long matchId)
    {
        bool subscribed;
        bool observing;
        lock (_matchDataLock)
        {
            subscribed = _subscribedMatches.Contains(matchId);
            observing = _observedMatches.Contains(matchId);
        }
        if (!subscribed)
        {
            if (observing)
            {
                Proxy.MatchStateSnapshot snapshot = await client.ObserveMatchAsync(
                    _sessionToken, matchId).ConfigureAwait(false);
                StoreState(MatchContractMapper.MapState(snapshot));
            }
            else
            {
                await client.OpenMatchChannelAsync(_sessionToken, matchId).ConfigureAwait(false);
            }
            lock (_matchDataLock)
            {
                _subscribedMatches.Add(matchId);
            }
        }
    }

    internal Task<MatchStatus> LoadMatchHistory(CancellationToken cancellation = default)
    {
        async Task LoadHistory(Proxy.GameplayMatchServiceClient client)
        {
            Proxy.MatchHistoryResult result = await client.GetMatchHistoryAsync(
                _sessionToken).ConfigureAwait(false);
            MatchRecord[] matches = result.Matches.Select(MatchContractMapper.MapRecord).ToArray();
            lock (_matchDataLock)
            {
                _matchHistory = matches;
                _hasExcludedHistoryMatches = result.HasExcludedMatches;
                _hasInconclusiveHistoryMatches = result.HasInconclusiveMatches;
            }
        }
        return SendMatchOperation(LoadHistory, cancellation, nameof(LoadMatchHistory));
    }

    internal MatchRecord[] ReadMatchHistory()
    {
        lock (_matchDataLock)
        {
            return (MatchRecord[])_matchHistory.Clone();
        }
    }

    internal Task<MatchStatus> LoadMatchDetails(long matchId,
        CancellationToken cancellation = default)
    {
        async Task LoadDetails(Proxy.GameplayMatchServiceClient client)
        {
            Proxy.MatchDetails details = await client.GetMatchDetailsAsync(
                _sessionToken, matchId).ConfigureAwait(false);
            MatchRecording recording = MatchContractMapper.MapRecording(details);
            lock (_matchDataLock)
            {
                _recordings[matchId] = recording;
            }
        }
        return SendMatchOperation(LoadDetails, cancellation, nameof(LoadMatchDetails));
    }

    internal MatchRecording ReadMatchDetails(long matchId)
    {
        lock (_matchDataLock)
        {
            if (!_recordings.ContainsKey(matchId))
            {
                throw new InvalidOperationException("The match recording has not been loaded.");
            }
            return _recordings[matchId];
        }
    }

    internal Task<MatchStatus> ObserveMatch(long matchId, CancellationToken cancellation = default)
    {
        return SendMatchOperation(client => ObserveAndStoreState(client, matchId), cancellation,
            nameof(ObserveMatch));
    }

    private async Task ObserveAndStoreState(Proxy.GameplayMatchServiceClient client, long matchId)
    {
        Proxy.MatchStateSnapshot state = await client.ObserveMatchAsync(
            _sessionToken, matchId).ConfigureAwait(false);
        Proxy.MatchInformation information = await client.GetMatchInformationAsync(
            _sessionToken, matchId).ConfigureAwait(false);
        lock (_matchDataLock)
        {
            _observedMatches.Add(matchId);
            _subscribedMatches.Add(matchId);
            _information[matchId] = MatchContractMapper.MapInformation(information);
        }

        StoreState(MatchContractMapper.MapState(state));
    }

    internal Task<MatchStatus> LoadMoveHistory(long matchId,
        CancellationToken cancellation = default)
    {
        async Task LoadMoves(Proxy.GameplayMatchServiceClient client)
        {
            Proxy.MoveRecord[] records = await client.GetMoveHistoryAsync(
                _sessionToken, matchId).ConfigureAwait(false);
            MatchMove[] moves = records.Select(MatchContractMapper.MapMove).ToArray();
            lock (_matchDataLock)
            {
                _moves[matchId] = moves;
            }
        }
        return SendMatchOperation(LoadMoves, cancellation, nameof(LoadMoveHistory));
    }

    internal MatchMove[] ReadMoveHistory(long matchId)
    {
        lock (_matchDataLock)
        {
            if (!_moves.ContainsKey(matchId))
            {
                throw new InvalidOperationException("The match movements have not been loaded.");
            }
            return (MatchMove[])_moves[matchId].Clone();
        }
    }

    internal Task<MatchStatus> LoadMatchInformation(
        long matchId, CancellationToken cancellation = default)
    {
        async Task LoadInformation(Proxy.GameplayMatchServiceClient client)
        {
            await OpenGameplayChannel(client, matchId).ConfigureAwait(false);
            Proxy.MatchInformation information = await client.GetMatchInformationAsync(
                _sessionToken, matchId)
                .ConfigureAwait(false);
            lock (_matchDataLock)
            {
                _information[matchId] = MatchContractMapper.MapInformation(information);
            }
        }
        return SendMatchOperation(LoadInformation, cancellation, nameof(LoadMatchInformation));
    }

    internal MatchInformation ReadMatchInformation(long matchId)
    {
        lock (_matchDataLock)
        {
            if (!_information.ContainsKey(matchId))
            {
                throw new InvalidOperationException("The match information has not been loaded.");
            }
            return _information[matchId];
        }
    }

    internal Task<MatchStatus> LoadMatchState(
        long matchId, CancellationToken cancellation = default)
    {
        return SendMatchOperation(client => RestoreGameplayState(client, matchId),
            cancellation, nameof(LoadMatchState));
    }

    internal Task<MatchStatus> PlacePiece(
        MatchPlacement placement, CancellationToken cancellation = default)
    {
        if (placement == null)
        {
            throw new ArgumentNullException(nameof(placement));
        }
        Proxy.PiecePlacement request = new Proxy.PiecePlacement
        {
            MatchId = placement.MatchId,
            ExpectedMatchStateVersion = placement.ExpectedVersion,
            Row = placement.Row,
            Column = placement.Column
        };
        async Task PlaceMatchPiece(Proxy.GameplayMatchServiceClient client)
        {
            await OpenGameplayChannel(client, request.MatchId).ConfigureAwait(false);
            Proxy.MatchStateSnapshot state = await client.PlacePieceAsync(_sessionToken, request)
                .ConfigureAwait(false);
            StoreState(MatchContractMapper.MapState(state));
        }
        return SendMatchOperation(PlaceMatchPiece, cancellation, nameof(PlacePiece));
    }

    internal Task<MatchStatus> ForfeitMatch(
        long matchId, CancellationToken cancellation = default)
    {
        async Task ForfeitParticipant(Proxy.GameplayMatchServiceClient client)
        {
            await OpenGameplayChannel(client, matchId).ConfigureAwait(false);
            Proxy.MatchConclusion conclusion = await client.ForfeitMatchAsync(
                _sessionToken, matchId).ConfigureAwait(false);
            lock (_matchDataLock)
            {
                if (_states.TryGetValue(matchId, out MatchStateSnapshot? current)
                    && current.Version <= conclusion.MatchStateVersion)
                {
                    _states[matchId] = new MatchStateSnapshot(
                        matchId,
                        conclusion.MatchStateVersion,
                        ConfirmedMatchState.Finished,
                        current.Board,
                        conclusion.BlackPieceCount,
                        conclusion.WhitePieceCount,
                        null)
                    {
                        Conclusion = MatchContractMapper.MapConclusion(conclusion)
                    };
                }
            }
        }
        return SendMatchOperation(ForfeitParticipant, cancellation, nameof(ForfeitMatch));
    }

    internal Task<MatchStatus> RestoreMatchConnection(long matchId, CancellationToken cancellation)
    {
        return SendMatchOperation(client => RestoreGameplayState(client, matchId), cancellation,
            nameof(RestoreMatchConnection));
    }

    private async Task RestoreGameplayState(
        Proxy.GameplayMatchServiceClient client,
        long matchId)
    {
        try
        {
            await OpenGameplayChannel(client, matchId).ConfigureAwait(false);
        }
        catch (FaultException<Proxy.MatchFault> fault)
            when (fault.Detail.Reason is Proxy.MatchFailure.MatchNotInProgress
                or Proxy.MatchFailure.SpectatingUnavailable)
        {
            Proxy.MatchStateSnapshot current = await client.GetMatchStateAsync(
                _sessionToken, matchId).ConfigureAwait(false);
            if ((ConfirmedMatchState)current.State is not
                (ConfirmedMatchState.Finished or ConfirmedMatchState.Inconclusive))
            {
                throw;
            }

            StoreState(MatchContractMapper.MapState(current));
            return;
        }

        Proxy.MatchStateSnapshot state = await client.GetMatchStateAsync(
            _sessionToken, matchId).ConfigureAwait(false);
        StoreState(MatchContractMapper.MapState(state));
    }
    internal bool HasMatchState(long id)
    {
        lock (_matchDataLock)
        {
            return _states.ContainsKey(id);
        }
    }
    internal MatchStateSnapshot ReadMatchState(long id)
    {
        lock (_matchDataLock)
        {
            if (!_states.ContainsKey(id))
            {
                throw new InvalidOperationException("The match state is not available.");
            }
            return _states[id];
        }
    }
    internal ParticipantConnectionState ReadParticipantConnection(long matchId, int seatNumber)
    {
        lock (_matchDataLock)
        {
            if (_participantConnections.ContainsKey(matchId)
                && _participantConnections[matchId].ContainsKey(seatNumber))
            {
                return _participantConnections[matchId][seatNumber];
            }

            return ParticipantConnectionState.Unknown;
        }
    }
    private void StoreState(MatchStateSnapshot state)
    {
        lock (_matchDataLock)
        {
            if (_states.ContainsKey(state.MatchId)
                && _states[state.MatchId].Version >= state.Version)
            {
                return;
            }

            _states[state.MatchId] = state;
        }

        StateChanged?.Invoke(state);
    }
    public void OnParticipantConnectionChanged(long matchId, int seatNumber, bool isConnected)
    {
        lock (_matchDataLock)
        {
            if (!_participantConnections.ContainsKey(matchId))
            {
                _participantConnections.Add(
                    matchId, new Dictionary<int, ParticipantConnectionState>());
            }

            _participantConnections[matchId][seatNumber] = isConnected
                ? ParticipantConnectionState.Connected
                : ParticipantConnectionState.Disconnected;
        }

        ParticipantConnectionChanged?.Invoke(matchId);
    }
    public void OnMatchStateChanged(Proxy.MatchStateSnapshot state)
    {
        StoreState(MatchContractMapper.MapState(state));
    }
    private Task<MatchStatus> SendMatchOperation(
        Func<Proxy.GameplayMatchServiceClient, Task> operation, CancellationToken cancellation,
        string operationName)
    {
        return ExecuteGameplayCall(() => _channel.SendServiceCall(
            operation, cancellation, operationName));
    }

    private async Task<MatchStatus> ExecuteGameplayCall(Func<Task> action)
    {
        MatchStatus status;
        try
        {
            await action().ConfigureAwait(false);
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
