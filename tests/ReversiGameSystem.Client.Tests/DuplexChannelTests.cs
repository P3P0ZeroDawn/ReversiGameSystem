using System;
using System.Collections.Generic;
using System.ServiceModel;
using System.Threading;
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
            (client, _) => client.OpenCatalogChannelAsync(token)).GetAwaiter().GetResult();

        Assert.AreEqual(ChannelConnectionState.Connected, channel.ConnectionState);
        CollectionAssert.AreEqual(
            new[] { ChannelConnectionState.Connected },
            states);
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
                () =>
                {
                    latestClient = new Proxy.MatchCatalogServiceClient(
                        new InstanceContext(new NoOpCatalogCallback()),
                        InMemoryClientWcfHost.CreateBinding(),
                        host.MatchCatalogEndpoint);
                    return latestClient;
                },
                NullLogger.Instance);
        List<ChannelConnectionState> states = new List<ChannelConnectionState>();
        channel.ConnectionStateChanged += states.Add;
        ManualResetEventSlim reconnected = new ManualResetEventSlim(false);
        channel.ActivateSubscription((client, _) =>
        {
            if (Interlocked.Increment(ref openCalls) == 2)
            {
                reconnected.Set();
            }

            return client.OpenCatalogChannelAsync(token);
        }).GetAwaiter().GetResult();

        latestClient!.Close();
        bool recovered = reconnected.Wait(TimeSpan.FromSeconds(5));

        Assert.IsTrue(recovered);
        Assert.IsFalse(states.Contains(ChannelConnectionState.Reconnecting));
        Assert.AreEqual(ChannelConnectionState.Connected, channel.ConnectionState);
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
                () =>
                {
                    latestClient = new Proxy.MatchCatalogServiceClient(
                        new InstanceContext(new NoOpCatalogCallback()),
                        InMemoryClientWcfHost.CreateBinding(),
                        host.MatchCatalogEndpoint);
                    return latestClient;
                },
                NullLogger.Instance);
        List<ChannelConnectionState> states = new List<ChannelConnectionState>();
        ManualResetEventSlim reconnected = new ManualResetEventSlim(false);
        channel.ConnectionStateChanged += state =>
        {
            states.Add(state);
            if (state == ChannelConnectionState.Connected && Volatile.Read(ref restoreCalls) >= 3)
            {
                reconnected.Set();
            }
        };
        channel.ActivateSubscription((client, _) =>
        {
            int callNumber = Interlocked.Increment(ref restoreCalls);
            if (callNumber == 2)
            {
                throw new CommunicationException("Simulated transient network drop.");
            }

            return client.OpenCatalogChannelAsync(token);
        }).GetAwaiter().GetResult();

        latestClient!.Close();
        bool recovered = reconnected.Wait(TimeSpan.FromSeconds(5));

        Assert.IsTrue(recovered);
        CollectionAssert.AreEqual(
            new[]
            {
                ChannelConnectionState.Connected,
                ChannelConnectionState.Reconnecting,
                ChannelConnectionState.Connected
            },
            states);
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
                () =>
                {
                    latestClient = new Proxy.MatchCatalogServiceClient(
                        new InstanceContext(new NoOpCatalogCallback()),
                        InMemoryClientWcfHost.CreateBinding(),
                        host.MatchCatalogEndpoint);
                    return latestClient;
                },
                NullLogger.Instance);
        ManualResetEventSlim failedSignal = new ManualResetEventSlim(false);
        Exception? capturedFailure = null;
        channel.RecoveryFailed += exception =>
        {
            capturedFailure = exception;
            failedSignal.Set();
        };
        channel.ActivateSubscription((client, _) =>
        {
            if (Interlocked.Increment(ref restoreCalls) >= 2)
            {
                throw new FaultException("Match closed.");
            }

            return client.OpenCatalogChannelAsync(token);
        }).GetAwaiter().GetResult();

        latestClient!.Abort();
        bool failed = failedSignal.Wait(TimeSpan.FromSeconds(5));

        Assert.IsTrue(failed);
        Assert.IsInstanceOfType(capturedFailure, typeof(FaultException));
        Assert.AreEqual(ChannelConnectionState.Failed, channel.ConnectionState);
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
                () =>
                {
                    latestClient = new Proxy.MatchCatalogServiceClient(
                        new InstanceContext(new NoOpCatalogCallback()),
                        InMemoryClientWcfHost.CreateBinding(),
                        host.MatchCatalogEndpoint);
                    return latestClient;
                },
                NullLogger.Instance);
        ManualResetEventSlim reconnectingSignal = new ManualResetEventSlim(false);
        channel.ConnectionStateChanged += state =>
        {
            if (state == ChannelConnectionState.Reconnecting)
            {
                reconnectingSignal.Set();
            }
        };
        channel.ActivateSubscription((client, _) =>
        {
            if (Interlocked.Increment(ref restoreCalls) >= 2)
            {
                throw new CommunicationException("Offline.");
            }

            return client.OpenCatalogChannelAsync(token);
        }).GetAwaiter().GetResult();

        latestClient!.Abort();
        Assert.IsTrue(reconnectingSignal.Wait(TimeSpan.FromSeconds(5)));

        channel.DeactivateSubscription().GetAwaiter().GetResult();

        Assert.AreEqual(ChannelConnectionState.Disconnected, channel.ConnectionState);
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
                () =>
                {
                    latestClient = new Proxy.MatchCatalogServiceClient(
                        new InstanceContext(new NoOpCatalogCallback()),
                        InMemoryClientWcfHost.CreateBinding(),
                        host.MatchCatalogEndpoint);
                    return latestClient;
                },
                NullLogger.Instance);
        ManualResetEventSlim reconnectingSignal = new ManualResetEventSlim(false);
        ManualResetEventSlim connectedAfterRecovery = new ManualResetEventSlim(false);
        channel.ConnectionStateChanged += state =>
        {
            if (state == ChannelConnectionState.Reconnecting)
            {
                reconnectingSignal.Set();
            }
            else if (state == ChannelConnectionState.Connected && Volatile.Read(ref allowRecovery))
            {
                connectedAfterRecovery.Set();
            }
        };
        channel.ActivateSubscription((client, _) =>
        {
            int call = Interlocked.Increment(ref restoreCalls);
            if (call >= 2 && !Volatile.Read(ref allowRecovery))
            {
                throw new CommunicationException("Offline.");
            }

            return client.OpenCatalogChannelAsync(token);
        }).GetAwaiter().GetResult();

        latestClient!.Abort();
        Assert.IsTrue(reconnectingSignal.Wait(TimeSpan.FromSeconds(5)));

        Volatile.Write(ref allowRecovery, true);
        channel.NotifyNetworkRecovered();
        bool recoveredImmediately = connectedAfterRecovery.Wait(TimeSpan.FromMilliseconds(900));

        Assert.IsTrue(recoveredImmediately);
        Assert.AreEqual(ChannelConnectionState.Connected, channel.ConnectionState);
    }

    private static DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService>
        CreateCatalogDuplexChannel(InMemoryClientWcfHost host)
    {
        return new DuplexChannel<Proxy.MatchCatalogServiceClient, Proxy.IMatchCatalogService>(
            () => new Proxy.MatchCatalogServiceClient(
                new InstanceContext(new NoOpCatalogCallback()),
                InMemoryClientWcfHost.CreateBinding(),
                host.MatchCatalogEndpoint),
            NullLogger.Instance);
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
