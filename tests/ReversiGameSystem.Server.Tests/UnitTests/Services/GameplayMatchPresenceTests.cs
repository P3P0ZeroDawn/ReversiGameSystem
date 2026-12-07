using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.ServiceApi;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests.Services;

[TestClass]
[TestCategory("Unit")]
public sealed class GameplayMatchPresenceTests
{
    private const long MatchId = 100;
    private const int CreatorSeat = 1;
    private const int OpponentSeat = 2;
    private const string CreatorToken = "creator-presence-token";
    private const string OpponentToken = "opponent-presence-token";
    private const string ReplacementCreatorToken = "replacement-creator-token";
    private static readonly TimeSpan RequiredReconnectionWindow = TimeSpan.FromSeconds(30);
    private readonly UtcClockStub _clock = new UtcClockStub();
    private readonly GameplayMatchApplicationService _applicationService;
    private readonly GameplayMatchPresence _presence;
    private readonly Match _match = new Match
    {
        Id = MatchId,
        State = "InProgress",
        Participants = new[]
        {
            new MatchParticipant { SeatNumber = CreatorSeat },
            new MatchParticipant { SeatNumber = OpponentSeat }
        }
    };

    public GameplayMatchPresenceTests()
    {
        SessionStore sessions = new SessionStore(_clock, NullLogger<SessionStore>.Instance);
        _applicationService = new GameplayMatchApplicationService(
            sessions,
            new GameplayRepositoryStub(),
            _clock,
            NullLogger<GameplayMatchApplicationService>.Instance);
        _applicationService.TrackStartedMatch(_match);
        _presence = new GameplayMatchPresence(
            _clock,
            _applicationService,
            NullLogger<GameplayMatchPresence>.Instance);
    }

    [TestMethod]
    public void Constructor_NullLogger_ThrowsArgumentNullException()
    {
        Action createPresence = () => _ = new GameplayMatchPresence(
            _clock,
            _applicationService,
            null!);

        Assert.ThrowsExactly<ArgumentNullException>(createPresence);
    }

    [TestMethod]
    public void Constructor_NullApplicationService_ThrowsArgumentNullException()
    {
        Action createPresence = () => _ = new GameplayMatchPresence(
            _clock,
            null!,
            NullLogger<GameplayMatchPresence>.Instance);

        Assert.ThrowsExactly<ArgumentNullException>(createPresence);
    }

    [TestMethod]
    public void Constructor_NullClock_ThrowsArgumentNullException()
    {
        Action createPresence = () => _ = new GameplayMatchPresence(
            null!,
            _applicationService,
            NullLogger<GameplayMatchPresence>.Instance);

        Assert.ThrowsExactly<ArgumentNullException>(createPresence);
    }

    [TestMethod]
    public void RegisterConnection_FirstConnection_MarksOnlyCreatorConnected()
    {
        KeyValuePair<int, bool>[] expectedSeats =
        {
            new KeyValuePair<int, bool>(CreatorSeat, true),
            new KeyValuePair<int, bool>(OpponentSeat, false)
        };

        MatchConnectionState actualConnection =
            _presence.RegisterConnection(_match, CreatorSeat, CreatorToken);

        Assert.AreSequenceEqual(expectedSeats, actualConnection.Seats);
    }

    [TestMethod]
    public void RemoveConnection_ActiveSubscriptionRemains_ReturnsEmpty()
    {
        _presence.RegisterConnection(_match, CreatorSeat, CreatorToken);

        KeyValuePair<int, bool>[] actualSnapshot =
            _presence.RemoveConnection(CreatorToken, MatchId, (_, _) => true);

        Assert.IsEmpty(actualSnapshot);
    }

    [TestMethod]
    public void RemoveConnection_UntrackedMatch_ReturnsEmpty()
    {
        KeyValuePair<int, bool>[] actualSnapshot =
            _presence.RemoveConnection(CreatorToken, MatchId, (_, _) => false);

        Assert.IsEmpty(actualSnapshot);
    }

    [TestMethod]
    public void RemoveConnection_FinishedMatch_DoesNotStartReconnectionWindow()
    {
        _presence.RegisterConnection(_match, CreatorSeat, CreatorToken);
        _match.State = "Finished";

        KeyValuePair<int, bool>[] actualSnapshot =
            _presence.RemoveConnection(CreatorToken, MatchId, (_, _) => false);
        _clock.UtcNow = _clock.UtcNow.Add(RequiredReconnectionWindow);

        Assert.IsEmpty(actualSnapshot);
        Assert.IsEmpty(_presence.CollectExpiredReconnections());
    }

