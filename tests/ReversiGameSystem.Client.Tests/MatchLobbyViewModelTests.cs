using System;
using System.Net;
using System.Net.Sockets;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed partial class MatchLobbyViewModelTests
{
    private const string SessionToken = "lobby-tests";
    private const long MatchId = 71;
    private const int InitialTurnSeconds = 40;
    private const int UpdatedTurnSeconds = 60;
    private const string FailureCorrelationId = "3dcce46e-105a-4bcb-85c0-a5a00610ab17";
    private static readonly DateTime NowUtc =
        new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task CreateMatch_ConfirmedReply_ExposesCreatedLobby()
    {
        using LobbyHost host = new LobbyHost();
        MatchCreationViewModel creation = new MatchCreationViewModel(host.Client, CreateSession());

        MatchStatus status = await creation.CreateMatch(InitialTurnSeconds.ToString());

        Assert.AreEqual(MatchStatus.Success, status);
        Assert.AreEqual(MatchId, creation.ReadCreatedLobby().MatchId);
        Assert.AreEqual(InitialTurnSeconds, creation.ReadCreatedLobby().TurnDurationSeconds);
        Assert.IsFalse(creation.IsBusy);
    }

    [TestMethod]
    [DataRow("9")]
    [DataRow("121")]
    [DataRow("invalid")]
    [DataRow("40.5")]
    [DataRow("forty")]
    [DataRow("-10")]
    [DataRow("")]
    public async Task CreateMatch_InvalidDuration_DoesNotCallServer(string duration)
    {
        using LobbyHost host = new LobbyHost();
        MatchCreationViewModel creation = new MatchCreationViewModel(host.Client, CreateSession());

        MatchStatus status = await creation.CreateMatch(duration);

        Assert.AreEqual(MatchStatus.InvalidTurnDuration, status);
        Assert.AreEqual(0, host.CreationCount);
    }

    [TestMethod]
    public async Task InviteToMatch_RegisteredPlayer_PreservesRecipient()
    {
        const long FriendId = 9;
        using LobbyHost host = new LobbyHost();
        MatchCreationViewModel creation = new MatchCreationViewModel(host.Client, CreateSession());

        MatchStatus status = await creation.InviteToMatch(FriendId, InitialTurnSeconds.ToString());

        Assert.AreEqual(MatchStatus.Success, status);
        Assert.AreEqual(FriendId, host.InvitedAccountId);
        Assert.AreEqual(MatchId, creation.ReadCreatedLobby().MatchId);
    }

    [TestMethod]
    public async Task InviteToMatch_Guest_DoesNotCallServer()
    {
        using LobbyHost host = new LobbyHost();
        ClientSession session = new ClientSession();
        session.StartGuest(new GuestAccountSession(SessionToken, "Guest", NowUtc.AddHours(1)));
        MatchCreationViewModel creation = new MatchCreationViewModel(host.Client, session);

        MatchStatus status = await creation.InviteToMatch(9, InitialTurnSeconds.ToString());

        Assert.AreEqual(MatchStatus.Unauthorized, status);
        Assert.AreEqual(0, host.CreationCount);
    }

    [TestMethod]
    public async Task CreateMatch_SessionChangesBeforeReply_DiscardsLobby()
    {
        using LobbyHost host = new LobbyHost();
        ClientSession session = CreateSession();
        host.BeforeCreation = session.Clear;
        MatchCreationViewModel creation = new MatchCreationViewModel(host.Client, session);

        MatchStatus status = await creation.CreateMatch(InitialTurnSeconds.ToString());

        Assert.AreEqual(MatchStatus.InvalidSession, status);
        Assert.ThrowsExactly<InvalidOperationException>(() => creation.ReadCreatedLobby());
        Assert.IsFalse(creation.IsBusy);
    }

    [TestMethod]
    public async Task CreateMatch_ViewDeactivatedBeforeReply_DiscardsLobby()
    {
        using LobbyHost host = new LobbyHost();
        MatchCreationViewModel creation = new MatchCreationViewModel(host.Client, CreateSession());
        host.BeforeCreation = creation.StopPreparingLobby;

        MatchStatus status = await creation.CreateMatch(InitialTurnSeconds.ToString());

        Assert.AreEqual(MatchStatus.InvalidSession, status);
        Assert.ThrowsExactly<InvalidOperationException>(() => creation.ReadCreatedLobby());
        Assert.IsFalse(creation.IsBusy);
    }

    [TestMethod]
    public async Task CreateMatch_RequestInProgress_RejectsDuplicateSubmission()
    {
        using LobbyHost host = new LobbyHost();
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        MatchCreationViewModel creation = new MatchCreationViewModel(host.Client, CreateSession());
        host.BeforeCreation = WaitForRelease;
        Task<MatchStatus> first = creation.CreateMatch(InitialTurnSeconds.ToString());
        try
        {
            Assert.IsTrue(entered.Wait(TimeSpan.FromSeconds(5), TestContext.CancellationToken));
            MatchStatus second = await creation.CreateMatch(InitialTurnSeconds.ToString());

            Assert.AreEqual(MatchStatus.SubmissionInProgress, second);
            Assert.AreEqual(1, host.CreationCount);
        }
        finally
        {
            release.Set();
            await first;
        }

        void WaitForRelease()
        {
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(5), TestContext.CancellationToken);
        }
    }

    [TestMethod]
    public async Task CreateMatch_TechnicalFault_PropagatesAndRestoresBusyState()
    {
        using LobbyHost host = new LobbyHost();
        host.FailCreation = true;
        MatchCreationViewModel creation = new MatchCreationViewModel(host.Client, CreateSession());

        await Assert.ThrowsExactlyAsync<FaultException<Proxy.ServiceFault>>(
            () => creation.CreateMatch(InitialTurnSeconds.ToString()));

        Assert.IsFalse(creation.IsBusy);
        Assert.ThrowsExactly<InvalidOperationException>(() => creation.ReadCreatedLobby());
    }

    [TestMethod]
    public async Task ChangeTurnDuration_ConfirmedReply_UpdatesLobby()
    {
        using LobbyHost host = new LobbyHost();
        using GameplayClient gameplay = MatchClientsTests.CreateGameplay(SessionToken);
        MatchLobbyViewModel lobby = CreateLobby(host, gameplay);
        lobby.StartMonitoringLobby();
        try
        {
            MatchStatus status = await lobby.ChangeTurnDuration(UpdatedTurnSeconds);

            Assert.AreEqual(MatchStatus.Success, status);
            Assert.AreEqual(UpdatedTurnSeconds, lobby.Lobby.TurnDurationSeconds);
            Assert.IsFalse(lobby.IsBusy);
        }
        finally
        {
            lobby.StopMonitoringLobby();
        }
    }

    [TestMethod]
    public async Task CancelMatch_ConfirmedReply_RequestsMenuNavigation()
    {
        using LobbyHost host = new LobbyHost();
        using GameplayClient gameplay = MatchClientsTests.CreateGameplay(SessionToken);
        MatchLobbyViewModel lobby = CreateLobby(host, gameplay);
        lobby.StartMonitoringLobby();
        try
        {
            MatchStatus status = await lobby.CancelMatch();

            Assert.AreEqual(MatchStatus.Success, status);
            Assert.IsTrue(lobby.ShouldReturnToMenu);
            Assert.AreEqual(MatchId, host.CancelledMatchId);
        }
        finally
        {
            lobby.StopMonitoringLobby();
        }
    }

    [TestMethod]
    public void CancelledMatchState_ActiveView_RequestsMenuNavigation()
    {
        using LobbyHost host = new LobbyHost();
        using GameplayClient gameplay = MatchClientsTests.CreateGameplay(SessionToken);
        MatchLobbyViewModel lobby = CreateLobby(host, gameplay);
        int closures = 0;
        lobby.LobbyClosed += () => closures++;
        lobby.StartMonitoringLobby();

        gameplay.OnMatchStateChanged(new Proxy.MatchStateSnapshot
        {
            MatchId = MatchId,
            MatchStateVersion = 2,
            State = Proxy.MatchState.Cancelled,
            Board = Array.Empty<Proxy.BoardCellState>()
        });

        Assert.IsTrue(lobby.ShouldReturnToMenu);
        Assert.AreEqual(1, closures);
    }

    [TestMethod]
    public void Callbacks_OtherMatchesAndInactiveView_DoNotRequestNavigation()
    {
        using LobbyHost host = new LobbyHost();
        using GameplayClient gameplay = MatchClientsTests.CreateGameplay(SessionToken);
        MatchLobbyViewModel lobby = CreateLobby(host, gameplay);
        int starts = 0;
        int closures = 0;
        lobby.MatchStarted += () => starts++;
        lobby.LobbyClosed += () => closures++;
        lobby.StartMonitoringLobby();

        host.Client.OnMatchStarted(CreateState(MatchId + 1));
        host.Client.OnLobbyClosed(MatchId + 1);
        Assert.AreEqual(0, starts);
        Assert.AreEqual(0, closures);
        host.Client.OnMatchStarted(CreateState(MatchId));
        Assert.AreEqual(1, starts);
        host.Client.OnLobbyClosed(MatchId);
        Assert.AreEqual(1, closures);
        lobby.StopMonitoringLobby();
        host.Client.OnMatchStarted(CreateState(MatchId));
        host.Client.OnLobbyClosed(MatchId);
        Assert.AreEqual(1, starts);
        Assert.AreEqual(1, closures);
    }

    [TestMethod]
    public async Task StartSystemMatch_ConfirmedSnapshot_RequestsGameNavigation()
    {
        using LobbyHost host = new LobbyHost();
        using GameplayClient gameplay = MatchClientsTests.CreateGameplay(SessionToken);
        MatchLobbyViewModel lobby = CreateLobby(host, gameplay);
        int starts = 0;
        lobby.MatchStarted += () => starts++;
        lobby.StartMonitoringLobby();
        try
        {
            MatchStatus status = await lobby.StartSystemMatch();

            Assert.AreEqual(MatchStatus.Success, status);
            Assert.AreEqual(1, starts);
        }
        finally
        {
            lobby.StopMonitoringLobby();
        }
    }

    [TestMethod]
    public async Task RestoreLobbySubscription_InProgressMatch_RaisesMatchStarted()
    {
        using LobbyHost host = new LobbyHost();
        host.LobbyState = Proxy.MatchState.InProgress;
        using GameplayClient gameplay = MatchClientsTests.CreateGameplay(SessionToken);
        await host.Client.CreateMatch(InitialTurnSeconds, TestContext.CancellationToken);
        MatchLobbyViewModel lobby = new MatchLobbyViewModel(
            host.Client,
            gameplay,
            CreateSession(),
            host.Client.ReadCurrentLobby());
        using ManualResetEventSlim started = new ManualResetEventSlim();
        lobby.MatchStarted += started.Set;
        lobby.StartMonitoringLobby();
        try
        {
            host.Client.NotifyNetworkLost();
            host.Client.NotifyNetworkRecovered();

            Assert.IsTrue(started.Wait(TimeSpan.FromSeconds(5), TestContext.CancellationToken));
        }
        finally
        {
            lobby.StopMonitoringLobby();
        }
    }

    [TestMethod]
    public async Task RestoreLobbySubscription_CancelledMatch_RaisesLobbyClosed()
    {
        using LobbyHost host = new LobbyHost();
        host.LobbyState = Proxy.MatchState.Cancelled;
        using GameplayClient gameplay = MatchClientsTests.CreateGameplay(SessionToken);
        await host.Client.CreateMatch(InitialTurnSeconds, TestContext.CancellationToken);
        MatchLobbyViewModel lobby = new MatchLobbyViewModel(
            host.Client,
            gameplay,
            CreateSession(),
            host.Client.ReadCurrentLobby());
        using ManualResetEventSlim closed = new ManualResetEventSlim();
        lobby.LobbyClosed += closed.Set;
        lobby.StartMonitoringLobby();
        try
        {
            host.Client.NotifyNetworkLost();
            host.Client.NotifyNetworkRecovered();

            Assert.IsTrue(closed.Wait(TimeSpan.FromSeconds(5), TestContext.CancellationToken));
        }
        finally
        {
            lobby.StopMonitoringLobby();
        }
    }

    private static ClientSession CreateSession()
    {
        ClientSession session = new ClientSession();
        session.StartAuthenticated(new AuthenticatedAccountSession(SessionToken, 7,
            "Player", "player@example.test", "en-US", NowUtc.AddHours(1)));
        return session;
    }

    private static MatchLobbyViewModel CreateLobby(LobbyHost host, GameplayClient gameplay)
    {
        return new MatchLobbyViewModel(host.Client, gameplay, CreateSession(),
            new LobbySnapshot(MatchId, "LOBBY", InitialTurnSeconds));
    }

    private static Proxy.MatchStateSnapshot CreateState(long matchId)
    {
        return new Proxy.MatchStateSnapshot
        {
            MatchId = matchId,
            State = Proxy.MatchState.InProgress,
            Board = Array.Empty<Proxy.BoardCellState>()
        };
    }

    [ServiceContract(Name = "IMatchLobbyService", Namespace = "urn:reversi:services:v1",
        CallbackContract = typeof(Proxy.IMatchLobbyServiceCallback))]
    public interface ILobbyTestService
    {
        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public void OpenLobbyChannel(string sessionToken, long matchId);
        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.LobbySnapshot CreateMatch(string sessionToken,
            Proxy.MatchConfiguration configuration);
        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.LobbySnapshot InviteToMatch(string sessionToken, long friendAccountId,
            Proxy.MatchConfiguration configuration);
        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = "urn:reversi:contracts:v1")]
        public Proxy.LobbySnapshot JoinMatch(string sessionToken, string matchCode);
        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.LobbySnapshot ChangeTurnDuration(string sessionToken, long matchId,
            int turnDurationSeconds);
        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.MatchStateSnapshot StartSystemMatch(string sessionToken, long matchId);
        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public void CancelMatch(string sessionToken, long matchId);
        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.LobbySnapshot? GetLobbyState(string sessionToken, long matchId);
    }

    [ServiceContract(Name = "IMatchCatalogService", Namespace = "urn:reversi:services:v1",
        CallbackContract = typeof(Proxy.IMatchCatalogServiceCallback))]
    public interface ICatalogTestService
    {
        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public void OpenCatalogChannel(string sessionToken);
        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public void CloseCatalogChannel(string sessionToken);
        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = "urn:reversi:contracts:v1")]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.AvailableMatch[] GetAvailableMatches(string sessionToken);
        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.MatchInformation[] GetObservableMatches(string sessionToken);
    }

    [ServiceBehavior(InstanceContextMode = InstanceContextMode.Single,
        ConcurrencyMode = ConcurrencyMode.Multiple, UseSynchronizationContext = false)]
    internal sealed class LobbyHost : ILobbyTestService, ICatalogTestService, IDisposable
    {
        private readonly ServiceHost _host;
        internal MatchLobbyClient Client { get; }
        internal MatchCatalogClient Catalog { get; }
        internal int CreationCount { get; private set; }
        internal long InvitedAccountId { get; private set; }
        internal string? InvitationEmailCorrelationId { get; private set; }
        internal long CancelledMatchId { get; private set; }
        internal Action? BeforeCreation { get; set; }
        internal bool FailCreation { get; set; }
        internal bool FailSettingsChange { get; set; }
        internal bool FailCancellation { get; set; }
        internal bool FailSystemMatch { get; set; }
        internal int RestoredTurnSeconds { get; set; } = UpdatedTurnSeconds;
        internal int ListCalls { get; private set; }
        internal int JoinCalls { get; private set; }
        internal string JoinedCode { get; private set; } = string.Empty;
        internal Action? BeforeListReply { get; set; }
        internal Action? BeforeJoinReply { get; set; }
        internal bool RejectJoining { get; set; }
        internal bool FailListing { get; set; }
        internal bool EmptyListing { get; set; }
        internal long? CreatorAccountId { get; set; }
        internal Proxy.MatchState LobbyState { get; set; } = Proxy.MatchState.Waiting;

        internal LobbyHost()
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            string endpoint = "net.tcp://localhost:" + port + "/LobbyViewModelTests";
            string catalogEndpoint = "net.tcp://localhost:" + port + "/CatalogViewModelTests";
            _host = new ServiceHost(this);
            _host.AddServiceEndpoint(typeof(ILobbyTestService),
                new NetTcpBinding(SecurityMode.None), endpoint);
            _host.AddServiceEndpoint(typeof(ICatalogTestService),
                new NetTcpBinding(SecurityMode.None), catalogEndpoint);
            _host.Open();
            Client = new MatchLobbyClient(SessionToken, endpoint,
                NullLogger<MatchLobbyClient>.Instance);
            Catalog = new MatchCatalogClient(SessionToken, catalogEndpoint,
                NullLogger<MatchCatalogClient>.Instance);
        }

        public void OpenLobbyChannel(string sessionToken, long matchId)
        {
        }

        public void OpenCatalogChannel(string sessionToken)
        {
        }

        public void CloseCatalogChannel(string sessionToken)
        {
        }

        public Proxy.MatchInformation[] GetObservableMatches(string sessionToken)
        {
            return Array.Empty<Proxy.MatchInformation>();
        }

        public Proxy.LobbySnapshot CreateMatch(string sessionToken,
            Proxy.MatchConfiguration configuration)
        {
            CreationCount++;
            if (FailCreation)
            {
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
            }
            BeforeCreation?.Invoke();
            return CreateSnapshot(configuration.TurnDurationSeconds);
        }

        public Proxy.LobbySnapshot InviteToMatch(string sessionToken,
            long friendAccountId, Proxy.MatchConfiguration configuration)
        {
            InvitedAccountId = friendAccountId;
            InvitationEmailCorrelationId = OperationContext.Current.IncomingMessageHeaders
                .GetHeader<string>("CorrelationId", "urn:reversi:diagnostics:v1");
            return CreateMatch(sessionToken, configuration);
        }

        public Proxy.LobbySnapshot ChangeTurnDuration(string sessionToken,
            long matchId, int turnDurationSeconds)
        {
            if (FailSettingsChange)
            {
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault
                {
                    CorrelationId = FailureCorrelationId
                });
            }
            return CreateSnapshot(turnDurationSeconds);
        }

        public Proxy.MatchStateSnapshot StartSystemMatch(string sessionToken, long matchId)
        {
            if (FailSystemMatch)
            {
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault
                {
                    CorrelationId = FailureCorrelationId
                });
            }
            return CreateState(matchId);
        }

        public void CancelMatch(string sessionToken, long matchId)
        {
            if (FailCancellation)
            {
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault
                {
                    CorrelationId = FailureCorrelationId
                });
            }
            CancelledMatchId = matchId;
        }

        public Proxy.LobbySnapshot? GetLobbyState(string sessionToken, long matchId)
        {
            return new Proxy.LobbySnapshot
            {
                MatchId = matchId,
                MatchCode = "ABC123",
                State = LobbyState,
                Configuration = new Proxy.MatchConfiguration
                {
                    TurnDurationSeconds = RestoredTurnSeconds,
                    OpponentKind = Proxy.OpponentKind.Human
                }
            };
        }

        public Proxy.AvailableMatch[] GetAvailableMatches(string sessionToken)
        {
            ListCalls++;
            if (FailListing)
            {
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
            }
            BeforeListReply?.Invoke();
            if (EmptyListing)
            {
                return Array.Empty<Proxy.AvailableMatch>();
            }
            return new[]
            {
                new Proxy.AvailableMatch
                {
                    MatchCode = "AN4B2C", CreatorDisplayName = "Host",
                    CreatorAccountId = CreatorAccountId,
                    TurnDurationSeconds = InitialTurnSeconds
                }
            };
        }

        public Proxy.LobbySnapshot JoinMatch(string sessionToken, string matchCode)
        {
            JoinCalls++;
            JoinedCode = matchCode;
            BeforeJoinReply?.Invoke();
            if (RejectJoining)
            {
                throw new FaultException<Proxy.MatchFault>(new Proxy.MatchFault
                {
                    Reason = Proxy.MatchFailure.MatchCodeUnavailable
                });
            }
            return CreateSnapshot(InitialTurnSeconds);
        }

        private static Proxy.LobbySnapshot CreateSnapshot(int seconds)
        {
            return new Proxy.LobbySnapshot
            {
                MatchId = MatchId,
                MatchCode = "LOBBY",
                Configuration = new Proxy.MatchConfiguration { TurnDurationSeconds = seconds },
                Participants = Array.Empty<Proxy.MatchParticipantSummary>()
            };
        }

        public void Dispose()
        {
            Catalog.Dispose();
            Client.Dispose();
            _host.Abort();
        }
    }
}
