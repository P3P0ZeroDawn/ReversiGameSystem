using System;
using System.Net;
using System.Net.Sockets;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Matches;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class GameplayClientTransportTests
{
    private const long MatchId = 73;
    private const long StateVersion = 9;
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(5);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ForfeitMatch_ConfirmedConclusion_PreservesPersistenceNotice(bool pending)
    {
        using GameplayHost host = new GameplayHost();
        host.Service.IsPersistencePending = pending;
        using GameplayClient client = host.CreateClient();
        client.LoadMatchState(MatchId, TestContext.CancellationToken).GetAwaiter().GetResult();

        client.ForfeitMatch(MatchId, TestContext.CancellationToken).GetAwaiter().GetResult();

        Assert.AreEqual(pending, client.ReadMatchState(MatchId).Conclusion?.IsPersistencePending);
    }

    [TestMethod]
    public void RestoreMatchConnection_FinishedMatch_LoadsFinalState()
    {
        using GameplayHost host = new GameplayHost();
        host.Service.IsFinished = true;
        using GameplayClient client = host.CreateClient();

        MatchStatus status = client.RestoreMatchConnection(MatchId, TestContext.CancellationToken)
            .GetAwaiter().GetResult();

        Assert.AreEqual(MatchStatus.Success, status);
        Assert.AreEqual(ConfirmedMatchState.Finished, client.ReadMatchState(MatchId).State);
    }

    [TestMethod]
    public void LoadMatchState_CancelledRequest_CanRestoreChannel()
    {
        using GameplayHost host = new GameplayHost();
        host.Service._delayStateRead = true;
        using GameplayClient client = host.CreateClient();
        using CancellationTokenSource cancellation = new CancellationTokenSource(TestTimeout);
        Task<MatchStatus> loading = client.LoadMatchState(MatchId, cancellation.Token);
        bool cancelled = false;
        try
        {
            Assert.IsTrue(host.Service.StateReadStarted.Wait(TestTimeout,
                TestContext.CancellationToken));
            cancellation.Cancel();
            loading.GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }
        finally
        {
            host.Service._delayStateRead = false;
            host.Service.ContinueStateRead.Set();
        }

        Assert.IsTrue(cancelled);
        Assert.AreEqual(MatchStatus.Success,
            client.RestoreMatchConnection(MatchId, TestContext.CancellationToken)
                .GetAwaiter().GetResult());
    }

    [TestMethod]
    public void PlacePiece_ConfirmedVersion_PreservesPlacementAtRemoteBoundary()
    {
        using GameplayHost host = new GameplayHost();
        using GameplayClient client = host.CreateClient();
        MatchPlacement placement = new MatchPlacement
        {
            MatchId = MatchId,
            ExpectedVersion = StateVersion,
            Row = 2,
            Column = 3
        };

        MatchStatus status = client.PlacePiece(placement,
            TestContext.CancellationToken).GetAwaiter().GetResult();

        Assert.AreEqual(MatchStatus.Success, status);
        Proxy.PiecePlacement received = host.Service.Placement
            ?? throw new InvalidOperationException("The service did not receive the placement.");
        Assert.AreEqual(placement.ExpectedVersion, received.ExpectedMatchStateVersion);
        Assert.AreEqual(placement.Row, received.Row);
        Assert.AreEqual(placement.Column, received.Column);
    }

    [TestMethod]
    public async Task RestoreMatchConnection_InconclusiveMatch_LoadsConclusion()
    {
        using GameplayHost host = new GameplayHost();
        host.Service.IsInconclusive = true;
        using GameplayClient client = host.CreateClient();

        await client.RestoreMatchConnection(MatchId, TestContext.CancellationToken);

        Assert.AreEqual(ConfirmedMatchState.Inconclusive, client.ReadMatchState(MatchId).State);
    }

    [TestMethod]
    public void Callback_ProcessingFailure_ReachesErrorBoundary()
    {
        using GameplayHost host = new GameplayHost();
        host.Service.PublishInvalidCallback = true;
        using GameplayClient client = host.CreateClient();
        using ManualResetEventSlim reported = new ManualResetEventSlim();
        Exception? captured = null;
        void OnFailure(Exception failure)
        {
            captured = failure;
            reported.Set();
        }
        CallbackErrorBehavior.FailureReported += OnFailure;
        try
        {
            client.LoadMatchState(MatchId, TestContext.CancellationToken).GetAwaiter().GetResult();
            Assert.IsTrue(reported.Wait(TestTimeout, TestContext.CancellationToken));
            Assert.IsInstanceOfType<ArgumentNullException>(captured);
        }
        finally
        {
            CallbackErrorBehavior.FailureReported -= OnFailure;
        }
    }

    [TestMethod]
    public void ObserveMatch_ReadOnlyEntry_DoesNotOpenParticipantPresenceChannel()
    {
        using GameplayHost host = new GameplayHost();
        using GameplayClient client = host.CreateClient();

        MatchStatus status = client.ObserveMatch(MatchId,
            TestContext.CancellationToken).GetAwaiter().GetResult();

        Assert.AreEqual(MatchStatus.Success, status);
        Assert.AreEqual(1, host.Service.ObservationCalls);
        Assert.AreEqual(0, host.Service.ParticipantChannelCalls);
        Assert.IsNull(client.ReadMatchInformation(MatchId).AssignedSeatNumber);
    }

    [TestMethod]
    public void LoadMoveHistory_ConfirmedMoves_MapsDomainMoves()
    {
        using GameplayHost host = new GameplayHost();
        using GameplayClient client = host.CreateClient();

        MatchStatus status = client.LoadMoveHistory(MatchId,
            TestContext.CancellationToken).GetAwaiter().GetResult();

        Assert.AreEqual(MatchStatus.Success, status);
        Assert.AreEqual(StateVersion, client.ReadMoveHistory(MatchId)[0].MoveNumber);
        Assert.IsTrue(client.ReadMoveHistory(MatchId)[0].IsAutomatic);
    }

    [TestMethod]
    public void RestoreMatchConnection_ObserverReconnect_ReopensObservationOnly()
    {
        using GameplayHost host = new GameplayHost();
        using GameplayClient client = host.CreateClient();
        using ManualResetEventSlim disconnected = new ManualResetEventSlim();
        client.ConnectionLost += disconnected.Set;
        Assert.AreEqual(MatchStatus.Success, client.ObserveMatch(MatchId,
            TestContext.CancellationToken).GetAwaiter().GetResult());
        host.Service.AbortObserverChannel();
        Assert.IsTrue(disconnected.Wait(TestTimeout, TestContext.CancellationToken));

        MatchStatus status = client.RestoreMatchConnection(MatchId, TestContext.CancellationToken)
            .GetAwaiter().GetResult();

        Assert.AreEqual(MatchStatus.Success, status);
        Assert.AreEqual(2, host.Service.ObservationCalls);
        Assert.AreEqual(0, host.Service.ParticipantChannelCalls);
    }

    [TestMethod]
    public void RestoreMatchConnection_ObservedMatchFinished_LoadsFinalState()
    {
        using GameplayHost host = new GameplayHost();
        using GameplayClient client = host.CreateClient();
        using ManualResetEventSlim disconnected = new ManualResetEventSlim();
        client.ConnectionLost += disconnected.Set;
        Assert.AreEqual(MatchStatus.Success, client.ObserveMatch(MatchId,
            TestContext.CancellationToken).GetAwaiter().GetResult());
        host.Service.IsFinished = true;
        host.Service.AbortObserverChannel();
        Assert.IsTrue(disconnected.Wait(TestTimeout, TestContext.CancellationToken));

        MatchStatus status = client.RestoreMatchConnection(MatchId, TestContext.CancellationToken)
            .GetAwaiter().GetResult();

        Assert.AreEqual(MatchStatus.Success, status);
        Assert.AreEqual(ConfirmedMatchState.Finished, client.ReadMatchState(MatchId).State);
        Assert.AreEqual(0, host.Service.ParticipantChannelCalls);
    }

    [ServiceContract(Name = "IGameplayMatchService", Namespace = "urn:reversi:services:v1",
        CallbackContract = typeof(Proxy.IGameplayMatchServiceCallback))]
    internal interface IGameplayTestService
    {
        [OperationContract]
        public Proxy.MatchInformation[] GetObservableMatches(string sessionToken);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = "urn:reversi:contracts:v1")]
        public Proxy.MatchStateSnapshot ObserveMatch(string sessionToken, long matchId);

        [OperationContract]
        public Proxy.MatchInformation GetMatchInformation(string sessionToken, long matchId);

        [OperationContract]
        public Proxy.MoveRecord[] GetMoveHistory(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = "urn:reversi:contracts:v1")]
        public void OpenMatchChannel(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.MatchStateSnapshot GetMatchState(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.MatchStateSnapshot PlacePiece(string sessionToken,
            Proxy.PiecePlacement placement);

        [OperationContract]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.MatchConclusion ForfeitMatch(string sessionToken, long matchId);
    }

    [ServiceBehavior(InstanceContextMode = InstanceContextMode.Single,
        ConcurrencyMode = ConcurrencyMode.Multiple, UseSynchronizationContext = false)]
    internal sealed class GameplayService : IGameplayTestService, IDisposable
    {
        private ICommunicationObject? _observerChannel;

        internal int ObservationCalls { get; private set; }
        internal int ParticipantChannelCalls { get; private set; }
        internal int PlacementCalls { get; private set; }
        internal int? AssignedSeatNumber { get; set; }
        internal int? CurrentTurnSeatNumber { get; set; }
        internal long MatchStateVersion { get; } = StateVersion;
        internal Proxy.BoardCellState[] Board { get; set; } = Array.Empty<Proxy.BoardCellState>();
        internal bool IsFinished { get; set; }
        internal bool IsInconclusive { get; set; }
        internal DateTime TurnStartedAtUtc { get; set; } = DateTime.UtcNow;
        internal int StateReads { get; private set; }
        internal bool IsPersistencePending { get; set; }
        internal bool PublishInvalidCallback { get; set; }
        internal bool FailPlacement { get; set; }
        internal Proxy.MatchFailure? PlacementRejection { get; set; }
        internal bool FailForfeit { get; set; }
        internal bool FailStateRead { get; set; }
        internal volatile bool _delayStateRead;
        internal Proxy.PiecePlacement? Placement { get; private set; }
        internal ManualResetEventSlim StateReadStarted { get; } = new ManualResetEventSlim();
        internal ManualResetEventSlim ContinueStateRead { get; } = new ManualResetEventSlim();

        public Proxy.MatchInformation[] GetObservableMatches(string sessionToken)
        {
            return new[] { GetMatchInformation(sessionToken, MatchId) };
        }

        public Proxy.MatchInformation GetMatchInformation(string sessionToken, long matchId)
        {
            return new Proxy.MatchInformation
            {
                MatchId = matchId,
                TurnDurationSeconds = 30,
                AssignedSeatNumber = AssignedSeatNumber,
                Participants = Array.Empty<Proxy.MatchParticipantSummary>()
            };
        }

        public Proxy.MoveRecord[] GetMoveHistory(string sessionToken, long matchId)
        {
            return new[]
            {
                new Proxy.MoveRecord
                {
                    MoveNumber = (int)StateVersion,
                    Origin = Proxy.MoveOrigin.System
                }
            };
        }

        public Proxy.MatchStateSnapshot ObserveMatch(string sessionToken, long matchId)
        {
            ObservationCalls++;
            _observerChannel = OperationContext.Current.Channel;
            if (IsFinished || IsInconclusive)
            {
                throw new FaultException<Proxy.MatchFault>(new Proxy.MatchFault
                {
                    Reason = Proxy.MatchFailure.SpectatingUnavailable
                });
            }
            return GetMatchState(sessionToken, matchId);
        }

        internal void AbortObserverChannel()
        {
            _observerChannel?.Abort();
        }

        public void OpenMatchChannel(string sessionToken, long matchId)
        {
            ParticipantChannelCalls++;
            if (PublishInvalidCallback)
            {
                OperationContext.Current.GetCallbackChannel<Proxy.IGameplayMatchServiceCallback>()
                    .OnMatchStateChanged(new Proxy.MatchStateSnapshot { MatchId = matchId });
            }
            if (IsFinished || IsInconclusive)
            {
                throw new FaultException<Proxy.MatchFault>(new Proxy.MatchFault
                {
                    Reason = Proxy.MatchFailure.MatchNotInProgress
                });
            }
        }

        public Proxy.MatchStateSnapshot GetMatchState(string sessionToken, long matchId)
        {
            StateReads++;
            if (FailStateRead)
            {
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
            }
            if (_delayStateRead)
            {
                StateReadStarted.Set();
                if (!ContinueStateRead.Wait(TestTimeout))
                {
                    throw new TimeoutException("The test did not release the state read.");
                }
            }
            Proxy.MatchState matchState = Proxy.MatchState.InProgress;
            if (IsInconclusive)
            {
                matchState = Proxy.MatchState.Inconclusive;
            }
            else if (IsFinished)
            {
                matchState = Proxy.MatchState.Finished;
            }
            return new Proxy.MatchStateSnapshot
            {
                MatchId = matchId,
                MatchStateVersion = IsFinished || IsInconclusive
                    ? MatchStateVersion + 1 : MatchStateVersion,
                State = matchState,
                Board = Board,
                CurrentTurnSeatNumber = CurrentTurnSeatNumber,
                TurnStartedAtUtc = TurnStartedAtUtc,
                Conclusion = IsInconclusive ? new Proxy.MatchConclusion
                {
                    Reason = Proxy.MatchEndReason.ConnectionLost
                } : null
            };
        }

        public Proxy.MatchStateSnapshot PlacePiece(
            string sessionToken, Proxy.PiecePlacement placement)
        {
            PlacementCalls++;
            if (PlacementRejection.HasValue)
            {
                throw new FaultException<Proxy.MatchFault>(new Proxy.MatchFault
                {
                    Reason = PlacementRejection.Value
                });
            }
            if (FailPlacement)
            {
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
            }
            Placement = placement;
            return GetMatchState(sessionToken, placement.MatchId);
        }

        public Proxy.MatchConclusion ForfeitMatch(string sessionToken, long matchId)
        {
            if (FailForfeit)
            {
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
            }
            return new Proxy.MatchConclusion
            {
                MatchId = matchId,
                MatchStateVersion = MatchStateVersion + 1,
                Reason = Proxy.MatchEndReason.Abandonment,
                IsPersistencePending = IsPersistencePending
            };
        }

        public void Dispose()
        {
            StateReadStarted.Dispose();
            ContinueStateRead.Dispose();
        }
    }

    internal sealed class GameplayHost : IDisposable
    {
        private readonly ServiceHost _host;
        private readonly string _address;
        internal GameplayService Service { get; } = new GameplayService();

        internal GameplayHost()
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            _address = "net.tcp://localhost:" + port + "/GameplayClientTests";
            _host = new ServiceHost(Service);
            _host.AddServiceEndpoint(typeof(IGameplayTestService),
                new NetTcpBinding(SecurityMode.None), _address);
            _host.Open();
        }

        internal GameplayClient CreateClient()
        {
            return new GameplayClient("transport-test-session", _address,
                NullLogger<GameplayClient>.Instance);
        }

        public void Dispose()
        {
            Service.ContinueStateRead.Set();
            _host.Abort();
            Service.Dispose();
        }
    }
}
