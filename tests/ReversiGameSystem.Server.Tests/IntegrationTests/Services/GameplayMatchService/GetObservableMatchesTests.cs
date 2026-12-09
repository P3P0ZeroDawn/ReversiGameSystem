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
    private static GameplayTestContext s_context = null!;
    private static ServiceHost s_host = null!;
    private static ServiceHost s_catalogHost = null!;
    private static Uri s_address = null!;
    private static Uri s_catalogAddress = null!;
    private static MatchCallbackSubscriptions<IGameplayMatchServiceCallback> s_subscriptions =
        null!;
    private static MatchCallbackSubscriptions<IMatchCatalogServiceCallback>
        s_catalogSubscriptions = null!;

    [ClassInitialize]
    public static void Initialize(TestContext testContext)
    {
        s_context = new GameplayTestContext();
        s_context.ApplicationService.TrackStartedMatch(s_context.CreateMatch(40));
        s_subscriptions = new MatchCallbackSubscriptions<IGameplayMatchServiceCallback>(
            (_, _) => true, NullLogger.Instance);
        s_catalogSubscriptions = new MatchCallbackSubscriptions<IMatchCatalogServiceCallback>(
            (_, _) => true, NullLogger.Instance);
        ReversiGameSystem.Server.ServiceApi.GameplayMatchService service =
            new ReversiGameSystem.Server.ServiceApi.GameplayMatchService(
                s_context.ApplicationService,
                new GameplayMatchPresence(
                    s_context.Clock,
                    s_context.ApplicationService,
                    NullLogger<GameplayMatchPresence>.Instance),
                s_subscriptions,
                NullLogger<ReversiGameSystem.Server.ServiceApi.GameplayMatchService>.Instance);
        ReversiGameSystem.Server.Application.Matches.MatchApplicationService lobbyApp =
            new ReversiGameSystem.Server.Application.Matches.MatchApplicationService(
                s_context.Sessions,
                new ReversiGameSystem.Server.Tests.TestDoubles.MatchRepositoryStub(),
                s_context.Clock,
                NullLogger<ReversiGameSystem.Server.Application.Matches.MatchApplicationService>
                    .Instance);
        MatchCatalogService catalogService = new MatchCatalogService(
            lobbyApp,
            s_context.ApplicationService,
            s_catalogSubscriptions);
        string pipeRoot = "net.pipe://localhost/ReversiSpectatorTests/"
            + Guid.NewGuid().ToString("N");
        s_address = new Uri(pipeRoot + "/Gameplay");
        s_catalogAddress = new Uri(pipeRoot + "/Catalog");
        s_host = new ServiceHost(service);
        s_host.Description.Behaviors.Add(
            new ServiceErrorBehavior(NullLogger<ServiceErrorBehavior>.Instance));
        s_host.AddServiceEndpoint(typeof(IGameplayMatchService),
            new NetNamedPipeBinding(NetNamedPipeSecurityMode.None), s_address);
        s_host.Open();
        s_catalogHost = new ServiceHost(catalogService);
        s_catalogHost.Description.Behaviors.Add(
            new ServiceErrorBehavior(NullLogger<ServiceErrorBehavior>.Instance));
        s_catalogHost.AddServiceEndpoint(typeof(IMatchCatalogService),
            new NetNamedPipeBinding(NetNamedPipeSecurityMode.None), s_catalogAddress);
        s_catalogHost.Open();
    }

    [ClassCleanup]
    public static void Cleanup()
    {
        s_subscriptions.Dispose();
        s_catalogSubscriptions.Dispose();
        CloseHost(s_host);
        CloseHost(s_catalogHost);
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
                channel.GetObservableMatches(s_context.Spectator.SessionToken);

            Assert.IsNull(matches[0].AssignedSeatNumber);
        });
    }

    [TestMethod]
    public void GetObservableMatches_Participant_SerializesActualSeat()
    {
        VerifyCatalogChannel((channel, _) =>
        {
            MatchInformation[] matches =
                channel.GetObservableMatches(s_context.PlayerTwo.SessionToken);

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
        s_context.Repository.ListUnavailable = true;
        try
        {
            VerifyCatalogChannel((channel, _) =>
            {
                Assert.ThrowsExactly<FaultException<ServiceFault>>(() =>
                    channel.GetObservableMatches(s_context.Spectator.SessionToken));
            });
        }
        finally
        {
            s_context.Repository.ListUnavailable = false;
        }
    }

    [TestMethod]
    public void GetObservableMatches_StorageFailure_KeepsChannelUsable()
    {
        s_context.Repository.ListUnavailable = true;
        try
        {
            VerifyCatalogChannel((channel, communicationChannel) =>
            {
                WcfTestHostHelper.CaptureDeclaredFault<ServiceFault>(() =>
                    channel.GetObservableMatches(s_context.Spectator.SessionToken));
                Assert.AreEqual(CommunicationState.Opened, communicationChannel.State);
            });
        }
        finally
        {
            s_context.Repository.ListUnavailable = false;
        }
    }

    [TestMethod]
    public void ObserveMatch_Spectator_CanReadInformationWithoutSeat()
    {
        VerifyGameplayChannel((channel, _) =>
        {
            channel.ObserveMatch(s_context.Spectator.SessionToken, 55);

            MatchInformation match =
                channel.GetMatchInformation(s_context.Spectator.SessionToken, 55);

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
                channel.OpenMatchChannel(s_context.Spectator.SessionToken, 55));
            Assert.AreEqual(MatchFailure.Unauthorized, actualFault.Detail.Reason);
        });
    }

    [TestMethod]
    public void OpenMatchChannel_Spectator_KeepsChannelUsable()
    {
        VerifyGameplayChannel((channel, communicationChannel) =>
        {
            WcfTestHostHelper.CaptureDeclaredFault<MatchFault>(() =>
                channel.OpenMatchChannel(s_context.Spectator.SessionToken, 55));
            Assert.AreEqual(CommunicationState.Opened, communicationChannel.State);
        });
    }

    private static void VerifyGameplayChannel(
        Action<IGameplayMatchService, ICommunicationObject> verifyChannel)
    {
        DuplexChannelFactory<IGameplayMatchService> factory =
            new DuplexChannelFactory<IGameplayMatchService>(new Callback(),
                new NetNamedPipeBinding(NetNamedPipeSecurityMode.None),
                new EndpointAddress(s_address));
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
                new EndpointAddress(s_catalogAddress));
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
