using System;
using System.IO;
using System.Linq;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Infrastructure;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Friendships;

internal sealed class FriendshipClient : IFriendshipClient, IDisposable
{
    private readonly ILogger<FriendshipClient> _logger;
    private readonly Func<InstanceContext, Proxy.FriendshipServiceClient> _createClient;
    private readonly object _friendshipDataLock = new object();
    private readonly FriendshipSnapshot _friendSnapshot = new FriendshipSnapshot();
    private readonly DuplexChannel<Proxy.FriendshipServiceClient, Proxy.IFriendshipService>
        _channel;
    private string? _sessionToken;
    private int _callbackGeneration;
    private bool _disposed;
    private PlayerAccount[] _searchPlayers = Array.Empty<PlayerAccount>();
    private PendingFriendRequest[] _pendingRequests = Array.Empty<PendingFriendRequest>();

    internal FriendshipClient(ILogger<FriendshipClient> logger)
        : this(logger, ServerConnectionFactory.CreateFriendshipClient)
    {
    }

    internal FriendshipClient(
        ILogger<FriendshipClient> logger,
        Func<InstanceContext, Proxy.FriendshipServiceClient> createClient)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _createClient = createClient ?? throw new ArgumentNullException(nameof(createClient));
        _channel = new DuplexChannel<Proxy.FriendshipServiceClient, Proxy.IFriendshipService>(
            CreateChannelClient,
            logger);
        _channel.ConnectionLost += () => ConnectionLost?.Invoke();
    }

    internal event Action? FriendsChanged;

    internal event Action? ConnectionLost;

    internal event Action<ChannelConnectionState>? ConnectionStateChanged
    {
        add { _channel.ConnectionStateChanged += value; }
        remove { _channel.ConnectionStateChanged -= value; }
    }

    internal event Action? RequestsChanged;

    internal event Action? MembershipChanged;

    public bool IsConnected
    {
        get
        {
            lock (_friendshipDataLock)
            {
                return _sessionToken != null
                    && _channel.ConnectionState == ChannelConnectionState.Connected;
            }
        }
    }

    public FriendSummary[] ReadFriends()
    {
        return _friendSnapshot.Read();
    }

    public PlayerAccount[] ReadPlayers()
    {
        lock (_friendshipDataLock)
        {
            return _searchPlayers.ToArray();
        }
    }

    public PendingFriendRequest[] ReadPendingRequests()
    {
        lock (_friendshipDataLock)
        {
            return _pendingRequests.ToArray();
        }
    }

    public async Task<FriendshipStatus> LoadFriends(string sessionToken)
    {
        Task RefreshFriendsChannel()
        {
            if (_channel.ConnectionState == ChannelConnectionState.Connected)
            {
                _channel.RegisterActiveSubscription(
                    (client, token) => RefreshFriendsSubscription(client, sessionToken, token));
                return _channel.SendServiceCall(
                    client => RefreshFriendsSubscription(
                        client, sessionToken, CancellationToken.None), CancellationToken.None,
                    nameof(LoadFriends));
            }
            return _channel.ActivateSubscription(
                (client, token) => RefreshFriendsSubscription(client, sessionToken, token));
        }

        try
        {
            return await ExecuteFriendshipCall(
                sessionToken, RefreshFriendsChannel)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException exception)
        {
            _logger.LogDebug(exception,
                "The LoadFriends subscription was cancelled before confirmation.");
            return FriendshipStatus.ServiceUnavailable;
        }
    }

    internal Task StopFriends()
    {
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

    public Task<FriendshipStatus> FindPlayers(string sessionToken, string searchText)
    {
        async Task SearchPlayers(Proxy.FriendshipServiceClient client)
        {
            Proxy.PlayerSummary[] players = await client.FindPlayersAsync(sessionToken, searchText)
                .ConfigureAwait(false);
            if (players == null)
            {
                throw new InvalidDataException("The service returned no player search collection.");
            }
            PlayerAccount[] mapped = players.Select(MapPlayerSummary).ToArray();
            lock (_friendshipDataLock)
            {
                if (_sessionToken != sessionToken)
                {
                    throw new CommunicationException(
                        "The friendship session changed during search.");
                }

                _searchPlayers = mapped;
            }
        }

        return SendOperation(sessionToken, nameof(FindPlayers), SearchPlayers);
    }

    public Task<FriendshipStatus> LoadPendingRequests(string sessionToken)
    {
        async Task ReadRequests(Proxy.FriendshipServiceClient client)
        {
            Proxy.FriendRequest[] requests = await client.GetPendingFriendRequestsAsync(
                sessionToken).ConfigureAwait(false);
            if (requests == null)
            {
                throw new InvalidDataException(
                    "The service returned no friend request collection.");
            }
            PendingFriendRequest[] mapped = requests.Select(MapRequest).ToArray();
            lock (_friendshipDataLock)
            {
                if (_sessionToken != sessionToken)
                {
                    throw new CommunicationException(
                        "The friendship session changed during refresh.");
                }

                _pendingRequests = mapped;
            }
        }

        return SendOperation(sessionToken, nameof(LoadPendingRequests), ReadRequests);
    }

    public async Task<FriendshipStatus> SendFriendRequest(
        string sessionToken,
        long recipientAccountId)
    {
        async Task SendRequest(Proxy.FriendshipServiceClient client)
        {
            Proxy.FriendRequest request = await client.SendFriendRequestAsync(
                sessionToken,
                recipientAccountId).ConfigureAwait(false);
            PendingFriendRequest confirmed = MapRequest(request);
            if (confirmed.Recipient.AccountId != recipientAccountId)
            {
                throw new InvalidDataException(
                    "The service returned a friend request for another recipient.");
            }
        }

        FriendshipStatus status = await SendOperation(
            sessionToken,
            nameof(SendFriendRequest),
            SendRequest,
            failure => failure is Proxy.FriendshipFailure.InvalidAccountId
                or Proxy.FriendshipFailure.CannotSendRequestToSelf
                or Proxy.FriendshipFailure.AccountUnavailable
                or Proxy.FriendshipFailure.FriendshipAlreadyExists
                or Proxy.FriendshipFailure.RequestAlreadyPending
                or Proxy.FriendshipFailure.InactiveAccount).ConfigureAwait(false);
        if (status == FriendshipStatus.Success)
        {
            RequestsChanged?.Invoke();
        }

        return status;
    }

    public async Task<FriendshipStatus> RespondToFriendRequest(
        string sessionToken,
        string requestId,
        bool accept)
    {
        FriendshipStatus status = await SendOperation(
            sessionToken,
            nameof(RespondToFriendRequest) + (accept ? ".Accept" : ".Reject"),
            client => client.RespondToFriendRequestAsync(sessionToken, requestId, accept),
            failure => failure is Proxy.FriendshipFailure.MissingRequestId
                or Proxy.FriendshipFailure.RequestUnavailable
                or Proxy.FriendshipFailure.UnauthorizedRequest
                or Proxy.FriendshipFailure.AccountUnavailable
                or Proxy.FriendshipFailure.InactiveAccount).ConfigureAwait(false);
        if (status == FriendshipStatus.Success)
        {
            RequestsChanged?.Invoke();
            if (accept)
            {
                MembershipChanged?.Invoke();
            }
        }

        return status;
    }

    public async Task<FriendshipStatus> RemoveFriend(string sessionToken, long friendAccountId)
    {
        FriendshipStatus status = await SendOperation(
            sessionToken,
            nameof(RemoveFriend),
            client => client.RemoveFriendAsync(sessionToken, friendAccountId),
            failure => failure is Proxy.FriendshipFailure.InvalidAccountId
                or Proxy.FriendshipFailure.FriendshipNotFound
                or Proxy.FriendshipFailure.InactiveAccount).ConfigureAwait(false);
        if (status == FriendshipStatus.Success)
        {
            lock (_friendshipDataLock)
            {
                if (_sessionToken == sessionToken)
                {
                    _friendSnapshot.Change(friendAccountId, FriendChange.Removed);
                }
            }

            FriendsChanged?.Invoke();
        }

        return status;
    }

    internal void Close()
    {
        _channel.WaitForPendingCalls();
        lock (_friendshipDataLock)
        {
            _sessionToken = null;
            Interlocked.Increment(ref _callbackGeneration);
            ClearConfirmedData();
        }

        _channel.DeactivateSubscription().GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        lock (_friendshipDataLock)
        {
            _disposed = true;
        }

        Close();
        _channel.Dispose();
    }

    private Proxy.FriendshipServiceClient CreateChannelClient()
    {
        int generation = Interlocked.Increment(ref _callbackGeneration);
        FriendshipCallback callback = new FriendshipCallback(
            (accountId, change) => OnFriendChanged(generation, accountId, change),
            () => OnRequestsChanged(generation),
            accepted => OnRequestResponded(generation, accepted));
        return _createClient(new InstanceContext(callback));
    }

    private async Task RefreshFriendsSubscription(
        Proxy.FriendshipServiceClient client,
        string sessionToken,
        CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        _friendSnapshot.BeginRefresh();
        bool refreshCompleted = false;
        try
        {
            await client.OpenFriendshipChannelAsync(sessionToken).ConfigureAwait(false);
            Proxy.FriendSummary[] friends = await client.GetFriendsAsync(sessionToken)
                .ConfigureAwait(false);
            ValidateFriends(friends);
            lock (_friendshipDataLock)
            {
                if (_sessionToken != sessionToken)
                {
                    throw new CommunicationException(
                        "The friendship session changed during refresh.");
                }

                _friendSnapshot.CompleteRefresh(friends);
                refreshCompleted = true;
            }

            FriendsChanged?.Invoke();
        }
        catch (FaultException<Proxy.SessionFault> fault)
        {
            RemoteCall.ReportSessionRejection(fault, sessionToken);
            throw;
        }
        finally
        {
            if (!refreshCompleted)
            {
                _friendSnapshot.CancelRefresh();
            }
        }
    }

    private Task<FriendshipStatus> SendOperation(
        string sessionToken,
        string operationName,
        Func<Proxy.FriendshipServiceClient, Task> operation,
        Func<Proxy.FriendshipFailure, bool>? canMapFailure = null)
    {
        async Task RunWithChannel(Proxy.FriendshipServiceClient client)
        {
            if (_channel.ConnectionState != ChannelConnectionState.Connected)
            {
                await client.OpenFriendshipChannelAsync(sessionToken).ConfigureAwait(false);
            }

            await operation(client).ConfigureAwait(false);
        }

        return ExecuteFriendshipCall(
            sessionToken,
            () => _channel.SendServiceCall(RunWithChannel, CancellationToken.None, operationName),
            canMapFailure);
    }

    private async Task<FriendshipStatus> ExecuteFriendshipCall(
        string sessionToken,
        Func<Task> action,
        Func<Proxy.FriendshipFailure, bool>? canMapFailure = null)
    {
        if (string.IsNullOrWhiteSpace(sessionToken))
        {
            return FriendshipStatus.InvalidSession;
        }

        lock (_friendshipDataLock)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(FriendshipClient));
            }

            if (_sessionToken != sessionToken)
            {
                _sessionToken = sessionToken;
                ClearConfirmedData();
            }
        }

        try
        {
            await action().ConfigureAwait(false);
            return FriendshipStatus.Success;
        }
        catch (FaultException<Proxy.FriendshipFault> fault)
            when (canMapFailure != null && canMapFailure(fault.Detail.Reason))
        {
            return MapFriendshipFailure(fault.Detail.Reason);
        }
        catch (FaultException<Proxy.SessionFault> fault) when (
            fault.Detail.Reason is Proxy.SessionFailure.MissingSessionToken
                or Proxy.SessionFailure.InvalidSession
                or Proxy.SessionFailure.InactiveAccount)
        {
            RemoteCall.ReportSessionRejection(fault, sessionToken);
            lock (_friendshipDataLock)
            {
                ClearConfirmedData();
            }

            _channel.ResetConnection();
            return MapSessionFailure(fault.Detail.Reason);
        }
        catch (Exception exception) when (RemoteCall.IsConnectionFailure(exception))
        {
            return FriendshipStatus.ServiceUnavailable;
        }
    }

    private void ClearConfirmedData()
    {
        _friendSnapshot.Clear();
        _searchPlayers = Array.Empty<PlayerAccount>();
        _pendingRequests = Array.Empty<PendingFriendRequest>();
    }

    private void OnFriendChanged(int generation, long accountId, FriendChange change)
    {
        bool unknownFriend;
        lock (_friendshipDataLock)
        {
            if (generation != Volatile.Read(ref _callbackGeneration))
            {
                return;
            }

            unknownFriend = !_friendSnapshot.Read().Any(friend => friend.AccountId == accountId);
            _friendSnapshot.Change(accountId, change);
        }

        FriendsChanged?.Invoke();
        if (unknownFriend && change != FriendChange.Removed)
        {
            MembershipChanged?.Invoke();
        }
    }

    private void OnRequestsChanged(int generation)
    {
        if (generation == Volatile.Read(ref _callbackGeneration))
        {
            RequestsChanged?.Invoke();
        }
    }

    private void OnRequestResponded(int generation, bool accepted)
    {
        if (generation != Volatile.Read(ref _callbackGeneration))
        {
            return;
        }

        RequestsChanged?.Invoke();
        if (accepted)
        {
            MembershipChanged?.Invoke();
        }
    }

    private static void ValidateFriends(Proxy.FriendSummary[] friends)
    {
        if (friends == null)
        {
            throw new InvalidDataException("The service returned no friend collection.");
        }
        foreach (Proxy.FriendSummary friend in friends)
        {
            if (friend == null)
            {
                throw new InvalidDataException("The service returned an empty friend entry.");
            }
            ValidateAccount(friend.Account);
        }
    }

    private static void ValidateAccount(Proxy.AccountReference account)
    {
        if (account == null || account.AccountId <= 0
            || string.IsNullOrWhiteSpace(account.Username))
        {
            throw new InvalidDataException("The service returned an invalid player identity.");
        }
    }

    private static PlayerAccount MapPlayerSummary(Proxy.PlayerSummary player)
    {
        if (player == null)
        {
            throw new InvalidDataException("The service returned an empty player entry.");
        }
        return MapPlayer(player.Account, player.HasProfileImage);
    }

    private static PlayerAccount MapPlayer(Proxy.AccountReference account, bool hasProfileImage)
    {
        ValidateAccount(account);
        return new PlayerAccount(account.AccountId, account.Username, hasProfileImage);
    }

    private static PendingFriendRequest MapRequest(Proxy.FriendRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.RequestId))
        {
            throw new InvalidDataException("The service returned an invalid pending request.");
        }

        return new PendingFriendRequest(
            request.RequestId,
            MapPlayer(request.Sender, false),
            MapPlayer(request.Recipient, false),
            request.CreatedAtUtc);
    }

    private static FriendshipStatus MapSessionFailure(Proxy.SessionFailure failure)
    {
        FriendshipStatus status = failure switch
        {
            Proxy.SessionFailure.InvalidSession => FriendshipStatus.InvalidSession,
            Proxy.SessionFailure.MissingSessionToken => FriendshipStatus.MissingSessionToken,
            Proxy.SessionFailure.InactiveAccount => FriendshipStatus.InactiveAccount,
            _ => throw new ArgumentOutOfRangeException(nameof(failure))
        };
        return status;
    }

    private static FriendshipStatus MapFriendshipFailure(Proxy.FriendshipFailure failure)
    {
        FriendshipStatus status = failure switch
        {
            Proxy.FriendshipFailure.InvalidAccountId => FriendshipStatus.InvalidAccountId,
            Proxy.FriendshipFailure.CannotSendRequestToSelf =>
                FriendshipStatus.CannotSendRequestToSelf,
            Proxy.FriendshipFailure.AccountUnavailable => FriendshipStatus.AccountUnavailable,
            Proxy.FriendshipFailure.FriendshipAlreadyExists =>
                FriendshipStatus.FriendshipAlreadyExists,
            Proxy.FriendshipFailure.RequestAlreadyPending => FriendshipStatus.RequestAlreadyPending,
            Proxy.FriendshipFailure.MissingRequestId => FriendshipStatus.MissingRequestId,
            Proxy.FriendshipFailure.RequestUnavailable => FriendshipStatus.RequestUnavailable,
            Proxy.FriendshipFailure.UnauthorizedRequest => FriendshipStatus.UnauthorizedRequest,
            Proxy.FriendshipFailure.FriendshipNotFound => FriendshipStatus.FriendshipNotFound,
            Proxy.FriendshipFailure.InactiveAccount => FriendshipStatus.InactiveAccount,
            _ => throw new ArgumentOutOfRangeException(nameof(failure))
        };
        return status;
    }
}