    [TestMethod]
    public void RemoveConnection_UnknownSessionInTrackedMatch_ReturnsEmpty()
    {
        _presence.RegisterConnection(_match, CreatorSeat, CreatorToken);

        KeyValuePair<int, bool>[] actualSnapshot =
            _presence.RemoveConnection(OpponentToken, MatchId, (_, _) => false);

        Assert.IsEmpty(actualSnapshot);
    }

    [TestMethod]
    public void RemoveConnection_AnotherConnectionRemains_ReturnsEmpty()
    {
        _presence.RegisterConnection(_match, CreatorSeat, CreatorToken);
        _presence.RegisterConnection(_match, CreatorSeat, ReplacementCreatorToken);

        KeyValuePair<int, bool>[] actualSnapshot =
            _presence.RemoveConnection(CreatorToken, MatchId, (_, _) => false);

        Assert.IsEmpty(actualSnapshot);
    }

    [TestMethod]
    public void RemoveConnection_AlreadyDisconnectedSession_ReturnsEmpty()
    {
        DisconnectCreator();

        KeyValuePair<int, bool>[] actualSnapshot =
            _presence.RemoveConnection(CreatorToken, MatchId, (_, _) => false);

        Assert.IsEmpty(actualSnapshot);
    }

    [TestMethod]
    public void RemoveConnection_LastCreatorConnection_MarksCreatorDisconnected()
    {
        _presence.RegisterConnection(_match, CreatorSeat, CreatorToken);
        _presence.RegisterConnection(_match, OpponentSeat, OpponentToken);
        KeyValuePair<int, bool>[] expectedSeats =
        {
            new KeyValuePair<int, bool>(CreatorSeat, false),
            new KeyValuePair<int, bool>(OpponentSeat, true)
        };

        KeyValuePair<int, bool>[] actualSeats =
            _presence.RemoveConnection(CreatorToken, MatchId, (_, _) => false);

        Assert.AreSequenceEqual(expectedSeats, actualSeats);
    }

    [TestMethod]
    public void CollectExpiredReconnections_WithoutDisconnectedSeats_ReturnsEmpty()
    {
        (long MatchId, int SeatNumber)[] actualExpired = _presence.CollectExpiredReconnections();

        Assert.IsEmpty(actualExpired);
    }

    [TestMethod]
    public void CollectExpiredReconnections_JustBeforeDeadline_ReturnsEmpty()
    {
        DisconnectCreator();
        _clock.UtcNow = _clock.UtcNow.Add(RequiredReconnectionWindow).AddTicks(-1);

        (long MatchId, int SeatNumber)[] actualExpired = _presence.CollectExpiredReconnections();

        Assert.IsEmpty(actualExpired);
    }

    [TestMethod]
    [DataRow(0L)]
    [DataRow(1L)]
    public void CollectExpiredReconnections_AtOrAfterDeadline_ReturnsDisconnectedSeat(
        long ticksAfterDeadline)
    {
        DisconnectCreator();
        _clock.UtcNow = _clock.UtcNow.Add(RequiredReconnectionWindow).AddTicks(ticksAfterDeadline);
        (long MatchId, int SeatNumber)[] expectedExpired = { (MatchId, CreatorSeat) };

        (long MatchId, int SeatNumber)[] actualExpired = _presence.CollectExpiredReconnections();

        Assert.AreSequenceEqual(expectedExpired, actualExpired);
    }

    [TestMethod]
    public void RegisterConnection_JustBeforeDeadline_RecognizesReconnection()
    {
        DisconnectCreator();
        _clock.UtcNow = _clock.UtcNow.Add(RequiredReconnectionWindow).AddTicks(-1);

        MatchConnectionState actualConnection =
            _presence.RegisterConnection(_match, CreatorSeat, ReplacementCreatorToken);
        MatchConnectionStatus actualStatus = actualConnection.Status;

        Assert.AreEqual(MatchConnectionStatus.Reconnected, actualStatus);
    }

    [TestMethod]
    [DataRow(0L)]
    [DataRow(1L)]
    public void RegisterConnection_AtOrAfterDeadline_RejectsReconnection(long ticksAfterDeadline)
    {
        DisconnectCreator();
        _clock.UtcNow = _clock.UtcNow.Add(RequiredReconnectionWindow).AddTicks(ticksAfterDeadline);

        MatchConnectionState actualConnection =
            _presence.RegisterConnection(_match, CreatorSeat, ReplacementCreatorToken);

        Assert.AreEqual(MatchConnectionStatus.ReconnectionExpired, actualConnection.Status);
    }

    [TestMethod]
    public void CollectExpiredReconnections_ReconnectedBeforeDeadline_DoesNotExpireSeat()
    {
        DisconnectCreator();
        _clock.UtcNow = _clock.UtcNow.Add(RequiredReconnectionWindow).AddTicks(-1);
        _presence.RegisterConnection(_match, CreatorSeat, ReplacementCreatorToken);
        _clock.UtcNow = _clock.UtcNow.AddTicks(1);

        (long MatchId, int SeatNumber)[] actualExpired = _presence.CollectExpiredReconnections();

        Assert.IsEmpty(actualExpired);
    }

