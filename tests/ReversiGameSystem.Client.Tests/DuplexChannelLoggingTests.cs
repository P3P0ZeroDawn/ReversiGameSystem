using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Infrastructure;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class DuplexChannelLoggingTests
{
    private static readonly TimeSpan CompletionTimeout = TimeSpan.FromSeconds(5);
    private InMemoryClientWcfHost _host = null!;
    private RecoveryLogger _logger = null!;
    private DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService>
        _channel = null!;
    private Proxy.MatchCatalogServiceClient _latestClient = null!;

    [TestInitialize]
    public void InitializeChannel()
    {
        _host = new InMemoryClientWcfHost();
        _logger = new RecoveryLogger();
        _channel = new DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService>(
            CreateCatalogClient, _logger);
    }

    [TestCleanup]
    public void DisposeChannel()
    {
        _channel.DeactivateSubscription().GetAwaiter().GetResult();
        _channel.Dispose();
        _host.Dispose();
        _logger.Dispose();
    }

    [TestMethod]
    public void Recovery_HealthyServer_LogsStartAndSuccessOnce()
    {
        BeginRecovery(_ => Task.CompletedTask);

        WaitForRecoveryLog();
        string[] actualEvents = _logger.Entries.Select(entry => entry.Message).ToArray();

        Assert.AreSequenceEqual(new[]
        {
            "Service channel recovery started.",
            "Service channel recovered."
        }, actualEvents);
    }

    [TestMethod]
    public void Recovery_HealthyServer_RecordsSuccessfulAttempt()
    {
        BeginRecovery(_ => Task.CompletedTask);

        WaitForRecoveryLog();
        object actualAttempts = _logger.Entries.Last().Properties["Attempts"];

        Assert.AreEqual(1, actualAttempts);
    }

    [TestMethod]
    public void Recovery_TransientFailure_ReusesRecoveryIdAcrossAttempts()
    {
        int recoveryAttempts = 0;
        BeginRecovery(_ => RestoreAfterFailure());

        WaitForRecoveryLog();
        int recoveryIdCount = _logger.Entries
            .Where(entry => entry.Properties.ContainsKey("RecoveryId"))
            .Select(entry => entry.Properties["RecoveryId"]).Distinct().Count();

        Assert.AreEqual(1, recoveryIdCount);

        Task RestoreAfterFailure()
        {
            recoveryAttempts++;
            if (recoveryAttempts == 1)
            {
                throw new CommunicationException("Simulated network failure.");
            }

            return Task.CompletedTask;
        }
    }

    [TestMethod]
    [DataRow(nameof(CommunicationException))]
    [DataRow(nameof(TimeoutException))]
    [DataRow(nameof(ObjectDisposedException))]
    public void Recovery_TransientFailure_RecordsBothAttempts(string failureType)
    {
        int recoveryAttempts = 0;
        BeginRecovery(_ => RestoreAfterFailure());

        WaitForRecoveryLog();
        object actualAttempts = _logger.Entries.Last().Properties["Attempts"];

        Assert.AreEqual(2, actualAttempts);

        Task RestoreAfterFailure()
        {
            recoveryAttempts++;
            if (recoveryAttempts == 1)
            {
                throw failureType switch
                {
                    nameof(TimeoutException) => new TimeoutException("Simulated timeout."),
                    nameof(ObjectDisposedException) => new ObjectDisposedException("TestChannel"),
                    _ => new CommunicationException("Simulated network failure.")
                };
            }

            return Task.CompletedTask;
        }
    }

    [TestMethod]
    public void Recovery_RepeatedTransientFailures_NotifiesConnectionLossOnce()
    {
        const int SimulatedFailureCount = 2;
        int recoveryAttempts = 0;
        int connectionLostNotifications = 0;
        _channel.ConnectionLost += () => Interlocked.Increment(ref connectionLostNotifications);
        BeginRecovery(_ => RestoreAfterFailures());

        WaitForRecoveryLog();
        int actualNotifications = Volatile.Read(ref connectionLostNotifications);

        Assert.AreEqual(1, actualNotifications);

        Task RestoreAfterFailures()
        {
            recoveryAttempts++;
            if (recoveryAttempts <= SimulatedFailureCount)
            {
                throw new CommunicationException("Simulated network failure.");
            }

            return Task.CompletedTask;
        }
    }

    [TestMethod]
    public void Recovery_ExpiredWindow_LogsOriginalExceptionOnlyOnce()
    {
        BeginRecovery(_ => Task.FromException(
            new CommunicationException("Offline.")), TimeSpan.Zero);

        WaitForRecoveryLog();
        int exceptionCount = _logger.Entries.Count(entry => entry.Exception != null);

        Assert.AreEqual(1, exceptionCount);
    }

    [TestMethod]
    public void Recovery_ExpiredWindow_LogsWarningWithoutDuplicateException()
    {
        BeginRecovery(_ => Task.FromException(
            new CommunicationException("Offline.")), TimeSpan.Zero);

        WaitForRecoveryLog();
        LogEntry expiration = _logger.Entries.Last();

        Assert.AreEqual((LogLevel.Warning, null), (expiration.Level, expiration.Exception));
    }

    [TestMethod]
    public void Recovery_DomainRejection_LogsWarning()
    {
        BeginRecovery(_ => Task.FromException(new FaultException("Match closed.")));

        WaitForRecoveryLog();
        LogLevel actualLevel = _logger.Entries.Last().Level;

        Assert.AreEqual(LogLevel.Warning, actualLevel);
    }

    [TestMethod]
    public void Recovery_ServiceFault_LogsServerCorrelation()
    {
        string serverCorrelation = Guid.NewGuid().ToString("D");
        Proxy.ServiceFault detail = new Proxy.ServiceFault { CorrelationId = serverCorrelation };
        BeginRecovery(_ => Task.FromException(new FaultException<Proxy.ServiceFault>(detail)));

        WaitForRecoveryLog();
        LogEntry rejection = _logger.Entries.Last();

        Assert.AreEqual((LogLevel.Error, serverCorrelation),
            (rejection.Level, rejection.Properties["CorrelationId"]));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Recovery_DeactivatedDuringRequest_LogsCancellationWithoutNetworkWarning(
        bool receiveFault)
    {
        TaskCompletionSource<bool> requestStarted = new TaskCompletionSource<bool>();
        BeginRecovery(WaitForCancellation);
        if (!requestStarted.Task.Wait(CompletionTimeout))
        {
            Assert.Fail("The recovery request did not start within the test timeout.");
        }

        _channel.DeactivateSubscription().GetAwaiter().GetResult();
        string[] actualEvents = _logger.Entries
            .Where(entry => entry.Level >= LogLevel.Information)
            .Select(entry => entry.Message).ToArray();

        Assert.AreSequenceEqual(new[]
        {
            "Service channel recovery started.",
            "Service channel recovery cancelled."
        }, actualEvents);

        Task WaitForCancellation(CancellationToken cancellation)
        {
            requestStarted.SetResult(true);
            TaskCompletionSource<bool> pendingRequest = new TaskCompletionSource<bool>();
            Exception cancellationFailure = receiveFault
                ? new FaultException("Response received during cancellation.")
                : new CommunicationException("Channel aborted during cancellation.");
            cancellation.Register(() => pendingRequest.TrySetException(cancellationFailure));
            return pendingRequest.Task;
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task SendServiceCall_ConnectionFailure_PreservesOriginalCause(bool timeout)
    {
        Exception originalFailure = timeout
            ? new TimeoutException("Simulated timeout.")
            : new CommunicationException("Simulated connection failure.");
        Task serviceCall = _channel.SendServiceCall(
            _ => Task.FromException(originalFailure), CancellationToken.None);

        Exception actualFailure;
        if (timeout)
        {
            actualFailure = await Assert.ThrowsAsync<TimeoutException>(() => serviceCall);
        }
        else
        {
            actualFailure = await Assert.ThrowsAsync<CommunicationException>(() => serviceCall);
        }

        Assert.AreSame(originalFailure, actualFailure.InnerException);
    }

    [TestMethod]
    public async Task SendServiceCall_UnexpectedFailure_PropagatesOriginalException()
    {
        InvalidOperationException originalFailure = new InvalidOperationException("Test failure.");
        Task serviceCall = _channel.SendServiceCall(
            _ => Task.FromException(originalFailure), CancellationToken.None);

        InvalidOperationException actualFailure =
            await Assert.ThrowsAsync<InvalidOperationException>(() => serviceCall);

        Assert.AreSame(originalFailure, actualFailure);
    }

    private void BeginRecovery(
        Func<CancellationToken, Task> restoreSubscription, TimeSpan? reconnectionWindow = null)
    {
        SessionClient session = new SessionClient(NullLogger<SessionClient>.Instance,
            () => new Proxy.SessionServiceClient(
                InMemoryClientWcfHost.CreateBinding(), _host.SessionEndpoint));
        session.CompleteLogin("ReviewAlpha", "000001").GetAwaiter().GetResult();
        string sessionToken = session.ReadAuthenticatedSession().SessionToken;
        bool initialSubscription = true;
        _channel.ActivateSubscription(RestoreSubscription, reconnectionWindow)
            .GetAwaiter().GetResult();
        _latestClient.Abort();

        Task RestoreSubscription(
            Proxy.MatchCatalogServiceClient client, CancellationToken cancellation)
        {
            if (initialSubscription)
            {
                initialSubscription = false;
                return client.OpenCatalogChannelAsync(sessionToken);
            }

            return restoreSubscription(cancellation);
        }
    }

    [TestMethod]
    [DataRow("SendFriendRequest")]
    [DataRow("RespondToFriendRequest.Accept")]
    [DataRow("RespondToFriendRequest.Reject")]
    [DataRow("RemoveFriend")]
    [DataRow("CreateMatch")]
    [DataRow("InviteToMatch")]
    [DataRow("JoinMatch")]
    [DataRow("ChangeTurnDuration")]
    [DataRow("CancelMatch")]
    [DataRow("StartSystemMatch")]
    public async Task SendServiceCall_NamedOperationFails_LogsCauseOnce(string operationName)
    {
        CommunicationException originalFailure = new CommunicationException("Connection test.");
        string[] recordedOperations = Array.Empty<string>();

        try
        {
            await _channel.SendServiceCall(_ => Task.FromException(originalFailure),
                CancellationToken.None, operationName);
        }
        catch (CommunicationException)
        {
            recordedOperations = _logger.Entries
                .Where(entry => ReferenceEquals(entry.Exception, originalFailure))
                .Select(entry => (string)entry.Properties["Operation"]).ToArray();
        }

        Assert.AreSequenceEqual(new[] { operationName }, recordedOperations);
    }

    private Proxy.MatchCatalogServiceClient CreateCatalogClient()
    {
        _latestClient = new Proxy.MatchCatalogServiceClient(
            new InstanceContext(new CatalogCallback()),
            InMemoryClientWcfHost.CreateBinding(), _host.MatchCatalogEndpoint);
        return _latestClient;
    }

    private void WaitForRecoveryLog()
    {
        if (!_logger.Completed.Wait(CompletionTimeout))
        {
            Assert.Fail("The recovery did not produce its completion log within the test timeout.");
        }
    }

    private sealed class RecoveryLogger : ILogger, IDisposable
    {
        public ConcurrentQueue<LogEntry> Entries { get; } = new ConcurrentQueue<LogEntry>();

        public ManualResetEventSlim Completed { get; } = new ManualResetEventSlim();

        public IDisposable BeginScope<TState>(TState state) where TState : notnull
        {
            return NullLogger.Instance.BeginScope(state);
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Dictionary<string, object> properties =
                ((IEnumerable<KeyValuePair<string, object>>)state!)
                .ToDictionary(property => property.Key, property => property.Value);
            string message = formatter(state, exception).Split('.')[0] + ".";
            Entries.Enqueue(new LogEntry(logLevel, message, exception, properties));
            if (message is "Service channel recovered." or "Service channel recovery expired."
                or "Service channel recovery rejected." or "Service channel recovery cancelled.")
            {
                Completed.Set();
            }
        }

        public void Dispose()
        {
            Completed.Dispose();
        }
    }

    private sealed class LogEntry
    {
        internal LogEntry(LogLevel level, string message, Exception? exception,
            Dictionary<string, object> properties)
        {
            Level = level;
            Message = message;
            Exception = exception;
            Properties = properties;
        }

        internal LogLevel Level { get; }

        internal string Message { get; }

        internal Exception? Exception { get; }

        internal Dictionary<string, object> Properties { get; }
    }

    private sealed class CatalogCallback : Proxy.IMatchCatalogServiceCallback
    {
        public void OnAvailableMatchesChanged()
        {
        }

        public void OnObservableMatchesChanged()
        {
        }
    }
}
