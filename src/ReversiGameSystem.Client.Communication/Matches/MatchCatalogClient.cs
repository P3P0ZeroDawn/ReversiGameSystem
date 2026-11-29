using System;
using System.Linq;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Matches;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Services;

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
        _channel.ChannelCreated += () =>
        {
            _hasCatalogSubscription = false;
        };
    }

    internal event Action? AvailableMatchesChanged;

    internal event Action? ObservableMatchesChanged;

    internal Task<MatchStatus> OpenCatalogChannel(CancellationToken cancellation = default)
    {
        async Task Subscribe(Proxy.MatchCatalogServiceClient client)
        {
            if (!_hasCatalogSubscription)
            {
                await client.OpenCatalogChannelAsync(_sessionToken).ConfigureAwait(false);
                _hasCatalogSubscription = true;
            }
        }

        return SendCatalogOperation(Subscribe, cancellation);
    }

    internal Task<MatchStatus> CloseCatalogChannel(CancellationToken cancellation = default)
    {
        async Task Unsubscribe(Proxy.MatchCatalogServiceClient client)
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

        return SendCatalogOperation(Unsubscribe, cancellation);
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

        return SendCatalogOperation(LoadMatches, cancellation);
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

        return SendCatalogOperation(LoadMatches, cancellation);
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
            match.TurnDurationSeconds);
        return mapped;
    }

    private async Task<MatchStatus> SendCatalogOperation(
        Func<Proxy.MatchCatalogServiceClient, Task> operation,
        CancellationToken cancellation)
    {
        MatchStatus status;
        try
        {
            await _channel.SendServiceCall(operation, cancellation).ConfigureAwait(false);
            status = MatchStatus.Success;
        }
        catch (CommunicationException exception)
            when (MatchContractMapper.CanMapFailure(exception))
        {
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
