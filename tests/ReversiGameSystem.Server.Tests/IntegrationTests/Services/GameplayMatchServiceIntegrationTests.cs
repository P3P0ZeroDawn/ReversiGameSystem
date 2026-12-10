using System;
using System.ServiceModel;
using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.Contracts.Callbacks;
using ReversiGameSystem.Server.Contracts.Common;
using ReversiGameSystem.Server.Contracts.Faults;
using ReversiGameSystem.Server.Contracts.Matches;
using ReversiGameSystem.Server.Contracts.Services;
using ReversiGameSystem.Server.ServiceApi;
using ReversiGameSystem.Server.Tests.TestDoubles;
using WcfGameplayMatchService = ReversiGameSystem.Server.ServiceApi.GameplayMatchService;

namespace ReversiGameSystem.Server.Tests.IntegrationTests.Services;

[TestClass]
[TestCategory("Integration")]
public sealed class GameplayMatchServiceIntegrationTests
{
    private const string PrivateProviderMessage = "private-storage-failure";
    private static readonly TimeSpan CallbackWaitTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RequiredReconnectionWindow = TimeSpan.FromSeconds(30);

    private UtcClockStub _clock = null!;
    private SessionStore _sessions = null!;
    private GameplayRepositoryStub _matches = null!;
    private GameplayMatchApplicationService _applicationService = null!;
    private GameplayMatchPresence _presence = null!;
    private UtcClockCallbackStub _presenceClock = null!;
    private MatchCallbackSubscriptions<IGameplayMatchServiceCallback> _subscriptions = null!;
    private WcfChannelScope<IGameplayMatchService> _scope = null!;
    private IGameplayMatchService _channel = null!;
    private string _playerOneToken = string.Empty;
    private string _playerTwoToken = string.Empty;
    private string _outsiderToken = string.Empty;

    [TestInitialize]
    public void Initialize()
    {
        _clock = new UtcClockStub();
        _sessions = new SessionStore(_clock, NullLogger<SessionStore>.Instance);
        _matches = new GameplayRepositoryStub();
        _applicationService =
            new GameplayMatchApplicationService(_sessions, _matches, _clock,
                NullLogger<GameplayMatchApplicationService>.Instance);
        _subscriptions = new MatchCallbackSubscriptions<IGameplayMatchServiceCallback>(
            (_, _) => true,
            NullLogger.Instance);
        _presenceClock = new UtcClockCallbackStub(_clock);
        _presence = new GameplayMatchPresence(
            _presenceClock,
            _applicationService,
            NullLogger<GameplayMatchPresence>.Instance);
        WcfGameplayMatchService service = new WcfGameplayMatchService(
            _applicationService,
            _presence,
            _subscriptions,
            NullLogger<WcfGameplayMatchService>.Instance);
        _scope = WcfTestHostHelper
            .OpenDuplexChannel<IGameplayMatchService, IGameplayMatchServiceCallback>(
                service,
                "GameplayMatch",
                new RecordingGameplayCallback());
        _channel = _scope.Channel;
        _playerOneToken = TestSessionHelper.CreateSession(_sessions, 10L, "PlayerOne").SessionToken;
        _playerTwoToken = TestSessionHelper.CreateSession(_sessions, 20L, "PlayerTwo").SessionToken;
        _outsiderToken = TestSessionHelper.CreateSession(_sessions, 99L, "Outsider").SessionToken;
    }

    [TestCleanup]
    public void Cleanup()
    {
        _scope?.Dispose();
        _subscriptions?.Dispose();
    }

    [TestMethod]
    public void GetMatchState_ThroughWcf_PreservesMatchIdentifier()
    {
        _applicationService.TrackStartedMatch(CreateTwoPlayerMatch(100L));
        long expectedMatchId = 100L;

        MatchStateSnapshot actualSnapshot = _channel.GetMatchState(_playerOneToken, 100L);
        long actualMatchId = actualSnapshot.MatchId;

        Assert.AreEqual(expectedMatchId, actualMatchId);
    }

    [TestMethod]
    public void OpenMatchChannel_ExpiredReconnection_ReturnsMatchNotInProgress()
    {
        Match match = ExpireCreatorReconnection();
        MatchFailure expectedFailure = MatchFailure.MatchNotInProgress;

        FaultException<MatchFault> actualFault =
            WcfTestHostHelper.CaptureDeclaredFault<MatchFault>(() =>
                _channel.OpenMatchChannel(_playerOneToken, match.Id));
        MatchFailure actualFailure = actualFault.Detail.Reason;

        Assert.AreEqual(expectedFailure, actualFailure);
    }

