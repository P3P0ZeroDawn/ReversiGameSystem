using System;
using System.ServiceModel;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.Contracts.Callbacks;
using ReversiGameSystem.Server.Contracts.Faults;
using ReversiGameSystem.Server.Contracts.Matches;
using ReversiGameSystem.Server.ServiceApi;
using ReversiGameSystem.Server.Tests.TestDoubles;
using ReversiGameSystem.Server.Tests.UnitTests.Application;

namespace ReversiGameSystem.Server.Tests.UnitTests.Services.MatchCatalogService;

[TestClass]
[TestCategory("Unit")]
public sealed class MatchCatalogServiceTests
{
    private readonly UtcClockStub _clock;
    private readonly SessionStore _sessions;
    private readonly MatchRepositoryStub _matchRepository;
    private readonly MockGameplayMatchRepository _gameplayRepository;
    private readonly MatchApplicationService _matchApplicationService;
    private readonly GameplayMatchApplicationService _gameplayApplicationService;
    private readonly MatchCallbackSubscriptions<IMatchCatalogServiceCallback> _subscriptions;
    private readonly Server.ServiceApi.MatchCatalogService _service;

    public MatchCatalogServiceTests()
    {
        _clock = new UtcClockStub();
        _sessions = new SessionStore(_clock, NullLogger<SessionStore>.Instance);
        _matchRepository = new MatchRepositoryStub();
        _gameplayRepository = new MockGameplayMatchRepository();
        _matchApplicationService = new MatchApplicationService(
            _sessions,
            _matchRepository,
            _clock,
            new TemplatedEmailSenderStub(),
            NullLogger<MatchApplicationService>.Instance);
        _gameplayApplicationService = new GameplayMatchApplicationService(
            _sessions,
            _gameplayRepository,
            _clock,
            NullLogger<GameplayMatchApplicationService>.Instance);
        _subscriptions = new MatchCallbackSubscriptions<IMatchCatalogServiceCallback>(
            (_, _) => true,
            NullLogger<MatchCallbackSubscriptions<IMatchCatalogServiceCallback>>.Instance);
        _service = new Server.ServiceApi.MatchCatalogService(
            _matchApplicationService,
            _gameplayApplicationService,
            _subscriptions);
    }

    [TestMethod]
    public void Constructor_NullMatchApplicationService_ThrowsArgumentNullException()
    {
        Action action = () => _ = new Server.ServiceApi.MatchCatalogService(
            null!,
            _gameplayApplicationService,
            _subscriptions);

        Assert.Throws<ArgumentNullException>(action);
    }

    [TestMethod]
    public void Constructor_NullGameplayApplicationService_ThrowsArgumentNullException()
    {
        Action action = () => _ = new Server.ServiceApi.MatchCatalogService(
            _matchApplicationService,
            null!,
            _subscriptions);

        Assert.Throws<ArgumentNullException>(action);
    }

    [TestMethod]
    public void Constructor_NullCallbackSubscriptions_ThrowsArgumentNullException()
    {
        Action action = () => _ = new Server.ServiceApi.MatchCatalogService(
            _matchApplicationService,
            _gameplayApplicationService,
            null!);

        Assert.Throws<ArgumentNullException>(action);
    }

    [TestMethod]
    [DataRow(null, SessionFailure.MissingSessionToken)]
    [DataRow("invalid-token", SessionFailure.InvalidSession)]
    public void OpenCatalogChannel_RejectedSession_ThrowsSessionFault(
        string? sessionToken,
        SessionFailure expectedFailure)
    {
        Action action = () => _service.OpenCatalogChannel(sessionToken!);

        FaultException<SessionFault> exception =
            Assert.Throws<FaultException<SessionFault>>(action);
        SessionFailure actualFailure = exception.Detail.Reason;

        Assert.AreEqual(expectedFailure, actualFailure);
    }

    [TestMethod]
    public void CloseCatalogChannel_MissingSessionToken_ThrowsSessionFault()
    {
        SessionFailure expectedFailure = SessionFailure.MissingSessionToken;
        Action action = () => _service.CloseCatalogChannel(string.Empty);

        FaultException<SessionFault> exception =
            Assert.Throws<FaultException<SessionFault>>(action);
        SessionFailure actualFailure = exception.Detail.Reason;

        Assert.AreEqual(expectedFailure, actualFailure);
    }

    [TestMethod]
    public void GetAvailableMatches_ValidSession_ReturnsMappedAvailableMatches()
    {
        string token = AddAuthenticatedSession(10L, "PlayerOne");
        string expectedCode = "XYZ789";
        _matchRepository.AvailableMatchesResult = new MatchResult<Match[]>(new Match[]
        {
            new Match
            {
                Id = 55L,
                Code = expectedCode,
                TurnDurationSeconds = 30,
                Participants = new MatchParticipant[]
                {
                    new MatchParticipant
                    {
                        SeatNumber = 1,
                        AccountId = 20L,
                        DisplayName = "HostPlayer"
                    }
                }
            }
        });
        int expectedCount = 1;

        AvailableMatch[] actualMatches = _service.GetAvailableMatches(token);
        int actualCount = actualMatches.Length;
        string actualCode = actualMatches[0].MatchCode;

        Assert.AreEqual(expectedCount, actualCount);
        Assert.AreEqual(expectedCode, actualCode);
    }

    [TestMethod]
    public void GetObservableMatches_ValidSession_ReturnsMappedMatchInformation()
    {
        string token = AddAuthenticatedSession(30L, "Spectator");
        long expectedMatchId = 100L;
        _gameplayApplicationService.TrackStartedMatch(CreateTwoPlayerMatch(expectedMatchId));
        int expectedCount = 1;

        MatchInformation[] actualMatches = _service.GetObservableMatches(token);
        int actualCount = actualMatches.Length;
        long actualMatchId = actualMatches[0].MatchId;

        Assert.AreEqual(expectedCount, actualCount);
        Assert.AreEqual(expectedMatchId, actualMatchId);
    }

    private string AddAuthenticatedSession(
        long accountId,
        string username,
        string localeCode = "en-US")
    {
        return TestSessionHelper.CreateSession(
            _sessions,
            accountId,
            username,
            localeCode).SessionToken;
    }

    private static Match CreateTwoPlayerMatch(long matchId)
    {
        return new Match
        {
            Id = matchId,
            Code = "MATCH1",
            State = "InProgress",
            TurnDurationSeconds = 30,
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
}
