using System;
using System.Diagnostics;
using System.ServiceModel;
using System.ServiceModel.Channels;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace ReversiGameSystem.Infrastructure;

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
    private const int ChannelOpenTimeoutSeconds = 5;
    private const int ChannelSendTimeoutSeconds = 15;
    private const int InitialRetryDelaySeconds = 1;
    private const int SecondRetryDelaySeconds = 2;
    private const int MaximumRetryDelaySeconds = 5;
    private const string SubscriptionCloseFailureMessage =
        "Closing subscription on the server did not complete.";
    private const string ChannelFailureMessagePrefix =
        "The service channel failed. CorrelationId: ";
    private const string ChannelFailureMessage = ChannelFailureMessagePrefix + "{CorrelationId}";
    private const string RecoveryCancelledMessage =
        "Service channel recovery cancelled. RecoveryId: {RecoveryId}. "
        + "ElapsedMilliseconds: {ElapsedMilliseconds}. Attempts: {Attempts}";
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
                OpenTimeout = TimeSpan.FromSeconds(ChannelOpenTimeoutSeconds),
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
            OpenTimeout = TimeSpan.FromSeconds(ChannelOpenTimeoutSeconds),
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
        bool subscriptionActivated = false;
        try
        {
            await ExecuteOnChannel(restoreSubscription, linkedCancellation.Token)
                .ConfigureAwait(false);
            UpdateConnectionState(ChannelConnectionState.Connected);
            subscriptionActivated = true;
        }
        finally
        {
            if (!subscriptionActivated)
            {
                await DeactivateSubscription().ConfigureAwait(false);
            }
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

        await CloseSubscriptionOnServer(client, closeOnServer).ConfigureAwait(false);

        recoveryCancellation?.Cancel();
        client?.Abort();
        if (recoveryTask != null)
        {
            await recoveryTask.ConfigureAwait(false);
        }

        recoveryCancellation?.Dispose();
        UpdateConnectionState(ChannelConnectionState.Disconnected);
    }

    private async Task CloseSubscriptionOnServer(TClient? client,
        Func<TClient, Task>? closeOnServer)
    {
        if (closeOnServer != null && client?.State == CommunicationState.Opened)
        {
            try
            {
                await closeOnServer(client).ConfigureAwait(false);
            }
            catch (CommunicationException exception)
            {
                _logger.LogDebug(exception, SubscriptionCloseFailureMessage);
            }
            catch (TimeoutException exception)
            {
                _logger.LogDebug(exception, SubscriptionCloseFailureMessage);
            }
            catch (ObjectDisposedException exception)
            {
                _logger.LogDebug(exception, SubscriptionCloseFailureMessage);
            }
            catch (OperationCanceledException exception)
            {
                _logger.LogDebug(exception, SubscriptionCloseFailureMessage);
            }
        }
    }

    internal void NotifyNetworkLost()
    {
        TClient? clientToAbort = null;
        bool handleDisconnect = false;
        lock (_channelLock)
        {
            if (_disposed)
            {
                return;
            }

            if (_restoreSubscription != null
                && _connectionState == ChannelConnectionState.Connected)
            {
                clientToAbort = DetachClientLocked();
                handleDisconnect = true;
            }
            else if (_restoreSubscription == null && _client != null)
            {
                clientToAbort = DetachClientLocked();
            }
        }

        clientToAbort?.Abort();
        if (handleDisconnect)
        {
            UpdateConnectionState(ChannelConnectionState.Reconnecting);
            HandleDisconnect(CancellationToken.None);
        }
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
        CancellationToken cancellation,
        string? operationName = null)
    {
        if (operation == null)
        {
            throw new ArgumentNullException(nameof(operation));
        }

        try
        {
            await ExecuteOnChannel((client, _) => operation(client), cancellation,
                operationName: operationName)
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
        catch (CommunicationException exception) when (exception is not FaultException)
        {
            HandleDisconnect(cancellation);
            throw;
        }
        catch (TimeoutException)
        {
            HandleDisconnect(cancellation);
            throw;
        }
    }

    private async Task ExecuteOnChannel(
        Func<TClient, CancellationToken, Task> operation,
        CancellationToken cancellation,
        string? recoveryCorrelationId = null, string? operationName = null)
    {
        lock (_channelLock)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(DuplexChannel<TClient, TContract>));
            }

            _pendingCalls++;
        }

        bool requestSlotAcquired = false;
        TClient? client = null;
        string correlationId = recoveryCorrelationId ?? Guid.NewGuid().ToString("D");
        try
        {
            await _requests.WaitAsync(cancellation).ConfigureAwait(false);
            requestSlotAcquired = true;

            client = GetOrCreateChannel();

            using CancellationTokenRegistration registration = cancellation.Register(client.Abort);
            cancellation.ThrowIfCancellationRequested();
            await RemoteCall.EnsureChannelOpen(client, cancellation).ConfigureAwait(false);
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
        catch (FaultException fault) when (cancellation.IsCancellationRequested)
        {
            throw new OperationCanceledException("The service call was cancelled.",
                fault, cancellation);
        }
        catch (CommunicationException exception) when (exception is not FaultException)
        {
            AbortFailedChannel(client);
            cancellation.ThrowIfCancellationRequested();
            LogChannelFailure(exception, correlationId, operationName);
            throw new CommunicationException(
                ChannelFailureMessagePrefix + correlationId, exception);
        }
        catch (TimeoutException exception)
        {
            AbortFailedChannel(client);
            cancellation.ThrowIfCancellationRequested();
            LogChannelFailure(exception, correlationId, operationName);
            throw new TimeoutException(ChannelFailureMessagePrefix + correlationId, exception);
        }
        finally
        {
            CompletePendingCall(requestSlotAcquired);
        }
    }

    private void LogChannelFailure(Exception exception, string correlationId, string? operationName)
    {
        if (operationName == null)
        {
            _logger.LogWarning(exception, ChannelFailureMessage, correlationId);
        }
        else
        {
            _logger.LogWarning(exception,
                "The {Operation} service call lost its connection or timed out. "
                    + "CorrelationId: {CorrelationId}", operationName, correlationId);
        }
    }

    private void AbortFailedChannel(TClient? failedClient)
    {
        lock (_channelLock)
        {
            if (ReferenceEquals(_client, failedClient))
            {
                _ = DetachClientLocked();
            }
        }

        failedClient?.Abort();
    }

    private TClient GetOrCreateChannel()
    {
        TClient client;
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

        return client;
    }

    private void CompletePendingCall(bool requestSlotAcquired)
    {
        if (requestSlotAcquired)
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

    private async Task RunRecoveryLoop(CancellationToken recoveryToken, Task recoveryStart)
    {
        await recoveryStart.ConfigureAwait(false);
        DateTime startedUtc = DateTime.UtcNow;
        Stopwatch duration = Stopwatch.StartNew();
        string correlationId = Guid.NewGuid().ToString("D");
        Exception? lastFailure = null;
        int attempts = 0;
        _logger.LogInformation(
            "Service channel recovery started. RecoveryId: {RecoveryId}", correlationId);

        try
        {
            while (!recoveryToken.IsCancellationRequested)
            {
                Func<TClient, CancellationToken, Task>? restoreSubscription;
                TimeSpan? reconnectionWindow;
                lock (_channelLock)
                {
                    restoreSubscription = _restoreSubscription;
                    reconnectionWindow = _reconnectionWindow;
                }

                if (restoreSubscription == null)
                {
                    break;
                }

                TimeSpan remainingRecoveryTime = GetRemainingRecoveryTime(
                    attempts, startedUtc, reconnectionWindow);
                if (remainingRecoveryTime <= TimeSpan.Zero)
                {
                    ExpireRecovery(lastFailure, correlationId,
                        duration.ElapsedMilliseconds, attempts);
                    return;
                }

                TimeSpan retryDelay = GetRetryDelay(attempts, remainingRecoveryTime);
                if (!await WaitRetryDelay(retryDelay, recoveryToken).ConfigureAwait(false))
                {
                    break;
                }

                try
                {
                    attempts++;
                    await ExecuteOnChannel(restoreSubscription, recoveryToken, correlationId)
                        .ConfigureAwait(false);
                    recoveryToken.ThrowIfCancellationRequested();
                    _logger.LogInformation(
                        "Service channel recovered. RecoveryId: {RecoveryId}. "
                        + "ElapsedMilliseconds: {ElapsedMilliseconds}. Attempts: {Attempts}",
                        correlationId, duration.ElapsedMilliseconds, attempts);
                    UpdateConnectionState(ChannelConnectionState.Connected);
                    ChannelRecovered?.Invoke();
                    return;
                }
                catch (CommunicationException exception) when (exception is not FaultException)
                {
                    lastFailure = exception;
                    UpdateConnectionState(ChannelConnectionState.Reconnecting);
                }
                catch (TimeoutException exception)
                {
                    lastFailure = exception;
                    UpdateConnectionState(ChannelConnectionState.Reconnecting);
                }
                catch (ObjectDisposedException exception)
                {
                    lastFailure = exception;
                    UpdateConnectionState(ChannelConnectionState.Reconnecting);
                }
            }
        }
        catch (FaultException fault)
        {
            RejectRecovery(fault, correlationId, duration.ElapsedMilliseconds, attempts);
            return;
        }
        catch (OperationCanceledException cancellationFailure)
            when (recoveryToken.IsCancellationRequested)
        {
            _logger.LogDebug(cancellationFailure, "The channel recovery request was cancelled.");
        }

        _logger.LogInformation(RecoveryCancelledMessage,
            correlationId, duration.ElapsedMilliseconds, attempts);
    }

    private void ExpireRecovery(Exception? lastFailure, string correlationId,
        long elapsedMilliseconds, int attempts)
    {
        _logger.LogWarning(
            "Service channel recovery expired. RecoveryId: {RecoveryId}. "
            + "ElapsedMilliseconds: {ElapsedMilliseconds}. Attempts: {Attempts}",
            correlationId, elapsedMilliseconds, attempts);
        UpdateConnectionState(ChannelConnectionState.Failed);
        if (lastFailure != null)
        {
            RecoveryFailed?.Invoke(lastFailure);
        }
    }

    private void RejectRecovery(FaultException fault, string correlationId,
        long elapsedMilliseconds, int attempts)
    {
        LogLevel level = fault is FaultException<ServerProxy.ServiceFault>
            ? LogLevel.Error : LogLevel.Warning;
        _logger.Log(level,
            "Service channel recovery rejected. RecoveryId: {RecoveryId}. "
            + "ElapsedMilliseconds: {ElapsedMilliseconds}. Attempts: {Attempts}. "
            + "FailureType: {FailureType}. CorrelationId: {CorrelationId}",
            correlationId, elapsedMilliseconds, attempts,
            fault.GetType().Name, RemoteCall.ReadServerCorrelation(fault));
        UpdateConnectionState(ChannelConnectionState.Failed);
        RecoveryFailed?.Invoke(fault);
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

    private static TimeSpan GetRemainingRecoveryTime(
        int attempts, DateTime startedUtc, TimeSpan? reconnectionWindow)
    {
        if (attempts == 0 || !reconnectionWindow.HasValue)
        {
            return TimeSpan.MaxValue;
        }

        return reconnectionWindow.Value - (DateTime.UtcNow - startedUtc);
    }

    private static TimeSpan GetRetryDelay(int attempts, TimeSpan remainingRecoveryTime)
    {
        if (attempts == 0)
        {
            return TimeSpan.Zero;
        }

        TimeSpan delay = attempts switch
        {
            <= 1 => TimeSpan.FromSeconds(InitialRetryDelaySeconds),
            2 => TimeSpan.FromSeconds(SecondRetryDelaySeconds),
            _ => TimeSpan.FromSeconds(MaximumRetryDelaySeconds)
        };

        return delay <= remainingRecoveryTime ? delay : remainingRecoveryTime;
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
        HandleDisconnect(CancellationToken.None);
    }

    private void HandleDisconnect(CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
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
            if (nextState == ChannelConnectionState.Reconnecting)
            {
                ConnectionLost?.Invoke();
            }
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