    [TestMethod]
    public void OpenMatchChannel_ExpiredReconnection_RemovesRejectedSubscription()
    {
        Match match = ExpireCreatorReconnection();

        WcfTestHostHelper.CaptureDeclaredFault<MatchFault>(() =>
            _channel.OpenMatchChannel(_playerOneToken, match.Id));
        bool actualHasSubscription = _subscriptions.HasSubscription(_playerOneToken, match.Id);

        Assert.IsFalse(actualHasSubscription);
    }

    [TestMethod]
    public void OpenMatchChannel_CollectedDeadline_RejectsReconnection()
    {
        Match match = ExpireCreatorReconnection();
        _presence.CollectExpiredReconnections();
        MatchFailure expectedFailure = MatchFailure.MatchNotInProgress;

        FaultException<MatchFault> actualFault =
            WcfTestHostHelper.CaptureDeclaredFault<MatchFault>(() =>
                _channel.OpenMatchChannel(_playerOneToken, match.Id));
        MatchFailure actualFailure = actualFault.Detail.Reason;

        Assert.AreEqual(expectedFailure, actualFailure);
    }

    [TestMethod]
    public void OpenMatchChannel_AbandonmentProcessedAndDeadlineRemoved_RejectsReconnection()
    {
        const int CreatorSeat = 1;
        Match match = ExpireCreatorReconnection();
        _applicationService.ForfeitDisconnectedParticipant(match.Id, CreatorSeat);
        _presence.RemoveProcessedReconnection(match.Id, CreatorSeat);
        MatchFailure expectedFailure = MatchFailure.MatchNotInProgress;

        FaultException<MatchFault> actualFault =
            WcfTestHostHelper.CaptureDeclaredFault<MatchFault>(() =>
                _channel.OpenMatchChannel(_playerOneToken, match.Id));
        MatchFailure actualFailure = actualFault.Detail.Reason;

        Assert.AreEqual(expectedFailure, actualFailure);
    }

    [TestMethod]
    public void OpenMatchChannel_MatchConcludesDuringRegistration_RemovesRejectedSubscription()
    {
        const int CreatorSeat = 1;
        Match match = ExpireCreatorReconnection();
        _clock.UtcNow = _clock.UtcNow.AddTicks(-1);
        _presenceClock.BeforeNextRead = () =>
            _applicationService.ForfeitDisconnectedParticipant(match.Id, CreatorSeat);

        WcfTestHostHelper.CaptureDeclaredFault<MatchFault>(() =>
            _channel.OpenMatchChannel(_playerOneToken, match.Id));
        bool actualHasSubscription = _subscriptions.HasSubscription(_playerOneToken, match.Id);

        Assert.IsFalse(actualHasSubscription);
    }

    [TestMethod]
    public void OpenMatchChannel_ExpiredReconnection_PreservesOtherParticipantSubscription()
    {
        Match match = ExpireCreatorReconnection();
        _channel.OpenMatchChannel(_playerTwoToken, match.Id);

        WcfTestHostHelper.CaptureDeclaredFault<MatchFault>(() =>
            _channel.OpenMatchChannel(_playerOneToken, match.Id));
        bool actualHasSubscription = _subscriptions.HasSubscription(_playerTwoToken, match.Id);

        Assert.IsTrue(actualHasSubscription);
    }

    [TestMethod]
    public void OpenMatchChannel_ExpiredReconnection_PreservesSameSessionInOtherMatch()
    {
        const long OtherMatchId = 200L;
        Match expiredMatch = ExpireCreatorReconnection();
        _applicationService.TrackStartedMatch(CreateTwoPlayerMatch(OtherMatchId));
        _channel.OpenMatchChannel(_playerOneToken, OtherMatchId);

        WcfTestHostHelper.CaptureDeclaredFault<MatchFault>(() =>
            _channel.OpenMatchChannel(_playerOneToken, expiredMatch.Id));
        bool actualHasSubscription = _subscriptions.HasSubscription(_playerOneToken, OtherMatchId);

        Assert.IsTrue(actualHasSubscription);
    }

    [TestMethod]
    public void GetMatchState_ThroughWcf_CreatesCompleteBoard()
    {
        _applicationService.TrackStartedMatch(CreateTwoPlayerMatch(100L));
        int expectedCellCount = 64;

        MatchStateSnapshot actualSnapshot = _channel.GetMatchState(_playerOneToken, 100L);
        int actualCellCount = actualSnapshot.Board.Length;

        Assert.AreEqual(expectedCellCount, actualCellCount);
    }

