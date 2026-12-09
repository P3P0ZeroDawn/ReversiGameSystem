using System;
using System.ServiceModel;
using System.ServiceModel.Description;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Infrastructure;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class FriendshipConnectionTests
{
    private const int ResponseTimeoutSeconds = 5;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task LoadFriends_ServerUnavailable_ReturnsUnavailable()
    {
        string address = "net.pipe://localhost/ReversiOfflineFriendship/"
            + Guid.NewGuid().ToString("N");
        using FriendshipClient client = new FriendshipClient(
            NullLogger<FriendshipClient>.Instance,
            context => new Proxy.FriendshipServiceClient(
                context, CreateBinding(), new EndpointAddress(address)));

        FriendshipStatus status = await client.LoadFriends("test-session");

        Assert.AreEqual(FriendshipStatus.ServiceUnavailable, status);
    }

    [TestMethod]
    public async Task LoadFriends_SubscriptionStoppedBeforeReply_ReturnsUnavailable()
    {
        string address = "net.pipe://localhost/ReversiFriendshipCancellation/"
            + Guid.NewGuid().ToString("N");
        using ManualResetEventSlim requestStarted = new ManualResetEventSlim();
        using ManualResetEventSlim releaseRequest = new ManualResetEventSlim();
        FriendshipStubService service = new FriendshipStubService
        {
            RequestStarted = requestStarted,
            ContinueRequest = releaseRequest
        };
        using ServiceHost host = new ServiceHost(service, new Uri(address));
        ServiceEndpoint endpoint = host.AddServiceEndpoint(
            typeof(Proxy.IFriendshipService), CreateBinding(), string.Empty);
        foreach (OperationDescription operation in endpoint.Contract.Operations)
        {
            operation.TaskMethod = null;
        }
        host.Open();
        using FriendshipClient client = new FriendshipClient(
            NullLogger<FriendshipClient>.Instance,
            context => new Proxy.FriendshipServiceClient(
                context, CreateBinding(), new EndpointAddress(address)));
        try
        {
            Task<FriendshipStatus> request = client.LoadFriends("test-session");
            if (!requestStarted.Wait(TimeSpan.FromSeconds(ResponseTimeoutSeconds),
                TestContext.CancellationToken))
            {
                throw new TimeoutException("The friends query did not reach the test server.");
            }
            Task stop = client.StopFriends();
            releaseRequest.Set();

            FriendshipStatus status = await request;
            await stop;

            Assert.AreEqual(FriendshipStatus.ServiceUnavailable, status);
        }
        finally
        {
            releaseRequest.Set();
            host.Abort();
        }
    }

    [TestMethod]
    public void GeneratedProxy_ReceivesPresenceAndPropagatesTypedSessionFault()
    {
        string address = "net.pipe://localhost/ReversiFriendshipTests/"
            + Guid.NewGuid().ToString("N");
        FriendshipStubService service = new FriendshipStubService();
        ServiceHost host = new ServiceHost(service, new Uri(address));
        try
        {
            ServiceEndpoint endpoint = host.AddServiceEndpoint(
                typeof(Proxy.IFriendshipService), CreateBinding(), string.Empty);
            // The generated consumer exposes sync and Task variants of each operation.
            // A test host dispatches only the sync implementation; wire metadata is unchanged.
            foreach (OperationDescription operation in endpoint.Contract.Operations)
            {
                operation.TaskMethod = null;
            }
            host.Open();
            using FriendshipClient client = new FriendshipClient(
                NullLogger<FriendshipClient>.Instance,
                context => new Proxy.FriendshipServiceClient(
                    context, CreateBinding(), new EndpointAddress(address)));
            client.LoadFriends("test-session").GetAwaiter().GetResult();
            Assert.IsFalse(client.ReadFriends()[0].IsOnline);
            Assert.IsTrue(Guid.TryParse(service.LastCorrelationId, out _));
            TestAssert.IsNotNull(service.Callback).OnFriendChanged(2, Proxy.FriendChange.Connected);
            Assert.IsTrue(SpinWait.SpinUntil(
                () => client.ReadFriends()[0].IsOnline, TimeSpan.FromSeconds(5)));
            service.Callback!.OnFriendChanged(2, Proxy.FriendChange.Disconnected);
            Assert.IsTrue(SpinWait.SpinUntil(
                () => !client.ReadFriends()[0].IsOnline, TimeSpan.FromSeconds(5)));
            service.Callback.OnFriendChanged(2, Proxy.FriendChange.Removed);
            Assert.IsTrue(SpinWait.SpinUntil(
                () => client.ReadFriends().Length == 0, TimeSpan.FromSeconds(5)));
            service.RejectSession = true;
            FriendshipStatus rejected = client.LoadFriends("test-session").GetAwaiter().GetResult();
            Assert.AreEqual(FriendshipStatus.InvalidSession, rejected);
            Assert.IsFalse(client.IsConnected);
            service.RejectSession = false;
            client.LoadFriends("test-session").GetAwaiter().GetResult();
            Assert.HasCount(1, client.ReadFriends());
            client.Close();
            Assert.IsFalse(client.IsConnected);
            Assert.IsEmpty(client.ReadFriends());
            host.Close();
        }
        finally
        {
            host.Abort();
        }
    }

    [TestMethod]
    public void Keepalive_CloseWhileRefreshPending_DoesNotReopenChannel()
    {
        string address = "net.pipe://localhost/ReversiFriendshipTests/"
            + Guid.NewGuid().ToString("N");
        FriendshipStubService service = new FriendshipStubService();
        ServiceHost host = new ServiceHost(service, new Uri(address));
        try
        {
            ServiceEndpoint endpoint = host.AddServiceEndpoint(
                typeof(Proxy.IFriendshipService), CreateBinding(), "");
            foreach (OperationDescription operation in endpoint.Contract.Operations)
            {
                operation.TaskMethod = null;
            }
            host.Open();
            using FriendshipClient client = new FriendshipClient(
                NullLogger<FriendshipClient>.Instance,
                context => new Proxy.FriendshipServiceClient(
                    context, CreateBinding(), new EndpointAddress(address)));
            client.LoadFriends("test-session").GetAwaiter().GetResult();
            Assert.IsTrue(client.IsConnected);
            Assert.HasCount(1, client.ReadFriends());

            using ManualResetEventSlim started = new ManualResetEventSlim();
            using ManualResetEventSlim release = new ManualResetEventSlim();
            service.RequestStarted = started;
            service.ContinueRequest = release;
            Task refresh = client.LoadFriends("test-session");
            Assert.IsTrue(started.Wait(TimeSpan.FromSeconds(5), TestContext.CancellationToken));
            Task close = Task.Run(() => client.Close(), TestContext.CancellationToken);
            Assert.IsFalse(close.Wait(TimeSpan.FromMilliseconds(100)));
            release.Set();
            Task.WhenAll(refresh, close).GetAwaiter().GetResult();
            Assert.IsFalse(client.IsConnected);
            Assert.IsEmpty(client.ReadFriends());
            host.Close();
        }
        finally
        {
            host.Abort();
        }
    }

    [TestMethod]
    public void LoadFriends_ChannelClosed_ReSubscribesSilentlyWithoutReconnectingState()
    {
        string address = "net.pipe://localhost/ReversiFriendshipTests/"
            + Guid.NewGuid().ToString("N");
        FriendshipStubService service = new FriendshipStubService();
        ServiceHost host = new ServiceHost(service, new Uri(address));
        try
        {
            ServiceEndpoint endpoint = host.AddServiceEndpoint(
                typeof(Proxy.IFriendshipService), CreateBinding(), "");
            foreach (OperationDescription operation in endpoint.Contract.Operations)
            {
                operation.TaskMethod = null;
            }
            host.Open();
            Proxy.FriendshipServiceClient? latestClient = null;
            using FriendshipClient client = new FriendshipClient(
                NullLogger<FriendshipClient>.Instance,
                context =>
                {
                    latestClient = new Proxy.FriendshipServiceClient(
                        context, CreateBinding(), new EndpointAddress(address));
                    return latestClient;
                });
            System.Collections.Generic.List<ChannelConnectionState> states =
                new System.Collections.Generic.List<ChannelConnectionState>();
            client.ConnectionStateChanged += states.Add;
            client.LoadFriends("test-session").GetAwaiter().GetResult();
            int initialRequests = service.RequestCount;

            latestClient!.Close();
            bool reconnected = SpinWait.SpinUntil(
                () => service.RequestCount > initialRequests,
                TimeSpan.FromSeconds(5));

            Assert.IsTrue(reconnected);
            Assert.DoesNotContain(ChannelConnectionState.Reconnecting, states);
            Assert.IsTrue(client.IsConnected);
            host.Close();
        }
        finally
        {
            host.Abort();
        }
    }

    private static NetNamedPipeBinding CreateBinding()
    {
        return new NetNamedPipeBinding(NetNamedPipeSecurityMode.None)
        {
            OpenTimeout = TimeSpan.FromSeconds(5),
            SendTimeout = TimeSpan.FromSeconds(5),
            CloseTimeout = TimeSpan.FromSeconds(5)
        };
    }
}
