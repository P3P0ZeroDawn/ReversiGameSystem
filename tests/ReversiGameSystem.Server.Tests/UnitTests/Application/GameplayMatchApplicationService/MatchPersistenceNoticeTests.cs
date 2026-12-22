using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.Domain.Matches;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.GameplayMatchApplicationService;

[TestClass]
[TestCategory("Unit")]
public sealed class MatchPersistenceNoticeTests : GameplayMatchApplicationServiceTestBase
{
    private const long MatchId = 100L;
    private const long PlayerAccountId = 10L;
    private const int WhitePieceIndex = 1;
    private const int BlackPieceIndex = 2;
    private const int EmptyCorner = 0;
    private const int RetryIntervalSeconds = 5;

    [TestMethod]
    public void ForfeitMatch_SaveFails_ReturnsPendingPersistence()
    {
        string token = AddAuthenticatedSession(PlayerAccountId, "PlayerOne");
        Service.TrackStartedMatch(CreateTwoPlayerMatch(MatchId));
        Matches.SynchronizeMatchResult = false;

        MatchResult<Match> result = Service.ForfeitMatch(token, MatchId);

        Assert.IsTrue(result.Value?.IsPersistencePending);
    }

    [TestMethod]
    public void ForfeitMatch_SaveSucceeds_ReturnsConclusionWithoutWarning()
    {
        string token = AddAuthenticatedSession(PlayerAccountId, "PlayerOne");
        Service.TrackStartedMatch(CreateTwoPlayerMatch(MatchId));

        MatchResult<Match> result = Service.ForfeitMatch(token, MatchId);

        Assert.IsFalse(result.Value?.IsPersistencePending);
    }

    [TestMethod]
    public void SynchronizePendingMatches_FailedSave_KeepsConclusionPending()
    {
        string token = AddAuthenticatedSession(PlayerAccountId, "PlayerOne");
        Match match = CreateTwoPlayerMatch(MatchId);
        Service.TrackStartedMatch(match);
        Matches.SynchronizeMatchResult = false;
        Service.ForfeitMatch(token, MatchId);

        Service.SynchronizePendingMatches();

        Assert.IsTrue(match.IsPersistencePending);
    }

    [TestMethod]
    public void SynchronizePendingMatches_ConfirmedSave_ClearsPendingPersistence()
    {
        string token = AddAuthenticatedSession(PlayerAccountId, "PlayerOne");
        Match match = CreateTwoPlayerMatch(MatchId);
        Service.TrackStartedMatch(match);
        Service.ForfeitMatch(token, MatchId);

        Service.SynchronizePendingMatches();

        Assert.IsFalse(match.IsPersistencePending);
    }

    [TestMethod]
    public void SynchronizePendingMatches_StorageRecovers_ClearsPendingPersistence()
    {
        string token = AddAuthenticatedSession(PlayerAccountId, "PlayerOne");
        Match match = CreateTwoPlayerMatch(MatchId);
        Service.TrackStartedMatch(match);
        Matches.SynchronizeMatchResult = false;
        Service.ForfeitMatch(token, MatchId);
        Matches.SynchronizeMatchResult = true;
        Clock.UtcNow = Clock.UtcNow.AddSeconds(RetryIntervalSeconds);

        Service.SynchronizePendingMatches();

        Assert.IsFalse(match.IsPersistencePending);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void PlacePiece_FinalLegalMove_ReportsActualPersistence(bool storageAvailable)
    {
        string token = AddAuthenticatedSession(PlayerAccountId, "PlayerOne");
        Match match = CreateTwoPlayerMatch(MatchId);
        Service.TrackStartedMatch(match);
        match.Board = new int[ReversiEngine.CellCount];
        match.Board[WhitePieceIndex] = ReversiEngine.White;
        match.Board[BlackPieceIndex] = ReversiEngine.Black;
        MatchPlacement placement = new MatchPlacement(
            MatchId, match.MatchStateVersion, EmptyCorner, EmptyCorner);
        Matches.SynchronizeMatchResult = storageAvailable;

        MatchResult<Match> result = Service.PlacePiece(token, placement);

        Assert.AreEqual(!storageAvailable, result.Value?.IsPersistencePending);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ProcessTurnTimeouts_InactivityConclusion_ReportsActualPersistence(
        bool storageAvailable)
    {
        Match match = CreateTwoPlayerMatch(MatchId);
        Service.TrackStartedMatch(match);
        match.Participants[0].ConsecutiveTimeoutCount = 2;
        Clock.UtcNow = Clock.UtcNow.AddSeconds(match.TurnDurationSeconds);
        Matches.SynchronizeMatchResult = storageAvailable;

        Match[] transitions = Service.ProcessTurnTimeouts();

        Assert.AreEqual(!storageAvailable, transitions[0].IsPersistencePending);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ForfeitDisconnectedParticipant_ConnectionLost_ReportsActualPersistence(
        bool storageAvailable)
    {
        Match match = CreateTwoPlayerMatch(MatchId);
        Service.TrackStartedMatch(match);
        int disconnectedSeat = match.Participants[0].SeatNumber;
        Matches.SynchronizeMatchResult = storageAvailable;

        MatchResult<Match> result = Service.ForfeitDisconnectedParticipant(
            MatchId,
            disconnectedSeat);

        Assert.AreEqual(!storageAvailable, result.Value?.IsPersistencePending);
    }
}