    [TestMethod]
    public void GetMatchState_ThroughWcf_StartsWithCreatorTurn()
    {
        _applicationService.TrackStartedMatch(CreateTwoPlayerMatch(100L));
        int? expectedTurnSeat = 1;

        MatchStateSnapshot actualSnapshot = _channel.GetMatchState(_playerOneToken, 100L);
        int? actualTurnSeat = actualSnapshot.CurrentTurnSeatNumber;

        Assert.AreEqual(expectedTurnSeat, actualTurnSeat);
    }

    [TestMethod]
    public void PlacePiece_ValidOpeningMoveThroughWcf_AdvancesVersion()
    {
        PiecePlacement placement = CreateOpeningPlacement();
        long expectedVersion = 1L;

        MatchStateSnapshot actualSnapshot = _channel.PlacePiece(_playerOneToken, placement);
        long actualVersion = actualSnapshot.MatchStateVersion;

        Assert.AreEqual(expectedVersion, actualVersion);
    }

    [TestMethod]
    public void PlacePiece_ValidOpeningMoveThroughWcf_SwitchesTurn()
    {
        PiecePlacement placement = CreateOpeningPlacement();
        int? expectedTurnSeat = 2;

        MatchStateSnapshot actualSnapshot = _channel.PlacePiece(_playerOneToken, placement);
        int? actualTurnSeat = actualSnapshot.CurrentTurnSeatNumber;

        Assert.AreEqual(expectedTurnSeat, actualTurnSeat);
    }

    [TestMethod]
    public void PlacePiece_SubscribedParticipantThroughWcf_DeliversMatchStateChangedCallback()
    {
        Match match = CreateTwoPlayerMatch(100L);
        _applicationService.TrackStartedMatch(match);
        long expectedVersion = match.MatchStateVersion + 1;
        RecordingGameplayCallback playerTwoCallback = new RecordingGameplayCallback();
        DuplexChannelFactory<IGameplayMatchService> secondFactory =
            WcfTestHostHelper.CreateDuplexFactory<
                IGameplayMatchService,
                IGameplayMatchServiceCallback>(
                    _scope.EndpointAddress,
                    playerTwoCallback);
        IGameplayMatchService secondChannel = secondFactory.CreateChannel();
        try
        {
            secondChannel.OpenMatchChannel(_playerTwoToken, 100L);
            PiecePlacement placement = new PiecePlacement
            {
                MatchId = 100L,
                ExpectedMatchStateVersion = match.MatchStateVersion,
                Row = 2,
                Column = 3
            };

            _channel.PlacePiece(_playerOneToken, placement);

            bool received = SpinWait.SpinUntil(
                () => playerTwoCallback.LastState != null
                    && playerTwoCallback.LastState.MatchStateVersion == expectedVersion,
                CallbackWaitTimeout);
            Assert.IsTrue(received);
        }
        finally
        {
            WcfTestHostHelper.CloseOrAbort(secondChannel);
            WcfTestHostHelper.CloseOrAbort(secondFactory);
        }
    }

    [TestMethod]
    public void PlacePiece_UnauthorizedParticipantThroughWcf_ReturnsUnauthorized()
    {
        PiecePlacement placement = CreateOpeningPlacement();
        MatchFailure expectedReason = MatchFailure.Unauthorized;

        FaultException<MatchFault> actualFault =
            WcfTestHostHelper.CaptureDeclaredFault<MatchFault>(() =>
                _channel.PlacePiece(_outsiderToken, placement));
        MatchFailure actualReason = actualFault.Detail.Reason;

        Assert.AreEqual(expectedReason, actualReason);
    }

    [TestMethod]
    public void PlacePiece_UnauthorizedParticipantThroughWcf_KeepsChannelUsable()
    {
        PiecePlacement placement = CreateOpeningPlacement();
        CommunicationState expectedChannelState = CommunicationState.Opened;

        WcfTestHostHelper.CaptureDeclaredFault<MatchFault>(() =>
            _channel.PlacePiece(_outsiderToken, placement));
        CommunicationState actualChannelState = _scope.ChannelState;

        Assert.AreEqual(expectedChannelState, actualChannelState);
    }

    [TestMethod]
    public void ForfeitMatch_ThroughWcf_RecordsAbandonment()
    {
        _applicationService.TrackStartedMatch(CreateTwoPlayerMatch(100L));
        MatchEndReason expectedReason = MatchEndReason.Abandonment;

        MatchConclusion actualConclusion = _channel.ForfeitMatch(_playerOneToken, 100L);
        MatchEndReason actualReason = actualConclusion.Reason;

        Assert.AreEqual(expectedReason, actualReason);
    }

