using System;
using System.ServiceModel;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Contracts.Callbacks;
using ReversiGameSystem.Server.Contracts.Common;
using ReversiGameSystem.Server.Contracts.Faults;
using ReversiGameSystem.Server.Contracts.Matches;
using ReversiGameSystem.Server.Contracts.Services;
using ReversiGameSystem.Server.ServiceApi;
using ReversiGameSystem.Server.Tests.UnitTests.Application;

namespace ReversiGameSystem.Server.Tests.IntegrationTests.Services.GameplayMatchService;

[TestClass]
[TestCategory("Integration")]
public sealed class GetObservableMatchesTests
{
    private static GameplayTestContext _context = null!;
    private static ServiceHost _host = null!;
    private static ServiceHost _catalogHost = null!;
    private static Uri _address = null!;
    private static Uri _catalogAddress = null!;
    private static MatchCallbackSubscriptions<IGameplayMatchServiceCallback> _subscriptions =
        null!;
    private static MatchCallbackSubscriptions<IMatchCatalogServiceCallback>
        _catalogSubscriptions = null!;

    [ClassInitialize]
    public static void Initialize(TestContext testContext)
    {
        _context = new GameplayTestContext();
        _context.ApplicationService.TrackStartedMatch(_context.CreateMatch(40));
        _subscriptions = new MatchCallbackSubscriptions<IGameplayMatchServiceCallback>(
            (_, _) => true, NullLogger.Instance);
        _catalogSubscriptions = new MatchCallbackSubscriptions<IMatchCatalogServiceCallback>(
            (_, _) => true, NullLogger.Instance);
        ReversiGameSystem.Server.ServiceApi.GameplayMatchService service =
            new ReversiGameSystem.Server.ServiceApi.GameplayMatchService(
                _context.ApplicationService,
                new GameplayMatchPresence(
                    _context.Clock,
                    _context.ApplicationService,
                    NullLogger<GameplayMatchPresence>.Instance),
                _subscriptions,
                NullLogger<ReversiGameSystem.Server.ServiceApi.GameplayMatchService>.Instance);
        ReversiGameSystem.Server.Application.Matches.MatchApplicationService lobbyApp =
            new ReversiGameSystem.Server.Application.Matches.MatchApplicationService(
                _context.Sessions,
                new ReversiGameSystem.Server.Tests.TestDoubles.MatchRepositoryStub(),
                _context.Clock,
                NullLogger<ReversiGameSystem.Server.Application.Matches.MatchApplicationService>
                    .Instance);
        MatchCatalogService catalogService = new MatchCatalogService(
            lobbyApp,
            _context.ApplicationService,
            _catalogSubscriptions);
        string pipeRoot = "net.pipe://localhost/ReversiSpectatorTests/"
            + Guid.NewGuid().ToString("N");
        _address = new Uri(pipeRoot + "/Gameplay");
        _catalogAddress = new Uri(pipeRoot + "/Catalog");
        _host = new ServiceHost(service);
        _host.Description.Behaviors.Add(
            new ServiceErrorBehavior(NullLogger<ServiceErrorBehavior>.Instance));
        _host.AddServiceEndpoint(typeof(IGameplayMatchService),
            new NetNamedPipeBinding(NetNamedPipeSecurityMode.None), _address);
        _host.Open();
        _catalogHost = new ServiceHost(catalogService);
        _catalogHost.Description.Behaviors.Add(
            new ServiceErrorBehavior(NullLogger<ServiceErrorBehavior>.Instance));
        _catalogHost.AddServiceEndpoint(typeof(IMatchCatalogService),
            new NetNamedPipeBinding(NetNamedPipeSecurityMode.None), _catalogAddress);
        _catalogHost.Open();
    }

    [ClassCleanup]
    public static void Cleanup()
    {
        _subscriptions.Dispose();
        _catalogSubscriptions.Dispose();
        CloseHost(_host);
        CloseHost(_catalogHost);
    }

    private static void CloseHost(ServiceHost host)
    {
        if (host.State == CommunicationState.Faulted)
        {
            host.Abort();
        }
        else
        {
            host.Close();
        }
    }

    [TestMethod]
    public void GetObservableMatches_Spectator_SerializesNullSeat()
    {
        VerifyCatalogChannel((channel, _) =>
        {
            MatchInformation[] matches =
                channel.GetObservableMatches(_context.Spectator.SessionToken);

            Assert.IsNull(matches[0].AssignedSeatNumber);
        });
    }

    [TestMethod]
    public void GetObservableMatches_Participant_SerializesActualSeat()
    {
        VerifyCatalogChannel((channel, _) =>
        {
            MatchInformation[] matches =
                channel.GetObservableMatches(_context.PlayerTwo.SessionToken);

            Assert.AreEqual<int?>(2, matches[0].AssignedSeatNumber);
        });
    }

    [TestMethod]
    public void GetObservableMatches_InvalidSession_ReturnsSessionFault()
    {
        VerifyCatalogChannel((channel, _) =>
        {
            Assert.ThrowsExactly<FaultException<SessionFault>>(() =>
                channel.GetObservableMatches("invalid"));
        });
    }

