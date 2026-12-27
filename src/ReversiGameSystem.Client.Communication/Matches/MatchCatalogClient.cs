using System;
using System.Linq;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Infrastructure;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Matches;

[CallbackBehavior(UseSynchronizationContext = false, ConcurrencyMode = ConcurrencyMode.Multiple)]
internal sealed class MatchCatalogClient : IDisposable, Proxy.IMatchCatalogServiceCallback
{
    private readonly string _sessionToken;
    private readonly object _catalogDataLock = new object();
    private readonly DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService>
        _channel;

    private AvailableMatch[] _availableMatches = Array.Empty<AvailableMatch>();
    private MatchInformation[] _observableMatches = Array.Empty<MatchInformation>();
    private bool _hasCatalogSubscription;

    internal MatchCatalogClient(string sessionToken, ILogger<MatchCatalogClient> logger)
        : this(sessionToken, null, logger)
    {
    }

    internal MatchCatalogClient(
        string sessionToken,
        string? endpoint,
        ILogger<MatchCatalogClient> logger)
    {
        _sessionToken = sessionToken;
        Proxy.MatchCatalogServiceClient CreateClient()
        {
            Proxy.MatchCatalogServiceClient client;
            if (endpoint == null)
            {
                client = ServerConnectionFactory.CreateMatchCatalogClient(
                    new InstanceContext(this));
            }
            else
            {
                client = new Proxy.MatchCatalogServiceClient(
                    new InstanceContext(this),
                    DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService>
                        .CreateOverrideBinding(endpoint),
                    new EndpointAddress(endpoint));
            }

            return client;
        }

        _channel = new DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService>(
            CreateClient,
            logger);
        _channel.RecoveryFailed += failure =>
            RemoteCall.ReportSessionRejection(failure, _sessionToken);
        _channel.ChannelCreated += () =>
        {
            _hasCatalogSubscription = false;
        };
    }

    internal event Action? AvailableMatchesChanged;

    internal event Action? ObservableMatchesChanged;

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

    internal Task<MatchStatus> StartCatalog(CancellationToken cancellation = default)
    {
        bool initialConnect = true;
        async Task SubscribeCatalog(
            Proxy.MatchCatalogServiceClient client,
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            _hasCatalogSubscription = true;
            await client.OpenCatalogChannelAsync(_sessionToken).ConfigureAwait(false);
            if (!initialConnect)
            {
                AvailableMatchesChanged?.Invoke();
                ObservableMatchesChanged?.Invoke();
            }

            initialConnect = false;
        }

        return ExecuteCatalogCall(
            () => _channel.ActivateSubscription(SubscribeCatalog, null, cancellation),
            cancellation,
            resetSubscriptionOnFailure: true);
    }

    internal Task StopCatalog()
    {
        return _channel.DeactivateSubscription(CloseCatalogOnServer);
    }

    internal void NotifyNetworkLost()
    {
        _channel.NotifyNetworkLost();
    }

    internal void NotifyNetworkRecovered()
    {
        _channel.NotifyNetworkRecovered();
    }

    private async Task CloseCatalogOnServer(Proxy.MatchCatalogServiceClient client)
    {
        if (!_hasCatalogSubscription)
        {
            return;
        }

        try
        {
            await client.CloseCatalogChannelAsync(_sessionToken).ConfigureAwait(false);
        }
        finally
        {
            _hasCatalogSubscription = false;
        }
    }

    internal Task<MatchStatus> LoadAvailableMatches(CancellationToken cancellation = default)
    {
        async Task LoadMatches(Proxy.MatchCatalogServiceClient client)
        {
            Proxy.AvailableMatch[] matches = await client.GetAvailableMatchesAsync(_sessionToken)
                .ConfigureAwait(false);
            AvailableMatch[] mapped = matches.Select(MapAvailableMatch).ToArray();
            lock (_catalogDataLock)
            {
                _availableMatches = mapped;
            }
        }

        return ExecuteCatalogCall(
            () => _channel.SendServiceCall(LoadMatches, cancellation),
            cancellation,
            resetSubscriptionOnFailure: false);
    }

    internal Task<MatchStatus> LoadObservableMatches(CancellationToken cancellation = default)
    {
        async Task LoadMatches(Proxy.MatchCatalogServiceClient client)
        {
            Proxy.MatchInformation[] matches = await client.GetObservableMatchesAsync(
                _sessionToken).ConfigureAwait(false);
            MatchInformation[] mapped = matches.Select(MatchContractMapper.MapInformation)
                .ToArray();
            lock (_catalogDataLock)
            {
                _observableMatches = mapped;
            }
        }

        return ExecuteCatalogCall(
            () => _channel.SendServiceCall(LoadMatches, cancellation),
            cancellation,
            resetSubscriptionOnFailure: false);
    }

    internal AvailableMatch[] ReadAvailableMatches()
    {
        lock (_catalogDataLock)
        {
            return (AvailableMatch[])_availableMatches.Clone();
        }
    }

    internal MatchInformation[] ReadObservableMatches()
    {
        lock (_catalogDataLock)
        {
            return (MatchInformation[])_observableMatches.Clone();
        }
    }

    public void OnAvailableMatchesChanged()
    {
        AvailableMatchesChanged?.Invoke();
    }

    public void OnObservableMatchesChanged()
    {
        ObservableMatchesChanged?.Invoke();
    }

    private static AvailableMatch MapAvailableMatch(Proxy.AvailableMatch match)
    {
        AvailableMatch mapped = new AvailableMatch(
            match.MatchCode,
            match.CreatorDisplayName,
            match.TurnDurationSeconds,
            match.CreatorAccountId);
        return mapped;
    }

    private async Task<MatchStatus> ExecuteCatalogCall(
        Func<Task> action,
        CancellationToken cancellation,
        bool resetSubscriptionOnFailure)
    {
        MatchStatus status;
        try
        {
            await action().ConfigureAwait(false);
            return MatchStatus.Success;
        }
        catch (OperationCanceledException)
            when (resetSubscriptionOnFailure && !cancellation.IsCancellationRequested)
        {
            status = MatchStatus.ServiceUnavailable;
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

        if (resetSubscriptionOnFailure)
        {
            _hasCatalogSubscription = false;
        }

        return status;
    }

    public void Dispose()
    {
        _channel.Dispose();
    }
}
