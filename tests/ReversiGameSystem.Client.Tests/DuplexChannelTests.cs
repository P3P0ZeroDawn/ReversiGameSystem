using System;
using System.Collections.Generic;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Infrastructure;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class DuplexChannelTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void ActivateSubscription_ValidChannel_TransitionsToConnected()
    {
        using InMemoryClientWcfHost host = new InMemoryClientWcfHost();
        string token = OpenAuthenticatedToken(host);
        using DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService> channel =
            CreateCatalogDuplexChannel(host);
        List<ChannelConnectionState> states = new List<ChannelConnectionState>();
        channel.ConnectionStateChanged += states.Add;

        channel.ActivateSubscription(
            (client, _) => client.OpenCatalogChannelAsync(token),
            cancellation: TestContext.CancellationToken).GetAwaiter().GetResult();

        Assert.AreEqual(ChannelConnectionState.Connected, channel.ConnectionState);
        Assert.AreSequenceEqual(
            new[] { ChannelConnectionState.Connected }, states);
    }

    [TestMethod]
    public void ChannelClosed_HealthyServer_RecoversSilentlyWithoutReconnectingState()
    {
        using InMemoryClientWcfHost host = new InMemoryClientWcfHost();
        string token = OpenAuthenticatedToken(host);
        Proxy.MatchCatalogServiceClient? latestClient = null;
        int openCalls = 0;
        using DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService> channel =
            new DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService>(
                CreateCatalogClient,
                NullLogger.Instance);
        List<ChannelConnectionState> states = new List<ChannelConnectionState>();
        channel.ConnectionStateChanged += states.Add;
        ManualResetEventSlim reconnected = new ManualResetEventSlim(false);
        channel.ActivateSubscription(OpenCatalogSubscription,
            cancellation: TestContext.CancellationToken).GetAwaiter().GetResult();

        latestClient!.Close();
        bool recovered = reconnected.Wait(TimeSpan.FromSeconds(5), TestContext.CancellationToken);

        Task OpenCatalogSubscription(
            Proxy.MatchCatalogServiceClient client, CancellationToken cancellation)
        {
            if (Interlocked.Increment(ref openCalls) == 2)
            {
                reconnected.Set();
            }

            return client.OpenCatalogChannelAsync(token);
        }

        Assert.IsTrue(recovered);
        Assert.DoesNotContain(ChannelConnectionState.Reconnecting, states);
        Assert.AreEqual(ChannelConnectionState.Connected, channel.ConnectionState);

        Proxy.MatchCatalogServiceClient CreateCatalogClient()
        {
            latestClient = CreateCatalogProxy(host);
            return latestClient;
        }
    }

    [TestMethod]
    public void ChannelClosed_TransientFailureThenSuccess_EmitsReconnectingThenConnected()
    {
        using InMemoryClientWcfHost host = new InMemoryClientWcfHost();
        string token = OpenAuthenticatedToken(host);
        Proxy.MatchCatalogServiceClient? latestClient = null;
        int restoreCalls = 0;
        using DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService> channel =
            new DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService>(
                CreateCatalogClient,
                NullLogger.Instance);
        List<ChannelConnectionState> states = new List<ChannelConnectionState>();
        ManualResetEventSlim reconnected = new ManualResetEventSlim(false);
        channel.ConnectionStateChanged += RecordRecoveryState;
        channel.ActivateSubscription(OpenCatalogSubscription,
            cancellation: TestContext.CancellationToken).GetAwaiter().GetResult();

        latestClient!.Close();
        bool recovered = reconnected.Wait(TimeSpan.FromSeconds(5), TestContext.CancellationToken);

        Assert.IsTrue(recovered);
        Assert.AreSequenceEqual(
            new[]
            {
                ChannelConnectionState.Connected,
                ChannelConnectionState.Reconnecting,
                ChannelConnectionState.Connected
            }, states);

        Proxy.MatchCatalogServiceClient CreateCatalogClient()
        {
            latestClient = CreateCatalogProxy(host);
            return latestClient;
        }

        void RecordRecoveryState(ChannelConnectionState state)
        {
            states.Add(state);
            if (state == ChannelConnectionState.Connected && Volatile.Read(ref restoreCalls) >= 3)
            {
                reconnected.Set();
            }
        }

        Task OpenCatalogSubscription(
            Proxy.MatchCatalogServiceClient client, CancellationToken cancellation)
        {
            int callNumber = Interlocked.Increment(ref restoreCalls);
            if (callNumber == 2)
            {
                throw new CommunicationException("Simulated transient network drop.");
            }

            return client.OpenCatalogChannelAsync(token);
        }
    }

    [TestMethod]
    public void ChannelClosed_DomainFaultDuringRecovery_TransitionsToFailedAndRaisesRecoveryFailed()
    {
        using InMemoryClientWcfHost host = new InMemoryClientWcfHost();
        string token = OpenAuthenticatedToken(host);
        Proxy.MatchCatalogServiceClient? latestClient = null;
        int restoreCalls = 0;
        using DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService> channel =
            new DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService>(
                CreateCatalogClient,
                NullLogger.Instance);
        ManualResetEventSlim failedSignal = new ManualResetEventSlim(false);
        Exception? capturedFailure = null;
        channel.RecoveryFailed += exception =>
        {
            capturedFailure = exception;
            failedSignal.Set();
        };
        channel.ActivateSubscription(OpenCatalogSubscription,
            cancellation: TestContext.CancellationToken).GetAwaiter().GetResult();

        latestClient!.Abort();
        bool failed = failedSignal.Wait(TimeSpan.FromSeconds(5), TestContext.CancellationToken);

        Assert.IsTrue(failed);
        Assert.IsInstanceOfType(capturedFailure, typeof(FaultException));
        Assert.AreEqual(ChannelConnectionState.Failed, channel.ConnectionState);

        Proxy.MatchCatalogServiceClient CreateCatalogClient()
        {
            latestClient = CreateCatalogProxy(host);
            return latestClient;
        }

        Task OpenCatalogSubscription(
            Proxy.MatchCatalogServiceClient client, CancellationToken cancellation)
        {
            if (Interlocked.Increment(ref restoreCalls) >= 2)
            {
                throw new FaultException("Match closed.");
            }

            return client.OpenCatalogChannelAsync(token);
        }
    }

    [TestMethod]
    public void DeactivateSubscription_DuringBackoff_CancelsRecoveryAndTransitionsToDisconnected()
    {
        using InMemoryClientWcfHost host = new InMemoryClientWcfHost();
        string token = OpenAuthenticatedToken(host);
        Proxy.MatchCatalogServiceClient? latestClient = null;
        int restoreCalls = 0;
        using DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService> channel =
            new DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService>(
                CreateCatalogClient,
                NullLogger.Instance);
        ManualResetEventSlim reconnectingSignal = new ManualResetEventSlim(false);
        channel.ConnectionStateChanged += RecordRecoveryState;
        channel.ActivateSubscription(OpenCatalogSubscription,
            cancellation: TestContext.CancellationToken).GetAwaiter().GetResult();

        latestClient!.Abort();
        Assert.IsTrue(reconnectingSignal.Wait(TimeSpan.FromSeconds(5),
            TestContext.CancellationToken));

        channel.DeactivateSubscription().GetAwaiter().GetResult();

        Assert.AreEqual(ChannelConnectionState.Disconnected, channel.ConnectionState);

        Proxy.MatchCatalogServiceClient CreateCatalogClient()
        {
            latestClient = CreateCatalogProxy(host);
            return latestClient;
        }

        void RecordRecoveryState(ChannelConnectionState state)
        {
            if (state == ChannelConnectionState.Reconnecting)
            {
                reconnectingSignal.Set();
            }
        }

        Task OpenCatalogSubscription(
            Proxy.MatchCatalogServiceClient client, CancellationToken cancellation)
        {
            if (Interlocked.Increment(ref restoreCalls) >= 2)
            {
                throw new CommunicationException("Offline.");
            }

            return client.OpenCatalogChannelAsync(token);
        }
    }

    [TestMethod]
    public void NotifyNetworkRecovered_DuringBackoff_WakesRetryImmediately()
    {
        using InMemoryClientWcfHost host = new InMemoryClientWcfHost();
        string token = OpenAuthenticatedToken(host);
        Proxy.MatchCatalogServiceClient? latestClient = null;
        int restoreCalls = 0;
        bool allowRecovery = false;
        using DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService> channel =
            new DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService>(
                CreateCatalogClient,
                NullLogger.Instance);
        ManualResetEventSlim reconnectingSignal = new ManualResetEventSlim(false);
        ManualResetEventSlim connectedAfterRecovery = new ManualResetEventSlim(false);
        channel.ConnectionStateChanged += RecordRecoveryState;
        channel.ActivateSubscription(OpenCatalogSubscription,
            cancellation: TestContext.CancellationToken).GetAwaiter().GetResult();

        latestClient!.Abort();
        Assert.IsTrue(reconnectingSignal.Wait(TimeSpan.FromSeconds(5),
            TestContext.CancellationToken));

        Volatile.Write(ref allowRecovery, true);
        channel.NotifyNetworkRecovered();
        bool recoveredImmediately = connectedAfterRecovery.Wait(TimeSpan.FromMilliseconds(900),
            TestContext.CancellationToken);

        Assert.IsTrue(recoveredImmediately);
        Assert.AreEqual(ChannelConnectionState.Connected, channel.ConnectionState);

        Proxy.MatchCatalogServiceClient CreateCatalogClient()
        {
            latestClient = CreateCatalogProxy(host);
            return latestClient;
        }

        void RecordRecoveryState(ChannelConnectionState state)
        {
            if (state == ChannelConnectionState.Reconnecting)
            {
                reconnectingSignal.Set();
            }
            else if (state == ChannelConnectionState.Connected && Volatile.Read(ref allowRecovery))
            {
                connectedAfterRecovery.Set();
            }
        }

        Task OpenCatalogSubscription(
            Proxy.MatchCatalogServiceClient client, CancellationToken cancellation)
        {
            int call = Interlocked.Increment(ref restoreCalls);
            if (call >= 2 && !Volatile.Read(ref allowRecovery))
            {
                throw new CommunicationException("Offline.");
            }

            return client.OpenCatalogChannelAsync(token);
        }
    }

    private static DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService>
        CreateCatalogDuplexChannel(InMemoryClientWcfHost host)
    {
        return new DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService>(
            () => CreateCatalogProxy(host),
            NullLogger.Instance);
    }

    private static Proxy.MatchCatalogServiceClient CreateCatalogProxy(InMemoryClientWcfHost host)
    {
        return new Proxy.MatchCatalogServiceClient(
            new InstanceContext(new NoOpCatalogCallback()),
            InMemoryClientWcfHost.CreateBinding(),
            host.MatchCatalogEndpoint);
    }

    private static string OpenAuthenticatedToken(InMemoryClientWcfHost host)
    {
        SessionClient sessionClient = new SessionClient(
            NullLogger<SessionClient>.Instance,
            () => new Proxy.SessionServiceClient(
                InMemoryClientWcfHost.CreateBinding(),
                host.SessionEndpoint));
        SessionStatus status = sessionClient
            .CompleteLogin("ReviewAlpha", "000001")
            .GetAwaiter()
            .GetResult();
        Assert.AreEqual(SessionStatus.Success, status);
        return sessionClient.ReadAuthenticatedSession().SessionToken;
    }

    private sealed class NoOpCatalogCallback : Proxy.IMatchCatalogServiceCallback
    {
        public void OnAvailableMatchesChanged()
        {
        }

        public void OnObservableMatchesChanged()
        {
        }
    }
}