    [TestMethod]
    public void GetObservableMatches_InvalidSession_KeepsChannelUsable()
    {
        VerifyCatalogChannel((channel, communicationChannel) =>
        {
            WcfTestHostHelper.CaptureDeclaredFault<SessionFault>(() =>
                channel.GetObservableMatches("invalid"));
            Assert.AreEqual(CommunicationState.Opened, communicationChannel.State);
        });
    }

    [TestMethod]
    public void GetObservableMatches_StorageFailure_ReturnsServiceFault()
    {
        _context.Repository.ListUnavailable = true;
        try
        {
            VerifyCatalogChannel((channel, _) =>
            {
                Assert.ThrowsExactly<FaultException<ServiceFault>>(() =>
                    channel.GetObservableMatches(_context.Spectator.SessionToken));
            });
        }
        finally
        {
            _context.Repository.ListUnavailable = false;
        }
    }

    [TestMethod]
    public void GetObservableMatches_StorageFailure_KeepsChannelUsable()
    {
        _context.Repository.ListUnavailable = true;
        try
        {
            VerifyCatalogChannel((channel, communicationChannel) =>
            {
                WcfTestHostHelper.CaptureDeclaredFault<ServiceFault>(() =>
                    channel.GetObservableMatches(_context.Spectator.SessionToken));
                Assert.AreEqual(CommunicationState.Opened, communicationChannel.State);
            });
        }
        finally
        {
            _context.Repository.ListUnavailable = false;
        }
    }

    [TestMethod]
    public void ObserveMatch_Spectator_CanReadInformationWithoutSeat()
    {
        VerifyGameplayChannel((channel, _) =>
        {
            channel.ObserveMatch(_context.Spectator.SessionToken, 55);

            MatchInformation match =
                channel.GetMatchInformation(_context.Spectator.SessionToken, 55);

            Assert.IsNull(match.AssignedSeatNumber);
        });
    }

    [TestMethod]
    public void OpenMatchChannel_Spectator_ReturnsUnauthorized()
    {
        VerifyGameplayChannel((channel, _) =>
        {
            FaultException<MatchFault> actualFault =
                WcfTestHostHelper.CaptureDeclaredFault<MatchFault>(() =>
                channel.OpenMatchChannel(_context.Spectator.SessionToken, 55));
            Assert.AreEqual(MatchFailure.Unauthorized, actualFault.Detail.Reason);
        });
    }

    [TestMethod]
    public void OpenMatchChannel_Spectator_KeepsChannelUsable()
    {
        VerifyGameplayChannel((channel, communicationChannel) =>
        {
            WcfTestHostHelper.CaptureDeclaredFault<MatchFault>(() =>
                channel.OpenMatchChannel(_context.Spectator.SessionToken, 55));
            Assert.AreEqual(CommunicationState.Opened, communicationChannel.State);
        });
    }

    private static void VerifyGameplayChannel(
        Action<IGameplayMatchService, ICommunicationObject> verifyChannel)
    {
        DuplexChannelFactory<IGameplayMatchService> factory =
            new DuplexChannelFactory<IGameplayMatchService>(new Callback(),
                new NetNamedPipeBinding(NetNamedPipeSecurityMode.None),
                new EndpointAddress(_address));
        IGameplayMatchService channel = factory.CreateChannel();
        if (channel is not ICommunicationObject communicationChannel)
        {
            factory.Abort();
            throw new InvalidOperationException("The gameplay proxy has no channel lifecycle.");
        }
        try
        {
            verifyChannel(channel, communicationChannel);
            communicationChannel.Close();
            factory.Close();
        }
        catch
        {
            communicationChannel.Abort();
            factory.Abort();
            throw;
        }
    }

    private static void VerifyCatalogChannel(
        Action<IMatchCatalogService, ICommunicationObject> verifyChannel)
    {
        DuplexChannelFactory<IMatchCatalogService> factory =
            new DuplexChannelFactory<IMatchCatalogService>(new CatalogCallback(),
                new NetNamedPipeBinding(NetNamedPipeSecurityMode.None),
                new EndpointAddress(_catalogAddress));
        IMatchCatalogService channel = factory.CreateChannel();
        if (channel is not ICommunicationObject communicationChannel)
        {
            factory.Abort();
            throw new InvalidOperationException("The catalog proxy has no channel lifecycle.");
        }
        try
        {
            verifyChannel(channel, communicationChannel);
            communicationChannel.Close();
            factory.Close();
        }
        catch
        {
            communicationChannel.Abort();
            factory.Abort();
            throw;
        }
    }

    private sealed class Callback : IGameplayMatchServiceCallback
    {
        public void OnMatchStateChanged(MatchStateSnapshot state)
        {
        }

        public void OnParticipantConnectionChanged(long matchId, int seatNumber, bool isConnected)
        {
        }
    }

    private sealed class CatalogCallback : IMatchCatalogServiceCallback
    {
        public void OnAvailableMatchesChanged()
        {
        }

        public void OnObservableMatchesChanged()
        {
        }
    }
}
