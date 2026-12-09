using System;
using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.ServiceApi;
using ReversiGameSystem.Server.Tests.UnitTests.Application.GameplayMatchApplicationService;

namespace ReversiGameSystem.Server.Tests.IntegrationTests.Services;

[TestClass]
[TestCategory("Integration")]
public sealed class GameplayReconnectionIntegrationTests : GameplayMatchApplicationServiceTestBase
{
    private const long MatchId = 100;
    private const long CreatorAccountId = 10;
    private const long OpponentAccountId = 20;
    private const int CreatorSeat = 1;
    private const int OpponentSeat = 2;
    private const int TurnDurationSeconds = 20;
    private const string CreatorPresenceToken = "creator-presence-token";
    private const string OpponentPresenceToken = "opponent-presence-token";
    private static readonly TimeSpan RequiredReconnectionWindow = TimeSpan.FromSeconds(30);
    private readonly GameplayMatchPresence _presence;
    private readonly Match _match;

    public GameplayReconnectionIntegrationTests()
    {
        _presence = new GameplayMatchPresence(
            Clock,
            Service,
            NullLogger<GameplayMatchPresence>.Instance);
        _match = CreateTwoPlayerMatch(MatchId, CreatorAccountId, OpponentAccountId,
            TurnDurationSeconds);
        Service.TrackStartedMatch(_match);
    }

    [TestMethod]
    public void ProcessTurnTimeouts_ParticipantDisconnected_AppliesAutomaticMove()
    {
        DisconnectCreator();
        Clock.UtcNow = Clock.UtcNow.AddSeconds(TurnDurationSeconds);
        int expectedMoveCount = 1;

        Match[] actualUpdates = Service.ProcessTurnTimeouts();
        int actualMoveCount = actualUpdates.Single().Moves.Count;

        Assert.AreEqual(expectedMoveCount, actualMoveCount);
    }

    [TestMethod]
    public void ProcessTurnTimeouts_ParticipantDisconnected_AdvancesTurn()
    {
        DisconnectCreator();
        Clock.UtcNow = Clock.UtcNow.AddSeconds(TurnDurationSeconds);
        int expectedNextSeat = OpponentSeat;

        Match[] actualUpdates = Service.ProcessTurnTimeouts();
        int? actualNextSeat = actualUpdates.Single().CurrentTurnSeatNumber;

        Assert.AreEqual(expectedNextSeat, actualNextSeat);
    }

    [TestMethod]
    public void ForfeitDisconnectedParticipant_ExpiredPresence_FinishesMatch()
    {
        DisconnectCreator();
        Clock.UtcNow = Clock.UtcNow.Add(RequiredReconnectionWindow);
        (long MatchId, int SeatNumber) expiredSeat =
            _presence.CollectExpiredReconnections().Single();
        string expectedState = "Inconclusive";

        MatchResult<Match> actualForfeit = Service.ForfeitDisconnectedParticipant(
            expiredSeat.MatchId, expiredSeat.SeatNumber);
        string? actualState = actualForfeit.Value?.State;

        Assert.AreEqual(expectedState, actualState);
    }

    [TestMethod]
    public void ForfeitDisconnectedParticipant_ExpiredPresence_RecordsAbandonment()
    {
        DisconnectCreator();
        Clock.UtcNow = Clock.UtcNow.Add(RequiredReconnectionWindow);
        (long MatchId, int SeatNumber) expiredSeat =
            _presence.CollectExpiredReconnections().Single();
        string expectedReason = "CONNECTION_LOST";

        MatchResult<Match> actualForfeit = Service.ForfeitDisconnectedParticipant(
            expiredSeat.MatchId, expiredSeat.SeatNumber);
        string? actualReason = actualForfeit.Value?.EndReason;

        Assert.AreEqual(expectedReason, actualReason);
    }

    [TestMethod]
    public void ForfeitDisconnectedParticipant_ExpiredPresence_AwardsOpponentVictory()
    {
        DisconnectCreator();
        Clock.UtcNow = Clock.UtcNow.Add(RequiredReconnectionWindow);
        (long MatchId, int SeatNumber) expiredSeat =
            _presence.CollectExpiredReconnections().Single();
        int? expectedWinnerSeat = null;

        MatchResult<Match> actualForfeit = Service.ForfeitDisconnectedParticipant(
            expiredSeat.MatchId, expiredSeat.SeatNumber);
        int? actualWinnerSeat = actualForfeit.Value?.WinnerSeatNumber;

        Assert.AreEqual(expectedWinnerSeat, actualWinnerSeat);
    }

    private void DisconnectCreator()
    {
        _presence.RegisterConnection(_match, CreatorSeat, CreatorPresenceToken);
        _presence.RegisterConnection(_match, OpponentSeat, OpponentPresenceToken);
        _presence.RemoveConnection(CreatorPresenceToken, MatchId, (_, _) => false);
    }
}
