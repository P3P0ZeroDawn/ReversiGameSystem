using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Matches;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.MatchApplicationService;

[TestClass]
[TestCategory("Unit")]
public sealed class MatchApplicationServiceJoinAndCancelTests
    : MatchApplicationServiceTestBase
{
    [TestMethod]
    [DataRow(null, MatchStatus.MissingSessionToken)]
    [DataRow("invalid-token", MatchStatus.InvalidSession)]
    public void EvaluateLobbyAccess_RejectedSession_ReturnsFailureWithoutRepositoryCall(
        string? sessionToken,
        MatchStatus expectedStatus)
    {
        int expectedCallCount = 0;

        MatchStatus actualStatus = Service.EvaluateLobbyAccess(sessionToken!);
        int actualCallCount = Matches.EvaluateLobbyAccessCalls;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedCallCount, actualCallCount);
    }

    [TestMethod]
    public void EvaluateLobbyAccess_ValidSession_ReturnsRepositoryStatus()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        MatchStatus expectedStatus = MatchStatus.InactiveAccount;
        Matches.LobbyAccessStatus = expectedStatus;

        MatchStatus actualStatus = Service.EvaluateLobbyAccess(token);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public void GetAvailableMatches_ValidSession_ReturnsRepositoryMatches()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        Match[] expectedMatches = new Match[]
        {
            new Match
            {
                Id = 1L
            }
        };
        Matches.AvailableMatchesResult = new MatchResult<Match[]>(expectedMatches);
        MatchStatus expectedStatus = MatchStatus.Success;

        MatchResult<Match[]> actualResult = Service.GetAvailableMatches(token);
        MatchStatus actualStatus = actualResult.Status;
        Match[]? actualMatches = actualResult.Value;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreSame(expectedMatches, actualMatches);
    }

    [TestMethod]
    public void JoinMatch_MissingSessionToken_ReturnsMissingSessionTokenWithoutRepositoryCall()
    {
        MatchStatus expectedStatus = MatchStatus.MissingSessionToken;
        int expectedCallCount = 0;

        MatchResult<Match> actualResult = Service.JoinMatch(" ", "ABC234");
        MatchStatus actualStatus = actualResult.Status;
        int actualCallCount = Matches.JoinMatchCalls;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedCallCount, actualCallCount);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("ABC")]
    [DataRow("ABC123")]
    [DataRow("ABC0EF")]
    public void JoinMatch_InvalidMatchCode_ReturnsInvalidMatchCodeWithoutRepositoryCall(
        string? code)
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        MatchStatus expectedStatus = MatchStatus.InvalidMatchCode;
        int expectedCallCount = 0;

        MatchResult<Match> actualResult = Service.JoinMatch(token, code!);
        MatchStatus actualStatus = actualResult.Status;
        int actualCallCount = Matches.JoinMatchCalls;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedCallCount, actualCallCount);
    }

    [TestMethod]
    public void JoinMatch_GuestSessionWithValidCode_RegistersAssignedSeat()
    {
        string token = AddGuestSession("guest-token");
        const long MatchId = 55;
        const int GuestSeat = 2;
        Match match = new Match
        {
            Id = MatchId,
            Participants = new[]
            {
                new MatchParticipant
                {
                    SeatNumber = GuestSeat,
                    IsGuest = true,
                    DisplayName = "Guest"
                }
            }
        };
        Matches.JoinMatchResult = new MatchResult<Match>(match);

        Service.JoinMatch(token, "ABC234");

        Assert.IsTrue(Sessions.FindGuest(token).Value!.OwnsMatchSeat(MatchId, GuestSeat));
    }

    [TestMethod]
    public void JoinMatch_GuestSessionWithUnavailableMatch_ReturnsRepositoryFailure()
    {
        string token = AddGuestSession("guest-token");
        Matches.JoinMatchResult = new MatchResult<Match>(MatchStatus.MatchCodeUnavailable);

        MatchResult<Match> result = Service.JoinMatch(token, "ABC234");

        Assert.AreEqual(MatchStatus.MatchCodeUnavailable, result.Status);
    }

    [TestMethod]
    public void JoinMatch_ValidSessionAndCode_NormalizesCodeAndRaisesMatchStarted()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        Match expectedMatch = new Match
        {
            Id = 55L
        };
        Matches.JoinMatchResult = new MatchResult<Match>(expectedMatch);
        Match? startedMatch = null;
        Service.MatchStarted += match => startedMatch = match;
        MatchStatus expectedStatus = MatchStatus.Success;
        string expectedNormalizedCode = "ABC234";

        MatchResult<Match> actualResult = Service.JoinMatch(token, " abc234 ");
        MatchStatus actualStatus = actualResult.Status;
        string actualCode = Matches.LastCode;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedNormalizedCode, actualCode);
        Assert.AreSame(expectedMatch, startedMatch);
    }

    [TestMethod]
    [DataRow(0L)]
    [DataRow(-2L)]
    public void CancelMatch_NonPositiveMatchId_ReturnsInvalidMatchIdWithoutRepositoryCall(
        long matchId)
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        MatchStatus expectedStatus = MatchStatus.InvalidMatchId;
        int expectedCallCount = 0;

        MatchStatus actualStatus = Service.CancelMatch(token, matchId);
        int actualCallCount = Matches.CancelMatchCalls;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedCallCount, actualCallCount);
    }

    [TestMethod]
    public void CancelWaitingForSession_WithTrackedMatch_CancelsAndReturnsMatchId()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        long expectedMatchId = 42L;
        Matches.CreateMatchResult = new MatchResult<Match>(new Match
        {
            Id = expectedMatchId
        });
        Service.CreateMatch(token, new MatchSettings());
        int expectedCount = 1;

        long[] actualCancelledIds = Service.CancelWaitingForSession(token);
        int actualCount = actualCancelledIds.Length;
        long actualMatchId = actualCancelledIds[0];

        Assert.AreEqual(expectedCount, actualCount);
        Assert.AreEqual(expectedMatchId, actualMatchId);
    }

    [TestMethod]
    public void CancelExpiredWaitingSessions_OnlyExpiredSession_CancelsExpiredAndKeepsActive()
    {
        string expiredToken = AddAuthenticatedSession(10L, "PlayerTen");
        long expectedCancelledId = 42L;
        Matches.CreateMatchResult = new MatchResult<Match>(new Match
        {
            Id = expectedCancelledId
        });
        Service.CreateMatch(expiredToken, new MatchSettings());
        Clock.UtcNow = Clock.UtcNow.AddHours(25);
        Sessions.ProcessConnectivityAndExpirations();
        string activeToken = AddAuthenticatedSession(20L, "PlayerTwenty");
        Matches.CreateMatchResult = new MatchResult<Match>(new Match
        {
            Id = 43L
        });
        Service.CreateMatch(activeToken, new MatchSettings());
        int expectedCount = 1;

        long[] actualCancelledIds = Service.CancelExpiredWaitingSessions();
        int actualCount = actualCancelledIds.Length;
        long actualCancelledId = actualCancelledIds[0];

        Assert.AreEqual(expectedCount, actualCount);
        Assert.AreEqual(expectedCancelledId, actualCancelledId);
    }

    [TestMethod]
    public void CancelWaitingForDisconnectedSession_WithTrackedMatch_CancelsAndAllowsNewMatch()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        long firstMatchId = 42L;
        long secondMatchId = 43L;
        Matches.CreateMatchResult = new MatchResult<Match>(new Match
        {
            Id = firstMatchId
        });
        Service.CreateMatch(token, new MatchSettings());

        long[] cancelledIds = Service.CancelWaitingForDisconnectedSession(token);
        Matches.CreateMatchResult = new MatchResult<Match>(new Match
        {
            Id = secondMatchId
        });
        MatchResult<Match> recreated = Service.CreateMatch(token, new MatchSettings());

        Assert.AreEqual(1, cancelledIds.Length);
        Assert.AreEqual(firstMatchId, cancelledIds[0]);
        Assert.AreEqual(MatchStatus.Success, recreated.Status);
        Assert.IsNotNull(recreated.Value);
        Assert.AreEqual(secondMatchId, recreated.Value.Id);
    }

    [TestMethod]
    public void CancelWaitingForDisconnectedSession_AfterJoinMatch_DoesNotCancelStartedMatch()
    {
        string creatorToken = AddAuthenticatedSession(10L, "PlayerTen");
        string opponentToken = AddAuthenticatedSession(20L, "PlayerTwenty");
        long matchId = 44L;
        Matches.CreateMatchResult = new MatchResult<Match>(new Match
        {
            Id = matchId
        });
        Service.CreateMatch(creatorToken, new MatchSettings());
        Matches.JoinMatchResult = new MatchResult<Match>(new Match
        {
            Id = matchId
        });
        Service.JoinMatch(opponentToken, "ABC234");
        int cancelCallsBeforeDisconnect = Matches.CancelMatchCalls;

        long[] cancelledIds = Service.CancelWaitingForDisconnectedSession(creatorToken);

        Assert.AreEqual(0, cancelledIds.Length);
        Assert.AreEqual(cancelCallsBeforeDisconnect, Matches.CancelMatchCalls);
    }
}
