using System;
using System.Net;
using System.Net.Sockets;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Leaderboards;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Leaderboards;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Profiles;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed partial class LeaderboardViewModelTests
{
    private const int ReopenedLeaderboardEntryLimit = 10;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ReopenLeaderboard_ConfirmedSnapshot_RestoresRowsBeforeQuery()
    {
        using LeaderboardHost host = new LeaderboardHost();
        LeaderboardClient client = host.CreateClient();
        LeaderboardViewModel previous = CreateLeaderboardViewModel(client);
        previous.EnableLeaderboardLoading();
        await previous.LoadLeaderboard(ReopenedLeaderboardEntryLimit);
        long confirmedAccount = previous.Rows[0].Entry.Account.AccountId;
        previous.StopLoadingLeaderboard();

        LeaderboardViewModel reopened = CreateLeaderboardViewModel(client);
        reopened.EnableLeaderboardLoading();

        Assert.AreEqual(confirmedAccount, reopened.Rows[0].Entry.Account.AccountId);
    }

    [TestMethod]
    [DataRow("en-US", "4 wins")]
    [DataRow("es-MX", "4 victorias")]
    public async Task LoadLeaderboard_PublicTransport_FormatsConfirmedRows(
        string culture, string expectedWins)
    {
        string previousCulture = LocalizationManager.Instance.CultureName;
        using LeaderboardHost host = new LeaderboardHost();
        try
        {
            LocalizationManager.Instance.TrySetCulture(culture);
            LeaderboardClient client = host.CreateClient();
            LeaderboardViewModel model = CreateLeaderboardViewModel(client);
            model.EnableLeaderboardLoading();
            LeaderboardStatus status = await model.LoadLeaderboard(10);
            Assert.AreEqual(LeaderboardStatus.Success, status);
            Assert.AreEqual("#1", model.Rows[0].Position);
            Assert.AreEqual("Player", model.Rows[0].Username);
            Assert.AreEqual(expectedWins, model.Rows[0].WinsText);
            Assert.AreEqual(7L, client.ReadLeaderboard()[0].Account.AccountId);
            LeaderboardEntry[] copy = client.ReadLeaderboard();
            copy[0] = new LeaderboardEntry(new PlayerAccount(9, "Other", false), 2, 0);
            Assert.AreEqual(7L, client.ReadLeaderboard()[0].Account.AccountId);
        }
        finally
        {
            LocalizationManager.Instance.TrySetCulture(previousCulture);
        }
    }

    [TestMethod]
    public async Task LoadLeaderboard_DeactivatedDuringTransport_DiscardsRowsAndCanReactivate()
    {
        using LeaderboardHost host = new LeaderboardHost();
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        model.EnableLeaderboardLoading();
        host.Service.BeforeResponse = model.StopLoadingLeaderboard;
        LeaderboardStatus discarded = await model.LoadLeaderboard(10);
        Assert.AreEqual(LeaderboardStatus.Inactive, discarded);
        Assert.IsEmpty(model.Rows);
        Assert.IsFalse(model.IsLoaded);
        Assert.IsFalse(model.IsBusy);
        host.Service.BeforeResponse = null;
        model.EnableLeaderboardLoading();
        Assert.AreEqual(LeaderboardStatus.Success, await model.LoadLeaderboard(10));
        Assert.HasCount(1, model.Rows);
    }

    [TestMethod]
    public async Task LoadLeaderboard_TechnicalFault_PropagatesAndResetsBusy()
    {
        using LeaderboardHost host = new LeaderboardHost();
        host.Service.TechnicalFailure = true;
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        model.EnableLeaderboardLoading();
        await Assert.ThrowsExactlyAsync<FaultException<Proxy.ServiceFault>>(
            () => model.LoadLeaderboard(10));
        Assert.IsFalse(model.IsBusy);
        Assert.IsFalse(model.IsLoaded);
    }

    [TestMethod]
    public async Task LoadLeaderboard_EmptyTransportSnapshot_MarksLoaded()
    {
        using LeaderboardHost host = new LeaderboardHost();
        host.Service.Entries = Array.Empty<Proxy.LeaderboardEntry>();
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        model.EnableLeaderboardLoading();
        Assert.AreEqual(LeaderboardStatus.Success, await model.LoadLeaderboard(10));
        Assert.IsTrue(model.IsLoaded);
        Assert.IsEmpty(model.Rows);
    }

    [TestMethod]
    public async Task LoadLeaderboard_SecondCallWhileTransportPending_ReturnsBusy()
    {
        using LeaderboardHost host = new LeaderboardHost();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        TaskCompletionSource<bool> entered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        host.Service.BeforeResponse = WaitForResponseRelease;
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        model.EnableLeaderboardLoading();
        Task<LeaderboardStatus> pending = model.LoadLeaderboard(10);
        try
        {
            await entered.Task;
            Assert.AreEqual(LeaderboardStatus.Busy, await model.LoadLeaderboard(10));
            Assert.AreEqual(1, host.Service.Reads);
        }
        finally
        {
            release.Set();
            await pending;
        }

        void WaitForResponseRelease()
        {
            entered.SetResult(true);
            if (!release.Wait(TimeSpan.FromSeconds(10), TestContext.CancellationToken))
            {
                throw new TimeoutException("The leaderboard test response was not released.");
            }
        }
    }

    [TestMethod]
    public async Task LoadLeaderboard_Inactive_DoesNotSendRequest()
    {
        using LeaderboardHost host = new LeaderboardHost();
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        Assert.AreEqual(LeaderboardStatus.Inactive, await model.LoadLeaderboard(10));
        Assert.AreEqual(0, host.Service.Reads);
    }

    [TestMethod]
    public async Task LoadLeaderboard_RejectedLimit_PreservesConfirmedSnapshot()
    {
        using LeaderboardHost host = new LeaderboardHost();
        LeaderboardClient client = host.CreateClient();
        await client.LoadLeaderboard(10);
        LeaderboardStatus status = await client.LoadLeaderboard(0);
        Assert.AreEqual(LeaderboardStatus.InvalidMaximumEntries, status);
        Assert.AreEqual(7L, client.ReadLeaderboard()[0].Account.AccountId);
    }

    [ServiceContract(Name = "ILeaderboardService", Namespace = "urn:reversi:services:v1")]
    public interface ILeaderboardTestService
    {
        [OperationContract(Action = "urn:reversi:services:v1/ILeaderboardService/GetLeaderboard",
            ReplyAction = "urn:reversi:services:v1/ILeaderboardService/GetLeaderboardResponse")]
        [FaultContract(typeof(Proxy.LeaderboardFault),
            Action =
                "urn:reversi:services:v1/ILeaderboardService/GetLeaderboardLeaderboardFaultFault",
            Name = "LeaderboardFault", Namespace = "urn:reversi:contracts:v1")]
        [FaultContract(typeof(Proxy.ServiceFault),
            Action = "urn:reversi:services:v1/ILeaderboardService/GetLeaderboardServiceFaultFault",
            Name = "ServiceFault", Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.LeaderboardResult GetLeaderboard(int maximumEntries);
    }

    [ServiceBehavior(InstanceContextMode = InstanceContextMode.Single,
        ConcurrencyMode = ConcurrencyMode.Multiple, UseSynchronizationContext = false)]
    public sealed class LeaderboardServiceStub :
        ILeaderboardTestService, ILeaderboardImageTestService
    {
        internal Action? BeforeResponse { get; set; }
        internal bool TechnicalFailure { get; set; }
        internal bool HasExcludedMatches { get; set; }
        internal int Reads { get; private set; }
        internal Proxy.LeaderboardEntry[] Entries { get; set; } = new[]
        {
            new Proxy.LeaderboardEntry
            {
                Account = new Proxy.AccountReference { AccountId = 7, Username = "Player" },
                Position = 1, Wins = 4
            }
        };

        internal int ImageReads { get; private set; }
        internal Action? BeforeImageResponse { get; set; }
        internal Proxy.ProfileFailure? ImageFailure { get; set; }
        internal bool FailImageTechnically { get; set; }

        public Proxy.ImageContent GetProfileImage(string sessionToken, long? targetAccountId)
        {
            ImageReads++;
            BeforeImageResponse?.Invoke();
            if (FailImageTechnically)
            {
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
            }
            if (ImageFailure.HasValue)
            {
                throw new FaultException<Proxy.ProfileFault>(new Proxy.ProfileFault
                {
                    Reason = ImageFailure.Value
                });
            }
            return new Proxy.ImageContent
            {
                Content = CreatePlayerPicture(),
                MediaType = "image/png"
            };
        }

        public Proxy.LeaderboardResult GetLeaderboard(int maximumEntries)
        {
            Reads++;
            if (TechnicalFailure)
            {
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
            }
            if (maximumEntries < 1)
            {
                throw new FaultException<Proxy.LeaderboardFault>(new Proxy.LeaderboardFault
                {
                    Reason = Proxy.LeaderboardFailure.InvalidMaximumEntries
                });
            }
            BeforeResponse?.Invoke();
            return new Proxy.LeaderboardResult
            {
                Entries = Entries,
                HasExcludedMatches = HasExcludedMatches
            };
        }
    }

    internal sealed class LeaderboardHost : IDisposable
    {
        private readonly ServiceHost _host;
        private readonly string _address;
        internal LeaderboardServiceStub Service { get; } = new LeaderboardServiceStub();

        internal LeaderboardHost()
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            _address = "net.tcp://127.0.0.1:" + port + "/leaderboard-tests";
            _host = new ServiceHost(Service, new Uri(_address));
            _host.AddServiceEndpoint(typeof(ILeaderboardTestService),
                new NetTcpBinding(SecurityMode.None), string.Empty);
            _host.AddServiceEndpoint(typeof(ILeaderboardImageTestService),
                new NetTcpBinding(SecurityMode.None), "profiles");
            _host.Open();
        }

        internal LeaderboardClient CreateClient()
        {
            return new LeaderboardClient(NullLogger<LeaderboardClient>.Instance,
                () => new Proxy.LeaderboardServiceClient(new NetTcpBinding(SecurityMode.None),
                    new EndpointAddress(_address)));
        }

        internal PlayerProfileClient CreateProfiles()
        {
            return new PlayerProfileClient(PictureSessionToken,
                NullLogger<PlayerProfileClient>.Instance,
                () => new Proxy.PlayerProfileServiceClient(new NetTcpBinding(SecurityMode.None),
                    new EndpointAddress(_address + "/profiles")));
        }

        public void Dispose()
        {
            _host.Abort();
        }
    }
}