    [TestMethod]
    public void ForfeitMatch_ThroughWcf_AwardsOpponentVictory()
    {
        _applicationService.TrackStartedMatch(CreateTwoPlayerMatch(100L));
        int expectedWinnerSeat = 2;

        MatchConclusion actualConclusion = _channel.ForfeitMatch(_playerOneToken, 100L);
        int? actualWinnerSeat = actualConclusion.WinnerSeatNumber;

        Assert.AreEqual(expectedWinnerSeat, actualWinnerSeat);
    }

    [TestMethod]
    public void ForfeitMatch_ThroughWcf_ReportsPendingPersistence()
    {
        _matches.SynchronizeMatchResult = false;
        _applicationService.TrackStartedMatch(CreateTwoPlayerMatch(100L));

        MatchConclusion conclusion = _channel.ForfeitMatch(_playerOneToken, 100L);

        Assert.IsTrue(conclusion.IsPersistencePending);
    }

    [TestMethod]
    public void GetMatchState_RepositoryFailureThroughWcf_ProvidesCorrelation()
    {
        _matches.ThrowOnLoadMatch = true;

        FaultException<ServiceFault> actualFault =
            WcfTestHostHelper.CaptureDeclaredFault<ServiceFault>(() =>
                _channel.GetMatchState(_playerOneToken, 100L));
        string actualCorrelation = actualFault.Detail.CorrelationId;

        Assert.IsFalse(string.IsNullOrWhiteSpace(actualCorrelation));
    }

    [TestMethod]
    public void GetMatchState_RepositoryFailureThroughWcf_OmitsProviderDetails()
    {
        _matches.ThrowOnLoadMatch = true;

        FaultException<ServiceFault> actualFault =
            WcfTestHostHelper.CaptureDeclaredFault<ServiceFault>(() =>
                _channel.GetMatchState(_playerOneToken, 100L));
        string actualFaultText = actualFault.ToString();

        Assert.DoesNotContain(PrivateProviderMessage, actualFaultText);
    }

    private Match ExpireCreatorReconnection()
    {
        const int CreatorSeat = 1;
        Match match = CreateTwoPlayerMatch(100L);
        _applicationService.TrackStartedMatch(match);
        _presence.RegisterConnection(match, CreatorSeat, _playerOneToken);
        _presence.RemoveConnection(_playerOneToken, match.Id, (_, _) => false);
        _clock.UtcNow = _clock.UtcNow.Add(RequiredReconnectionWindow);
        return match;
    }

    private PiecePlacement CreateOpeningPlacement()
    {
        const int OpeningRow = 2;
        const int OpeningColumn = 3;
        Match match = CreateTwoPlayerMatch(100L);
        _applicationService.TrackStartedMatch(match);
        return new PiecePlacement
        {
            MatchId = match.Id,
            ExpectedMatchStateVersion = match.MatchStateVersion,
            Row = OpeningRow,
            Column = OpeningColumn
        };
    }

    private static Match CreateTwoPlayerMatch(long matchId)
    {
        return new Match
        {
            Id = matchId,
            Code = "ABC234",
            State = "InProgress",
            TurnDurationSeconds = 40,
            Participants = new MatchParticipant[]
            {
                new MatchParticipant
                {
                    SeatNumber = 1,
                    AccountId = 10L,
                    DisplayName = "PlayerOne"
                },
                new MatchParticipant
                {
                    SeatNumber = 2,
                    AccountId = 20L,
                    DisplayName = "PlayerTwo"
                }
            }
        };
    }

    private sealed class UtcClockCallbackStub : IUtcClock
    {
        private readonly IUtcClock _clock;

        internal UtcClockCallbackStub(IUtcClock clock)
        {
            _clock = clock;
        }

        internal Action? BeforeNextRead { get; set; }

        public DateTime UtcNow
        {
            get
            {
                Action? beforeRead = BeforeNextRead;
                BeforeNextRead = null;
                beforeRead?.Invoke();
                return _clock.UtcNow;
            }
        }
    }

    [CallbackBehavior(
        ConcurrencyMode = ConcurrencyMode.Multiple,
        UseSynchronizationContext = false)]
    private sealed class RecordingGameplayCallback : IGameplayMatchServiceCallback
    {
        private MatchStateSnapshot? _lastState;

        internal MatchStateSnapshot? LastState
        {
            get
            {
                return Volatile.Read(ref _lastState);
            }
        }

        public void OnMatchStateChanged(MatchStateSnapshot state)
        {
            Volatile.Write(ref _lastState, state);
        }

        public void OnParticipantConnectionChanged(long matchId, int seatNumber, bool isConnected)
        {
        }
    }
}
