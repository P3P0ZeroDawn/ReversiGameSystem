using System;
using System.Net;
using System.Net.Sockets;
using System.ServiceModel;
using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Features.Gameplay;
using ReversiGameSystem.Matches;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class GameViewModelRecoveryIntegrationTests
{
    private const long MatchId = 19;
    private const long StateVersion = 1;
    private const string ServerCorrelation = "recovery-server-reference";
    private static readonly TimeSpan FailureNotificationTimeout = TimeSpan.FromSeconds(5);

    [TestMethod]
    public void RecoverMatchConnection_UnexpectedServiceFault_ReportsOriginalFaultType()
    {
        GameplayRecoveryScenario scenario = new GameplayRecoveryScenario();

        Exception actualFailure = scenario.DisconnectAndRejectReconnection();

        Assert.IsInstanceOfType<FaultException<Proxy.ServiceFault>>(actualFailure);
    }

    [TestMethod]
    public void RecoverMatchConnection_UnexpectedServiceFault_PreservesServerCorrelation()
    {
        GameplayRecoveryScenario scenario = new GameplayRecoveryScenario();
        string expectedCorrelation = ServerCorrelation;

        FaultException<Proxy.ServiceFault> actualFailure =
            (FaultException<Proxy.ServiceFault>)scenario.DisconnectAndRejectReconnection();
        string actualCorrelation = actualFailure.Detail.CorrelationId;

        Assert.AreEqual(expectedCorrelation, actualCorrelation);
    }

    [TestMethod]
    public void RecoverMatchConnection_UnexpectedServiceFault_DoesNotReportConnectionTimeout()
    {
        GameplayRecoveryScenario scenario = new GameplayRecoveryScenario();

        scenario.DisconnectAndRejectReconnection();
        bool actualRecoveryFailed = scenario.RecoveryFailed;

        Assert.IsFalse(actualRecoveryFailed);
    }

    [TestMethod]
    public void RecoverMatchConnection_UnexpectedServiceFault_ClearsReconnectionIndicator()
    {
        GameplayRecoveryScenario scenario = new GameplayRecoveryScenario();

        scenario.DisconnectAndRejectReconnection();
        bool actualIsRecovering = scenario.IsRecovering;

        Assert.IsFalse(actualIsRecovering);
    }

    private sealed class GameplayRecoveryScenario
    {
        private const string SessionToken = "test-session";
        private const string EndpointPath = "/RecoveryFailureTest";
        private const string UnusedChatEndpoint = "unused";

        internal bool RecoveryFailed { get; private set; }

        internal bool IsRecovering { get; private set; }

        internal Exception DisconnectAndRejectReconnection()
        {
            using ManualResetEventSlim failureReported = new ManualResetEventSlim();
            RecoveryServiceStub gameplayService = new RecoveryServiceStub();
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            int port;
            try
            {
                listener.Start();
                port = ((IPEndPoint)listener.LocalEndpoint).Port;
            }
            finally
            {
                listener.Stop();
            }
            string address = "net.tcp://localhost:" + port + EndpointPath;
            ServiceHost serviceHost = new ServiceHost(gameplayService);
            try
            {
                serviceHost.AddServiceEndpoint(typeof(IRecoveryTestService),
                    new NetTcpBinding(SecurityMode.None), address);
                serviceHost.Open();
                using GameplayClient gameplayClient = new GameplayClient(SessionToken, address,
                    NullLogger<GameplayClient>.Instance);
                using MatchChatClient chatClient = MatchClientsTests.CreateChat(UnusedChatEndpoint);
                GameViewModel viewModel = new GameViewModel(gameplayClient, chatClient, MatchId,
                    true, new SynchronizationContext());
                Exception? recoveryFailure = null;
                void CaptureRecoveryFailure(Exception failure)
                {
                    recoveryFailure = failure;
                    failureReported.Set();
                }
                viewModel.UnexpectedRecoveryFailure += CaptureRecoveryFailure;
                try
                {
                    viewModel.ActivateMatch().GetAwaiter().GetResult();
                    gameplayService._rejectChannelOpening = true;
                    gameplayService._disconnectNextStateRead = true;
                    gameplayClient.LoadMatchState(MatchId, CancellationToken.None)
                        .GetAwaiter().GetResult();
                    if (!failureReported.Wait(FailureNotificationTimeout))
                    {
                        throw new TimeoutException(
                            "The recovery failure was not reported in time.");
                    }
                    RecoveryFailed = viewModel.RecoveryFailed;
                    IsRecovering = viewModel.IsRecovering;
                    return recoveryFailure ?? throw new InvalidOperationException(
                        "The recovery notification did not provide its failure.");
                }
                finally
                {
                    viewModel.UnexpectedRecoveryFailure -= CaptureRecoveryFailure;
                    viewModel.DeactivateMatch().GetAwaiter().GetResult();
                }
            }
            finally
            {
                serviceHost.Abort();
            }
        }
    }

    [ServiceContract(Name = "IGameplayMatchService", Namespace = "urn:reversi:services:v1",
        CallbackContract = typeof(Proxy.IGameplayMatchServiceCallback))]
    internal interface IRecoveryTestService
    {
        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public void OpenMatchChannel(string sessionToken, long matchId);

        [OperationContract]
        public Proxy.MatchInformation GetMatchInformation(string sessionToken, long matchId);

        [OperationContract]
        public Proxy.MatchStateSnapshot GetMatchState(string sessionToken, long matchId);
    }

    [ServiceBehavior(InstanceContextMode = InstanceContextMode.Single,
        ConcurrencyMode = ConcurrencyMode.Multiple, UseSynchronizationContext = false)]
    internal sealed class RecoveryServiceStub : IRecoveryTestService
    {
        private const int ConfiguredTurnDurationSeconds = 40;

        internal volatile bool _disconnectNextStateRead;
        internal volatile bool _rejectChannelOpening;

        public void OpenMatchChannel(string sessionToken, long matchId)
        {
            if (_rejectChannelOpening)
            {
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault
                {
                    CorrelationId = ServerCorrelation
                });
            }
        }

        public Proxy.MatchInformation GetMatchInformation(string sessionToken, long matchId)
        {
            return new Proxy.MatchInformation
            {
                MatchId = matchId,
                Participants = Array.Empty<Proxy.MatchParticipantSummary>(),
                TurnDurationSeconds = ConfiguredTurnDurationSeconds
            };
        }

        public Proxy.MatchStateSnapshot GetMatchState(string sessionToken, long matchId)
        {
            if (_disconnectNextStateRead)
            {
                _disconnectNextStateRead = false;
                OperationContext.Current.Channel.Abort();
            }
            return new Proxy.MatchStateSnapshot
            {
                MatchId = matchId,
                MatchStateVersion = StateVersion,
                State = Proxy.MatchState.InProgress,
                Board = Array.Empty<Proxy.BoardCellState>()
            };
        }
    }
}
