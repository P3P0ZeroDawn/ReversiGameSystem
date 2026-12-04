using System;
using System.Diagnostics;
using System.ServiceModel;
using System.ServiceModel.Channels;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace ReversiGameSystem.Services;

internal enum ChannelConnectionState
{
    Disconnected = 0,
    Connected = 1,
    Reconnecting = 2,
    Failed = 3
}

internal sealed class DuplexChannel<TClient, TContract> : IDisposable
    where TClient : ClientBase<TContract>
    where TContract : class
{
    private const int RequestConcurrencyLimit = 1;
    private const long MaximumMessageBytes = 6291456;
    private const string CorrelationHeader = "CorrelationId";
    private const string DiagnosticsNamespace = "urn:reversi:diagnostics:v1";
    private const int ChannelReceiveTimeoutHours = 1;
    private const int ChannelSendTimeoutSeconds = 15;
    private const int InitialRetryDelaySeconds = 1;
    private const int SecondRetryDelaySeconds = 2;
    private const int MaximumRetryDelaySeconds = 5;
    private readonly object _channelLock = new object();
    private readonly SemaphoreSlim _requests = new SemaphoreSlim(
        RequestConcurrencyLimit,
        RequestConcurrencyLimit);
    private readonly Func<TClient> _createClient;
    private readonly ILogger _logger;
    private TClient? _client;
    private bool _disposed;
    private int _pendingCalls;
    private ChannelConnectionState _connectionState = ChannelConnectionState.Disconnected;
    private Func<TClient, CancellationToken, Task>? _restoreSubscription;
    private TimeSpan? _reconnectionWindow;
    private CancellationTokenSource? _recoveryCancellation;
    private CancellationTokenSource? _retryDelayCancellation;
    private Task? _recoveryTask;

    internal DuplexChannel(Func<TClient> createClient, ILogger logger)
    {
        _createClient = createClient ?? throw new ArgumentNullException(nameof(createClient));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    internal event Action? ConnectionLost;

    internal event Action? ChannelCreated;

    internal event Action<ChannelConnectionState>? ConnectionStateChanged;

    internal event Action? ChannelRecovered;

    internal event Action<Exception>? RecoveryFailed;

    internal ChannelConnectionState ConnectionState
    {
        get
        {
            lock (_channelLock)
            {
                return _connectionState;
            }
        }
    }

    internal static Binding CreateOverrideBinding(string endpoint)
    {
        if (!string.IsNullOrWhiteSpace(endpoint)
            && endpoint.StartsWith("net.pipe://", StringComparison.OrdinalIgnoreCase))
        {
            return new NetNamedPipeBinding(NetNamedPipeSecurityMode.None)
            {
                ReceiveTimeout = TimeSpan.FromHours(ChannelReceiveTimeoutHours),
                SendTimeout = TimeSpan.FromSeconds(ChannelSendTimeoutSeconds),
                MaxReceivedMessageSize = MaximumMessageBytes
            };
        }

        return CreateOverrideBinding();
    }

    internal static NetTcpBinding CreateOverrideBinding()
    {
        return new NetTcpBinding(SecurityMode.None)
        {
            ReceiveTimeout = TimeSpan.FromHours(ChannelReceiveTimeoutHours),
            SendTimeout = TimeSpan.FromSeconds(ChannelSendTimeoutSeconds),
            MaxReceivedMessageSize = MaximumMessageBytes
        };
    }

    internal async Task ActivateSubscription(
        Func<TClient, CancellationToken, Task> restoreSubscription,
        TimeSpan? reconnectionWindow = null,
        CancellationToken cancellation = default)
    {
        if (restoreSubscription == null)
        {
            throw new ArgumentNullException(nameof(restoreSubscription));
        }

        await DeactivateSubscription().ConfigureAwait(false);
        CancellationTokenSource recoveryCancellation = new CancellationTokenSource();
        lock (_channelLock)
        {
            if (_disposed)
            {
                recoveryCancellation.Dispose();
                throw new ObjectDisposedException(nameof(DuplexChannel<TClient, TContract>));
            }

            _restoreSubscription = restoreSubscription;
            _reconnectionWindow = reconnectionWindow;
            _recoveryCancellation = recoveryCancellation;
        }

        using CancellationTokenSource linkedCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(
                recoveryCancellation.Token,
                cancellation);
        try
        {
            await ExecuteOnChannel(restoreSubscription, linkedCancellation.Token)
                .ConfigureAwait(false);
            UpdateConnectionState(ChannelConnectionState.Connected);
        }
        catch
        {
            await DeactivateSubscription().ConfigureAwait(false);
            throw;
        }
    }

    internal void RegisterActiveSubscription(
        Func<TClient, CancellationToken, Task> restoreSubscription,
        TimeSpan? reconnectionWindow = null)
    {
        if (restoreSubscription == null)
        {
            throw new ArgumentNullException(nameof(restoreSubscription));
        }

        CancellationTokenSource? previousCancellation;
        lock (_channelLock)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(DuplexChannel<TClient, TContract>));
            }

            previousCancellation = _recoveryCancellation;
            _restoreSubscription = restoreSubscription;
            _reconnectionWindow = reconnectionWindow;
            _recoveryCancellation = new CancellationTokenSource();
        }

        previousCancellation?.Cancel();
        previousCancellation?.Dispose();
        UpdateConnectionState(ChannelConnectionState.Connected);
    }

    internal async Task DeactivateSubscription(Func<TClient, Task>? closeOnServer = null)
    {
        TClient? client;
        CancellationTokenSource? recoveryCancellation;
        CancellationTokenSource? retryDelayCancellation;
        Task? recoveryTask;

        lock (_channelLock)
        {
            _restoreSubscription = null;
            _reconnectionWindow = null;
            recoveryCancellation = _recoveryCancellation;
            _recoveryCancellation = null;
            retryDelayCancellation = _retryDelayCancellation;
            _retryDelayCancellation = null;
            recoveryTask = _recoveryTask;
            _recoveryTask = null;
            client = DetachClientLocked();
        }

        CancelRetryDelay(retryDelayCancellation);

        if (closeOnServer != null && client?.State == CommunicationState.Opened)
        {
            try
            {
                await closeOnServer(client).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is CommunicationException
                or TimeoutException
                or ObjectDisposedException
                or OperationCanceledException)
            {
                _logger.LogDebug(exception, "Closing subscription on the server did not complete.");
            }
        }

        recoveryCancellation?.Cancel();
        client?.Abort();
        if (recoveryTask != null)
        {
            await recoveryTask.ConfigureAwait(false);
        }

        recoveryCancellation?.Dispose();
        UpdateConnectionState(ChannelConnectionState.Disconnected);
    }

    internal void NotifyNetworkRecovered()
    {
        TaskCompletionSource<bool>? recoveryStart = null;
        CancellationTokenSource? retryDelayCancellation;
        lock (_channelLock)
        {
            if (_disposed || _restoreSubscription == null)
            {
                return;
            }

            retryDelayCancellation = _retryDelayCancellation;
            if (retryDelayCancellation == null
                && _connectionState != ChannelConnectionState.Connected
                && _recoveryCancellation != null
                && (_recoveryTask == null || _recoveryTask.IsCompleted))
            {
                recoveryStart = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                _recoveryTask = RunRecoveryLoop(_recoveryCancellation.Token, recoveryStart.Task);
            }
        }

        recoveryStart?.SetResult(true);
        CancelRetryDelay(retryDelayCancellation);
    }

    internal async Task SendServiceCall(
        Func<TClient, Task> operation,
        CancellationToken cancellation)
    {
        if (operation == null)
        {
            throw new ArgumentNullException(nameof(operation));
        }

        try
        {
            await ExecuteOnChannel((client, _) => operation(client), cancellation)
                .ConfigureAwait(false);
            bool updateToConnected;
            lock (_channelLock)
            {
                updateToConnected = _restoreSubscription == null;
            }

            if (updateToConnected)
            {
                UpdateConnectionState(ChannelConnectionState.Connected);
            }
        }
        catch (Exception exception) when (exception is CommunicationException
            or TimeoutException
            && exception is not FaultException)
        {
            cancellation.ThrowIfCancellationRequested();
            HandleDisconnect();
            throw;
        }
    }

    private async Task ExecuteOnChannel(
        Func<TClient, CancellationToken, Task> operation,
        CancellationToken cancellation,
        string? recoveryCorrelationId = null)
    {
        lock (_channelLock)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(DuplexChannel<TClient, TContract>));
            }

            _pendingCalls++;
        }

        bool acquired = false;
        TClient? client = null;
        string correlationId = recoveryCorrelationId ?? Guid.NewGuid().ToString("D");
        try
        {
            await _requests.WaitAsync(cancellation).ConfigureAwait(false);
            acquired = true;

            bool created = false;
            TClient? replaced = null;
            lock (_channelLock)
            {
                if (_disposed)
                {
                    throw new ObjectDisposedException(nameof(DuplexChannel<TClient, TContract>));
                }

                if (_client == null
                    || _client.State is CommunicationState.Faulted or CommunicationState.Closed)
                {
                    replaced = DetachClientLocked();
                    _client = _createClient();
                    _client.Endpoint.EndpointBehaviors.Add(new CallbackErrorBehavior());
                    _client.InnerChannel.Closed += OnChannelTerminated;
                    _client.InnerChannel.Faulted += OnChannelTerminated;
                    created = true;
                }

                client = _client;
            }

            replaced?.Abort();
            if (created)
            {
                ChannelCreated?.Invoke();
            }

            using CancellationTokenRegistration registration = cancellation.Register(client.Abort);
            cancellation.ThrowIfCancellationRequested();
            Task request;
            using (OperationContextScope scope = new OperationContextScope(client.InnerChannel))
            {
                OperationContext.Current.OutgoingMessageHeaders.Add(MessageHeader.CreateHeader(
                    CorrelationHeader,
                    DiagnosticsNamespace,
                    correlationId));
                request = operation(client, cancellation);
            }

            await request.ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
        }
        catch (Exception exception) when (exception is CommunicationException
            or TimeoutException
            && exception is not FaultException)
        {
            lock (_channelLock)
            {
                if (ReferenceEquals(_client, client))
                {
                    _ = DetachClientLocked();
                }
            }

            client?.Abort();
            cancellation.ThrowIfCancellationRequested();
            _logger.LogWarning(
                exception,
                "The service channel failed. CorrelationId: {CorrelationId}",
                correlationId);
            throw;
        }
        finally
        {
            if (acquired)
            {
                _requests.Release();
            }

            lock (_channelLock)
            {
                _pendingCalls--;
                if (_pendingCalls == 0)
                {
                    Monitor.PulseAll(_channelLock);
                    if (_disposed)
                    {
                        _requests.Dispose();
                    }
                }
            }
        }
    }

    private async Task RunRecoveryLoop(CancellationToken recoveryToken, Task recoveryStart)
    {
        await recoveryStart.ConfigureAwait(false);
        DateTime startedUtc = DateTime.UtcNow;
        Stopwatch duration = Stopwatch.StartNew();
        string correlationId = Guid.NewGuid().ToString("D");
        Exception? lastFailure = null;
        int attempt = 0;
        int startedAttempts = 0;
        bool completed = false;
        _logger.LogInformation(
            "Service channel recovery started. CorrelationId: {CorrelationId}", correlationId);

        try
        {
            await RestoreUntilCompleted().ConfigureAwait(false);
        }
        finally
        {
            if (!completed && recoveryToken.IsCancellationRequested)
            {
                _logger.LogInformation(
                    "Service channel recovery cancelled. CorrelationId: {CorrelationId}. "
                    + "ElapsedMilliseconds: {ElapsedMilliseconds}. Attempts: {Attempts}",
                    correlationId, duration.ElapsedMilliseconds, startedAttempts);
            }
        }

        async Task RestoreUntilCompleted()
        {
            while (!recoveryToken.IsCancellationRequested)
            {
                Func<TClient, CancellationToken, Task>? restore;
                TimeSpan? window;
                lock (_channelLock)
                {
                    if (_disposed || _restoreSubscription == null)
                    {
                        return;
                    }

                    restore = _restoreSubscription;
                    window = _reconnectionWindow;
                }

                if (attempt > 0 && !await WaitForNextAttempt(window).ConfigureAwait(false))
                {
                    return;
                }

                try
                {
                    await RestoreSubscription(restore).ConfigureAwait(false);
                    return;
                }
                catch (OperationCanceledException) when (recoveryToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception) when (exception is CommunicationException
                    or TimeoutException
                    or ObjectDisposedException)
                {
                    lastFailure = exception;
                    if (attempt == 0)
                    {
                        UpdateConnectionState(ChannelConnectionState.Reconnecting);
                        ConnectionLost?.Invoke();
                    }

                    attempt++;
                }
            }
        }

        async Task<bool> WaitForNextAttempt(TimeSpan? window)
        {
            TimeSpan? delay = GetRemainingDelay(attempt, startedUtc, window);
            if (delay.HasValue)
            {
                return await WaitRetryDelay(delay.Value, recoveryToken).ConfigureAwait(false);
            }

            completed = true;
            _logger.LogWarning(
                "Service channel recovery expired. CorrelationId: {CorrelationId}. "
                + "ElapsedMilliseconds: {ElapsedMilliseconds}. Attempts: {Attempts}",
                correlationId, duration.ElapsedMilliseconds, startedAttempts);
            UpdateConnectionState(ChannelConnectionState.Failed);
            if (lastFailure != null)
            {
                RecoveryFailed?.Invoke(lastFailure);
            }

            return false;
        }

        async Task RestoreSubscription(Func<TClient, CancellationToken, Task> restore)
        {
            FaultException? rejection = null;
            startedAttempts++;
            try
            {
                await ExecuteOnChannel(restore, recoveryToken, correlationId).ConfigureAwait(false);
            }
            catch (FaultException fault)
            {
                rejection = fault;
            }

            recoveryToken.ThrowIfCancellationRequested();
            completed = true;
            if (rejection == null)
            {
                _logger.LogInformation(
                    "Service channel recovered. CorrelationId: {CorrelationId}. "
                    + "ElapsedMilliseconds: {ElapsedMilliseconds}. Attempts: {Attempts}",
                    correlationId, duration.ElapsedMilliseconds, startedAttempts);
                UpdateConnectionState(ChannelConnectionState.Connected);
                ChannelRecovered?.Invoke();
            }
            else
            {
                LogLevel level = rejection is FaultException<ServerProxy.ServiceFault>
                    ? LogLevel.Error : LogLevel.Warning;
                _logger.Log(level,
                    "Service channel recovery rejected. CorrelationId: {CorrelationId}. "
                    + "ElapsedMilliseconds: {ElapsedMilliseconds}. Attempts: {Attempts}. "
                    + "FailureType: {FailureType}. ServerCorrelationId: {ServerCorrelationId}",
                    correlationId, duration.ElapsedMilliseconds, startedAttempts,
                    rejection.GetType().Name, RemoteCall.ReadServerCorrelation(rejection));
                UpdateConnectionState(ChannelConnectionState.Failed);
                RecoveryFailed?.Invoke(rejection);
            }
        }
    }

    private async Task<bool> WaitRetryDelay(TimeSpan delay, CancellationToken recoveryToken)
    {
        using CancellationTokenSource retryDelayCancellation = new CancellationTokenSource();
        lock (_channelLock)
        {
            if (_disposed || recoveryToken.IsCancellationRequested)
            {
                return false;
            }

            _retryDelayCancellation = retryDelayCancellation;
        }

        using CancellationTokenSource linkedCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(
                recoveryToken,
                retryDelayCancellation.Token);
        try
        {
            await Task.Delay(delay, linkedCancellation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception)
        {
            _logger.LogDebug(exception, "Duplex channel retry delay interrupted.");
        }
        finally
        {
            lock (_channelLock)
            {
                if (ReferenceEquals(_retryDelayCancellation, retryDelayCancellation))
                {
                    _retryDelayCancellation = null;
                }
            }
        }

        return !recoveryToken.IsCancellationRequested;
    }

    private static TimeSpan? GetRemainingDelay(
        int attempt,
        DateTime startedUtc,
        TimeSpan? reconnectionWindow)
    {
        TimeSpan delay = attempt switch
        {
            <= 1 => TimeSpan.FromSeconds(InitialRetryDelaySeconds),
            2 => TimeSpan.FromSeconds(SecondRetryDelaySeconds),
            _ => TimeSpan.FromSeconds(MaximumRetryDelaySeconds)
        };

        if (!reconnectionWindow.HasValue)
        {
            return delay;
        }

        TimeSpan remaining = reconnectionWindow.Value - (DateTime.UtcNow - startedUtc);
        if (remaining <= TimeSpan.Zero)
        {
            return null;
        }

        return delay <= remaining ? delay : remaining;
    }

    private void OnChannelTerminated(object? sender, EventArgs arguments)
    {
        TClient? terminatedClient = null;
        lock (_channelLock)
        {
            if (_disposed || _client == null || !ReferenceEquals(_client.InnerChannel, sender))
            {
                return;
            }

            terminatedClient = DetachClientLocked();
        }

        terminatedClient?.Abort();
        HandleDisconnect();
    }

    private void HandleDisconnect()
    {
        TaskCompletionSource<bool>? recoveryStart = null;
        bool startRecovery = false;
        lock (_channelLock)
        {
            if (_disposed)
            {
                return;
            }

            if (_restoreSubscription != null
                && _recoveryCancellation != null
                && !_recoveryCancellation.IsCancellationRequested)
            {
                if (_recoveryTask == null || _recoveryTask.IsCompleted)
                {
                    recoveryStart = new TaskCompletionSource<bool>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                    _recoveryTask = RunRecoveryLoop(
                        _recoveryCancellation.Token, recoveryStart.Task);
                }

                startRecovery = true;
            }
        }

        recoveryStart?.SetResult(true);
        if (!startRecovery)
        {
            UpdateConnectionState(ChannelConnectionState.Disconnected);
            ConnectionLost?.Invoke();
        }
    }

    private TClient? DetachClientLocked()
    {
        TClient? client = _client;
        _client = null;
        if (client != null)
        {
            client.InnerChannel.Closed -= OnChannelTerminated;
            client.InnerChannel.Faulted -= OnChannelTerminated;
        }

        return client;
    }

    private void UpdateConnectionState(ChannelConnectionState nextState)
    {
        bool changed = false;
        lock (_channelLock)
        {
            if (_connectionState != nextState)
            {
                _connectionState = nextState;
                changed = true;
            }
        }

        if (changed)
        {
            ConnectionStateChanged?.Invoke(nextState);
        }
    }

    internal void ResetConnection()
    {
        TClient? client;
        lock (_channelLock)
        {
            client = DetachClientLocked();
        }

        client?.Abort();
        UpdateConnectionState(ChannelConnectionState.Disconnected);
    }

    internal void WaitForPendingCalls()
    {
        lock (_channelLock)
        {
            while (_pendingCalls > 0)
            {
                Monitor.Wait(_channelLock);
            }
        }
    }

    public void Dispose()
    {
        TClient? client;
        CancellationTokenSource? recoveryCancellation;
        CancellationTokenSource? retryDelayCancellation;

        lock (_channelLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _restoreSubscription = null;
            _reconnectionWindow = null;
            recoveryCancellation = _recoveryCancellation;
            _recoveryCancellation = null;
            retryDelayCancellation = _retryDelayCancellation;
            _retryDelayCancellation = null;
            client = DetachClientLocked();
            if (_pendingCalls == 0)
            {
                _requests.Dispose();
            }
        }

        CancelRetryDelay(retryDelayCancellation);
        recoveryCancellation?.Cancel();
        recoveryCancellation?.Dispose();
        client?.Abort();
    }

    private void CancelRetryDelay(CancellationTokenSource? retryDelayCancellation)
    {
        if (retryDelayCancellation == null)
        {
            return;
        }

        try
        {
            retryDelayCancellation.Cancel();
        }
        catch (ObjectDisposedException exception)
        {
            _logger.LogDebug(
                exception,
                "Retry delay token source was already disposed before cancellation.");
        }
    }
}