    [TestMethod]
    public void CollectExpiredReconnections_DeadlineNotProcessed_KeepsSeatPending()
    {
        DisconnectCreator();
        _clock.UtcNow = _clock.UtcNow.Add(RequiredReconnectionWindow);
        _presence.CollectExpiredReconnections();

        (long MatchId, int SeatNumber)[] expectedExpired = { (MatchId, CreatorSeat) };

        (long MatchId, int SeatNumber)[] actualExpired = _presence.CollectExpiredReconnections();

        Assert.AreSequenceEqual(expectedExpired, actualExpired);
    }

    [TestMethod]
    public void RegisterConnection_DeadlineCollectedButNotProcessed_RejectsReconnection()
    {
        DisconnectCreator();
        _clock.UtcNow = _clock.UtcNow.Add(RequiredReconnectionWindow);
        _presence.CollectExpiredReconnections();

        MatchConnectionState actualConnection =
            _presence.RegisterConnection(_match, CreatorSeat, ReplacementCreatorToken);

        Assert.AreEqual(MatchConnectionStatus.ReconnectionExpired, actualConnection.Status);
    }

    [TestMethod]
    public void RemoveProcessedReconnection_ProcessedDeadline_DoesNotRepeatSeat()
    {
        DisconnectCreator();
        _clock.UtcNow = _clock.UtcNow.Add(RequiredReconnectionWindow);
        _presence.CollectExpiredReconnections();

        _presence.RemoveProcessedReconnection(MatchId, CreatorSeat);
        (long MatchId, int SeatNumber)[] actualExpired = _presence.CollectExpiredReconnections();

        Assert.IsEmpty(actualExpired);
    }

    [TestMethod]
    public void RemoveProcessedReconnection_BothSeatsExpired_PreservesOtherSeat()
    {
        DisconnectCreator();
        _presence.RemoveConnection(OpponentToken, MatchId, (_, _) => false);
        _clock.UtcNow = _clock.UtcNow.Add(RequiredReconnectionWindow);
        (long MatchId, int SeatNumber)[] expectedExpired = { (MatchId, OpponentSeat) };

        _presence.RemoveProcessedReconnection(MatchId, CreatorSeat);
        (long MatchId, int SeatNumber)[] actualExpired = _presence.CollectExpiredReconnections();

        Assert.AreSequenceEqual(expectedExpired, actualExpired);
    }

    [TestMethod]
    public void CollectExpiredReconnections_AnotherConnectionRemains_DoesNotExpireSeat()
    {
        _presence.RegisterConnection(_match, CreatorSeat, CreatorToken);
        _presence.RegisterConnection(_match, CreatorSeat, ReplacementCreatorToken);
        _presence.RemoveConnection(CreatorToken, MatchId, (_, _) => false);
        _clock.UtcNow = _clock.UtcNow.Add(RequiredReconnectionWindow);

        (long MatchId, int SeatNumber)[] actualExpired = _presence.CollectExpiredReconnections();

        Assert.IsEmpty(actualExpired);
    }

    [TestMethod]
    public void CollectExpiredReconnections_SubscriptionRemains_DoesNotExpireSeat()
    {
        _presence.RegisterConnection(_match, CreatorSeat, CreatorToken);
        _presence.RemoveConnection(CreatorToken, MatchId, (_, _) => true);
        _clock.UtcNow = _clock.UtcNow.Add(RequiredReconnectionWindow);

        (long MatchId, int SeatNumber)[] actualExpired = _presence.CollectExpiredReconnections();

        Assert.IsEmpty(actualExpired);
    }

    [TestMethod]
    public void CollectExpiredReconnections_BothSeatsDisconnected_OrdersSeatsByDeadline()
    {
        DisconnectCreator();
        _clock.UtcNow = _clock.UtcNow.AddTicks(1);
        _presence.RemoveConnection(OpponentToken, MatchId, (_, _) => false);
        _clock.UtcNow = _clock.UtcNow.Add(RequiredReconnectionWindow);
        (long MatchId, int SeatNumber)[] expectedExpired =
        {
            (MatchId, CreatorSeat), (MatchId, OpponentSeat)
        };

        (long MatchId, int SeatNumber)[] actualExpired = _presence.CollectExpiredReconnections();

        Assert.AreSequenceEqual(expectedExpired, actualExpired);
    }

    private void DisconnectCreator()
    {
        _presence.RegisterConnection(_match, CreatorSeat, CreatorToken);
        _presence.RegisterConnection(_match, OpponentSeat, OpponentToken);
        _presence.RemoveConnection(CreatorToken, MatchId, (_, _) => false);
    }
}
