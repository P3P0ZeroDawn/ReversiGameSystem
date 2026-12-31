using System;
using System.Data.Entity.Infrastructure;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.Domain.Matches;
using ReversiGameSystem.Server.Persistence.Matches;
using ReversiGameSystem.Server.Persistence.Model;

namespace ReversiGameSystem.Server.Tests.IntegrationTests.Repository;

[TestClass]
[DoNotParallelize]
[TestCategory("Integration")]
[TestCategory("Database")]
public sealed class MatchRepositoryIntegrationTests : RepositoryIntegrationTestBase
{
    private const string CreatorUsername = "matchCreator";
    private const string CreatorEmail = "creator@example.com";
    private const string OpponentUsername = "matchOpponent";
    private const string OpponentEmail = "opponent@example.com";
    private const string RivalUsername = "matchRival";
    private const string RivalEmail = "rival@example.com";
    private const string WaitingStatusCode = "WAITING";
    private const string InProgressStatusCode = "IN_PROGRESS";
    private const int ChangedTurnDurationSeconds = 60;

    private static LocalDbTestDatabase? _database;

    public TestContext TestContext { get; set; } = null!;

    [ClassInitialize]
    public static void ClassInitialize(TestContext context)
    {
        _database = InitializeDatabase();
    }

    [ClassCleanup]
    public static void ClassCleanup()
    {
        CleanupDatabase(_database);
    }

    [TestInitialize]
    public void TestInitialize()
    {
        _database?.ResetMutableTables();
    }

    [TestMethod]
    [DataRow(MatchEndReasons.Abandonment)]
    [DataRow(MatchEndReasons.Inactivity)]
    [DataRow(MatchEndReasons.NoLegalMoves)]
    public void LoadMatch_PersistedConclusion_PreservesVersionForEndReason(string endReason)
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match match = CreateSystemMatch(repository, creatorId);
        if (endReason == MatchEndReasons.Abandonment)
        {
            GameplayMatchRules.ForfeitByParticipant(match, ReversiEngine.Black, DateTime.UtcNow);
        }
        else
        {
            while (match.State == MatchStates.InProgress)
            {
                if (match.Participants.Single(player =>
                    player.SeatNumber == match.CurrentTurnSeatNumber).IsSystem)
                {
                    PlayLegalTurn(match, match.CurrentTurnSeatNumber!.Value);
                }
                else if (endReason == MatchEndReasons.Inactivity)
                {
                    DateTime deadline = match.TurnStartedAtUtc!.Value
                        .AddSeconds(match.TurnDurationSeconds);
                    GameplayMatchRules.ApplyTimeoutIfExpired(match, deadline);
                }
                else
                {
                    PlayLegalTurn(match, match.CurrentTurnSeatNumber!.Value);
                }
            }
        }
        long expectedVersion = match.MatchStateVersion;
        repository.SynchronizeMatch(match);

        Match restored = repository.LoadMatch(match.Id).Value
            ?? throw new InvalidOperationException("The concluded match could not be reloaded.");

        Assert.AreEqual(expectedVersion, restored.MatchStateVersion);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void GetMatchState_PersistedDisconnectionConclusion_PreservesFinalVersion(bool playMove)
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match match = CreateSystemMatch(repository, creatorId);
        TestUtcClock clock = new TestUtcClock();
        SessionStore sessions = new SessionStore(clock, NullLogger<SessionStore>.Instance);
        string token = TestSessionHelper.CreateSession(sessions, creatorId,
            CreatorUsername).SessionToken;
        GameplayMatchApplicationService service = new GameplayMatchApplicationService(
            sessions, repository, clock, NullLogger<GameplayMatchApplicationService>.Instance);
        service.TrackStartedMatch(match);
        if (playMove)
        {
            PlayLegalTurn(match);
            clock.UtcNow = match.LastMove!.PlayedAtUtc.AddSeconds(1);
        }
        Match conclusion = service.ForfeitDisconnectedParticipant(match.Id,
            ReversiEngine.Black).Value
            ?? throw new InvalidOperationException("The disconnection did not conclude the match.");
        long expectedVersion = conclusion.MatchStateVersion;
        match.MatchStateVersion = long.MaxValue;

        Match restored = service.GetMatchState(token, match.Id).Value
            ?? throw new InvalidOperationException("The concluded match could not be reloaded.");

        Assert.AreEqual((Version: expectedVersion, State: MatchStates.Inconclusive),
            (Version: restored.MatchStateVersion, State: restored.State));
    }

    [TestMethod]
    public void CreateMatch_ValidSettings_PersistsWaitingMatchAndCreatorSeat()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchPlayer creator = CreatePlayer(creatorId, CreatorUsername);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        DateTime nowUtc = new DateTime(2026, 11, 2, 14, 0, 0, DateTimeKind.Utc);
        MatchStatus expectedStatus = MatchStatus.Success;
        int expectedParticipantCount = 1;

        MatchResult<Match> actualResult = repository.CreateMatch(
            creator,
            new MatchSettings(),
            nowUtc);

        Assert.AreEqual(expectedStatus, actualResult.Status);
        Assert.IsNotNull(actualResult.Value);
        using ReversiGameSystemEntities verificationContext = CreateFreshContext();
        GameMatch actualPersistedMatch = verificationContext.GameMatch
            .Single(match => match.matchId == actualResult.Value.Id);
        int actualParticipantCount = verificationContext.MatchParticipant
            .Count(participant => participant.matchId == actualPersistedMatch.matchId);
        Assert.AreEqual(WaitingStatusCode, actualPersistedMatch.statusCode);
        Assert.AreEqual(expectedParticipantCount, actualParticipantCount);
    }

    [TestMethod]
    public void GetAvailableMatches_PublicWaitingMatch_ExcludesCreatorAndIncludesOtherPlayers()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        long opponentId = SeedAccount(OpponentUsername, OpponentEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        MatchResult<Match> created = repository.CreateMatch(
            CreatePlayer(creatorId, CreatorUsername),
            new MatchSettings(),
            DateTime.UtcNow);
        int expectedCreatorMatchCount = 0;
        int expectedOpponentMatchCount = 1;
        long? expectedMatchId = created.Value?.Id;

        MatchResult<Match[]> actualCreatorList = repository.GetAvailableMatches(CreatePlayer(
            creatorId, CreatorUsername));
        MatchResult<Match[]> actualOpponentList = repository.GetAvailableMatches(CreatePlayer(
            opponentId, OpponentUsername));

        Assert.AreEqual(expectedCreatorMatchCount, actualCreatorList.Value?.Length);
        Assert.AreEqual(expectedOpponentMatchCount, actualOpponentList.Value?.Length);
        Assert.AreEqual(expectedMatchId, actualOpponentList.Value?[0].Id);
    }

    [TestMethod]
    public void JoinMatch_CreatorUsesOwnCode_RejectsOwnMatch()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchPlayer creator = CreatePlayer(creatorId, CreatorUsername);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match match = repository.CreateMatch(creator, new MatchSettings(), DateTime.UtcNow).Value!;
        MatchStatus expectedStatus = MatchStatus.CannotJoinOwnMatch;

        MatchStatus actualStatus = repository.JoinMatch(
            creator, match.Code!, DateTime.UtcNow).Status;

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public void ChangeTurnDuration_StartedMatch_RejectsAndPreservesDuration()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchPlayer creator = CreatePlayer(creatorId, CreatorUsername);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match match = CreateSystemMatch(repository, creatorId);
        int expectedDuration = match.TurnDurationSeconds;
        MatchStatus expectedStatus = MatchStatus.MatchNotWaiting;

        MatchStatus actualStatus = repository.ChangeTurnDuration(
            creator, match.Id, ChangedTurnDurationSeconds).Status;
        using ReversiGameSystemEntities verification = CreateFreshContext();
        int actualDuration = verification.GameMatch.Single(game => game.matchId == match.Id)
            .turnDurationSeconds;

        Assert.AreEqual((expectedStatus, expectedDuration), (actualStatus, actualDuration));
    }

    [TestMethod]
    public void ChangeTurnDuration_NonCreator_RejectsAndPreservesDuration()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        long opponentId = SeedAccount(OpponentUsername, OpponentEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match match = repository.CreateMatch(CreatePlayer(creatorId, CreatorUsername),
            new MatchSettings(), DateTime.UtcNow).Value
            ?? throw new InvalidOperationException("The waiting match could not be created.");
        int expectedDuration = match.TurnDurationSeconds;
        MatchStatus expectedStatus = MatchStatus.Unauthorized;

        MatchStatus actualStatus = repository.ChangeTurnDuration(
            CreatePlayer(opponentId, OpponentUsername), match.Id, ChangedTurnDurationSeconds)
            .Status;
        using ReversiGameSystemEntities verification = CreateFreshContext();
        int actualDuration = verification.GameMatch.Single(game => game.matchId == match.Id)
            .turnDurationSeconds;

        Assert.AreEqual((expectedStatus, expectedDuration), (actualStatus, actualDuration));
    }

    [TestMethod]
    public void ChangeTurnDuration_DatabaseRejectsUpdate_PreservesPreviousDuration()
    {
        const string CreateTrigger = "CREATE TRIGGER dbo.RejectMatchDuration ON dbo.GameMatch "
            + "AFTER UPDATE AS BEGIN THROW 51000, 'Rejected test duration update.', 1; END";
        const string DropTrigger = "DROP TRIGGER dbo.RejectMatchDuration";
        const int AlternativeDurationSeconds = 60;
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchPlayer creator = CreatePlayer(creatorId, CreatorUsername);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match match = repository.CreateMatch(creator, new MatchSettings(), DateTime.UtcNow).Value!;
        int expectedDuration = match.TurnDurationSeconds;
        using ReversiGameSystemEntities context = CreateFreshContext();
        context.Database.ExecuteSqlCommand(CreateTrigger);
        try
        {
            Assert.Throws<DbUpdateException>(() => repository.ChangeTurnDuration(
                creator, match.Id, AlternativeDurationSeconds));

            using ReversiGameSystemEntities verification = CreateFreshContext();
            int actualDuration = verification.GameMatch.Single(game => game.matchId == match.Id)
                .turnDurationSeconds;
            Assert.AreEqual(expectedDuration, actualDuration);
        }
        finally
        {
            context.Database.ExecuteSqlCommand(DropTrigger);
        }
    }

    [TestMethod]
    public void JoinMatch_DatabaseRejectsSecondParticipant_PreservesWaitingMatch()
    {
        const string CreateTrigger = "CREATE TRIGGER dbo.RejectSecondParticipant "
            + "ON dbo.MatchParticipant "
            + "AFTER INSERT AS BEGIN THROW 51000, 'Rejected test second participant.', 1; END";
        const string DropTrigger = "DROP TRIGGER dbo.RejectSecondParticipant";
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        long opponentId = SeedAccount(OpponentUsername, OpponentEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match match = repository.CreateMatch(CreatePlayer(creatorId, CreatorUsername),
            new MatchSettings(), DateTime.UtcNow).Value!;
        using ReversiGameSystemEntities context = CreateFreshContext();
        context.Database.ExecuteSqlCommand(CreateTrigger);
        try
        {
            Assert.Throws<DbUpdateException>(() => repository.JoinMatch(
                CreatePlayer(opponentId, OpponentUsername), match.Code!, DateTime.UtcNow));

            using ReversiGameSystemEntities verification = CreateFreshContext();
            bool actualWaitingMatch = verification.GameMatch.Any(game => game.matchId == match.Id
                && game.statusCode == WaitingStatusCode && game.startedAtUtc == null
                && game.currentTurnSeatNumber == null && !game.countsTowardStatistics
                && game.MatchParticipant1.Count == 1);
            Assert.IsTrue(actualWaitingMatch);
        }
        finally
        {
            context.Database.ExecuteSqlCommand(DropTrigger);
        }
    }

    [TestMethod]
    public void SynchronizeMatch_DatabaseRejectsAbandonmentResults_RollsBackConclusion()
    {
        const string CreateTrigger = "CREATE TRIGGER dbo.RejectAbandonmentResult "
            + "ON dbo.MatchParticipant "
            + "AFTER UPDATE AS BEGIN THROW 51000, 'Rejected test abandonment result.', 1; END";
        const string DropTrigger = "DROP TRIGGER dbo.RejectAbandonmentResult";
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match match = CreateSystemMatch(repository, creatorId);
        GameplayMatchRules.ForfeitByParticipant(match, ReversiEngine.Black, DateTime.UtcNow);
        using ReversiGameSystemEntities context = CreateFreshContext();
        context.Database.ExecuteSqlCommand(CreateTrigger);
        try
        {
            bool actualSynchronized = repository.SynchronizeMatch(match);

            Assert.IsFalse(actualSynchronized);
            using ReversiGameSystemEntities verification = CreateFreshContext();
            bool actualUnfinishedMatch = verification.GameMatch.Any(game => game.matchId == match.Id
                && game.statusCode == InProgressStatusCode && game.endReasonCode == null
                && game.endedAtUtc == null
                && game.MatchParticipant1.All(participant => participant.resultCode == null));
            Assert.IsTrue(actualUnfinishedMatch);
        }
        finally
        {
            context.Database.ExecuteSqlCommand(DropTrigger);
        }
    }

    [TestMethod]
    public void JoinMatch_TwoRegisteredPlayers_EnablesStatistics()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        long opponentId = SeedAccount(OpponentUsername, OpponentEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        MatchResult<Match> created = repository.CreateMatch(
            CreatePlayer(creatorId, CreatorUsername), new MatchSettings(), DateTime.UtcNow);
        Assert.IsNotNull(created.Value);
        Assert.IsNotNull(created.Value.Code);

        MatchResult<Match> joined = repository.JoinMatch(
            CreatePlayer(opponentId, OpponentUsername), created.Value.Code, DateTime.UtcNow);

        Assert.AreEqual(MatchStatus.Success, joined.Status);
        Assert.IsNotNull(joined.Value);
        Assert.IsTrue(joined.Value.CountsTowardStatistics);
        using ReversiGameSystemEntities context = CreateFreshContext();
        Assert.IsTrue(context.GameMatch.Single(
            match => match.matchId == created.Value.Id).countsTowardStatistics);
    }

    [TestMethod]
    [DataRow("FINISHED", "REGISTERED", "LOSS", false, true)]
    [DataRow("FINISHED", "SYSTEM", "LOSS", true, false)]
    [DataRow("FINISHED", "GUEST", "LOSS", true, false)]
    [DataRow("FINISHED", "REGISTERED", "", true, false)]
    [DataRow("FINISHED", "REGISTERED", "WIN", true, false)]
    [DataRow("CANCELLED", "REGISTERED", "LOSS", true, false)]
    [DataRow("IN_PROGRESS", "REGISTERED", "LOSS", true, true)]
    [DataRow("IN_PROGRESS", "REGISTERED", "LOSS", false, false)]
    public void StatisticsMigration_HistoricalParticipants_PreservesEligibleResults(
        string status, string participantType, string opponentResult,
        bool originalEligibility, bool expectedEligibility)
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        long opponentId = SeedAccount(OpponentUsername, OpponentEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        MatchResult<Match> created = repository.CreateMatch(
            CreatePlayer(creatorId, CreatorUsername), new MatchSettings(), DateTime.UtcNow);
        Assert.IsNotNull(created.Value);
        Assert.IsNotNull(created.Value.Code);
        repository.JoinMatch(CreatePlayer(opponentId, OpponentUsername),
            created.Value.Code, DateTime.UtcNow);
        using ReversiGameSystemEntities context = CreateFreshContext();
        context.Database.ExecuteSqlCommand(
            "UPDATE dbo.GameMatch SET statusCode = @p0, endedAtUtc = SYSUTCDATETIME(), "
            + "countsTowardStatistics = @p1 WHERE matchId = @p2; "
            + "UPDATE dbo.MatchParticipant SET finalPieceCount = 32, resultCode = 'WIN' "
            + "WHERE matchId = @p2; "
            + "UPDATE dbo.MatchParticipant SET participantTypeCode = @p3, "
            + "resultCode = NULLIF(@p4, ''), accountId = CASE "
            + "WHEN @p3 = 'REGISTERED' THEN accountId ELSE NULL END "
            + "WHERE matchId = @p2 AND seatNumber = 2;",
            status, originalEligibility, created.Value.Id, participantType, opponentResult);
        string migration = File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
            "migrations", "20261127_MatchStatisticsEligibility.sql"));

        context.Database.ExecuteSqlCommand(migration);
        context.Database.ExecuteSqlCommand(migration);

        using ReversiGameSystemEntities verification = CreateFreshContext();
        Assert.AreEqual(expectedEligibility, verification.GameMatch.Single(
            game => game.matchId == created.Value.Id).countsTowardStatistics);
        Assert.AreEqual(opponentResult, verification.MatchParticipant.Single(
            participant => participant.matchId == created.Value.Id && participant.seatNumber == 2)
            .resultCode ?? string.Empty);
    }

    [TestMethod]
    public void JoinMatch_ConcurrentRequests_AllowsOnlyOneSecondSeat()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        long opponentId = SeedAccount(OpponentUsername, OpponentEmail);
        long rivalId = SeedAccount(RivalUsername, RivalEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        DateTime nowUtc = DateTime.UtcNow;
        MatchResult<Match> created = repository.CreateMatch(
            CreatePlayer(creatorId, CreatorUsername),
            new MatchSettings(),
            nowUtc);
        string matchCode = created.Value?.Code ?? string.Empty;
        int expectedSuccessCount = 1;
        int expectedRejectionCount = 1;
        int expectedParticipantCount = 2;

        Task<MatchResult<Match>> firstJoinTask = Task.Run(() => repository.JoinMatch(
            CreatePlayer(opponentId, OpponentUsername),
            matchCode,
            nowUtc));
        Task<MatchResult<Match>> secondJoinTask = Task.Run(() => repository.JoinMatch(
            CreatePlayer(rivalId, RivalUsername),
            matchCode,
            nowUtc));
        Task.WaitAll(
            new Task[] { firstJoinTask, secondJoinTask }, TestContext.CancellationToken);

        MatchResult<Match>[] results = new[] { firstJoinTask.Result, secondJoinTask.Result };
        int actualSuccessCount = results.Count(result => result.Status == MatchStatus.Success);
        int actualRejectionCount = results.Count(result => result.Status != MatchStatus.Success);
        Assert.AreEqual(expectedSuccessCount, actualSuccessCount);
        Assert.AreEqual(expectedRejectionCount, actualRejectionCount);
        using ReversiGameSystemEntities verificationContext = CreateFreshContext();
        long matchId = created.Value?.Id ?? 0L;
        int actualParticipantCount = verificationContext.MatchParticipant
            .Count(participant => participant.matchId == matchId);
        Assert.AreEqual(expectedParticipantCount, actualParticipantCount);
    }

    [TestMethod]
    public void StartSystemMatch_WaitingMatch_TransitionsToInProgressWithSystemOpponent()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        DateTime nowUtc = DateTime.UtcNow;
        MatchResult<Match> created = repository.CreateMatch(
            CreatePlayer(creatorId, CreatorUsername),
            new MatchSettings(),
            nowUtc);
        long matchId = created.Value?.Id ?? 0L;
        MatchStatus expectedStatus = MatchStatus.Success;
        byte expectedCurrentTurnSeat = 1;

        MatchResult<Match> actualStarted = repository.StartSystemMatch(
            CreatePlayer(creatorId, CreatorUsername),
            matchId,
            nowUtc.AddSeconds(5));

        Assert.AreEqual(expectedStatus, actualStarted.Status);
        using ReversiGameSystemEntities verificationContext = CreateFreshContext();
        GameMatch actualPersisted = verificationContext.GameMatch
            .Single(match => match.matchId == matchId);
        Assert.AreEqual(InProgressStatusCode, actualPersisted.statusCode);
        Assert.IsFalse(actualPersisted.countsTowardStatistics);
        Assert.AreEqual(expectedCurrentTurnSeat, actualPersisted.currentTurnSeatNumber);
    }

    [TestMethod]
    public void SynchronizeMatch_SystemMove_PersistsSupportedSourceCode()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match match = CreateSystemMatch(repository, creatorId);
        PlayLegalTurn(match);
        GameplayMatchRules.ApplySystemMoveIfReady(match,
            match.TurnStartedAtUtc!.Value.Add(GameplayMatchRules.SystemMoveDelay));

        repository.SynchronizeMatch(match);

        using ReversiGameSystemEntities context = CreateFreshContext();
        string source = context.GameMove.Single(move => move.matchId == match.Id
            && move.seatNumber == ReversiEngine.White).moveSourceCode;
        Assert.AreEqual("SYSTEM", source);
    }

    [TestMethod]
    public void LoadMatch_SavedSystemMove_PreservesAutomaticOrigin()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match match = CreateSystemMatch(repository, creatorId);
        PlayLegalTurn(match);
        GameplayMatchRules.ApplySystemMoveIfReady(match,
            match.TurnStartedAtUtc!.Value.Add(GameplayMatchRules.SystemMoveDelay));
        repository.SynchronizeMatch(match);

        Match restored = repository.LoadMatch(match.Id).Value
            ?? throw new InvalidOperationException("The system match was not saved.");

        Assert.AreEqual("System", restored.Moves.Last().Origin);
    }

    [TestMethod]
    public void LoadMatchHistory_DifferentCreationDates_ReturnsNewestFirst()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match older = CreateSystemMatch(repository, creatorId);
        GameplayMatchRules.ForfeitByParticipant(older, ReversiEngine.Black, DateTime.UtcNow);
        repository.SynchronizeMatch(older);
        Match newer = CreateSystemMatch(repository, creatorId);
        GameplayMatchRules.ForfeitByParticipant(newer, ReversiEngine.Black, DateTime.UtcNow);
        repository.SynchronizeMatch(newer);
        DateTime fixedUtc = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        using ReversiGameSystemEntities setup = CreateFreshContext();
        setup.GameMatch.Single(game => game.matchId == older.Id).createdAtUtc = fixedUtc;
        setup.GameMatch.Single(game => game.matchId == newer.Id).createdAtUtc = fixedUtc.AddDays(1);
        setup.SaveChanges();
        long[] expectedMatchIds = new[] { newer.Id, older.Id };

        Match[] history = repository.LoadMatchHistory(creatorId).Value
            ?? throw new InvalidOperationException("The history query failed.");
        long[] actualMatchIds = history.Select(match => match.Id).ToArray();

        Assert.AreSequenceEqual(expectedMatchIds, actualMatchIds);
    }

    [TestMethod]
    public void LoadMatchHistory_CompletedSystemMatch_IncludesFinishedGame()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match match = CreateSystemMatch(repository, creatorId);
        const int MaximumMoves = ReversiEngine.CellCount;
        for (int turn = 0; turn < MaximumMoves && match.State == "InProgress"; turn++)
        {
            if (match.CurrentTurnSeatNumber == ReversiEngine.Black)
            {
                PlayLegalTurn(match);
            }
            else
            {
                GameplayMatchRules.ApplySystemMoveIfReady(match,
                    match.TurnStartedAtUtc!.Value.Add(GameplayMatchRules.SystemMoveDelay));
            }
        }
        repository.SynchronizeMatch(match);

        Match[] history = repository.LoadMatchHistory(creatorId).Value
            ?? throw new InvalidOperationException("The history query failed.");

        Assert.AreEqual(match.Id, history.Single().Id);
    }

    [TestMethod]
    public void LoadMatchHistory_InconclusiveDisconnectionMatch_IncludesInconclusiveGame()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match match = CreateSystemMatch(repository, creatorId);
        PlayLegalTurn(match);
        _ = GameplayMatchRules.ConcludeAsInconclusiveByDisconnection(
            match,
            ReversiEngine.Black,
            match.LastMove!.PlayedAtUtc.AddSeconds(1));
        repository.SynchronizeMatch(match);

        Match[] history = repository.LoadMatchHistory(creatorId).Value
            ?? throw new InvalidOperationException("The history query failed.");

        Match loaded = history.Single();
        Assert.AreEqual(match.Id, loaded.Id);
        Assert.AreEqual(MatchStates.Inconclusive, loaded.State);
        Assert.AreEqual(MatchEndReasons.ConnectionLost, loaded.EndReason);
        Assert.IsNull(loaded.WinnerSeatNumber);
        Assert.IsFalse(loaded.CountsTowardStatistics);
    }

    [TestMethod]
    public void SynchronizeMatch_RejectedMove_LogsRetryWarning()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        PersistenceWarningLogger logger = new PersistenceWarningLogger();
        MatchRepository repository = new MatchRepository(logger);
        Match match = CreateSystemMatch(repository, creatorId);
        PlayLegalTurn(match);
        const int InvalidSeatNumber = 3;
        match.Moves[0].SeatNumber = InvalidSeatNumber;

        repository.SynchronizeMatch(match);

        Assert.AreEqual(1, logger.WarningCount);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void CancelInterruptedMatches_UnfinishedMatch_CancelsWithoutResult(bool started)
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchPlayer creator = CreatePlayer(creatorId, CreatorUsername);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match match = repository.CreateMatch(creator, new MatchSettings(), DateTime.UtcNow).Value!;
        if (started)
        {
            repository.StartSystemMatch(creator, match.Id, DateTime.UtcNow);
        }

        MatchRepository.CancelInterruptedMatches();

        using ReversiGameSystemEntities context = CreateFreshContext();
        GameMatch persisted = context.GameMatch.Single(candidate => candidate.matchId == match.Id);
        Assert.AreEqual("CANCELLED", persisted.statusCode);
        Assert.IsNotNull(persisted.endedAtUtc);
        Assert.IsNull(persisted.endReasonCode);
        Assert.IsNull(persisted.currentTurnSeatNumber);
        Assert.IsNull(persisted.turnStartedAtUtc);
        Assert.IsFalse(persisted.countsTowardStatistics);
        Assert.IsTrue(context.MatchParticipant.Where(participant => participant.matchId == match.Id)
            .All(participant => participant.resultCode == null));
    }

    [TestMethod]
    public void CancelInterruptedMatches_MatchWithMoves_PreservesRecordedMoves()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match match = CreateSystemMatch(repository, creatorId);
        PlayLegalTurn(match);
        repository.SynchronizeMatch(match);

        MatchRepository.CancelInterruptedMatches();

        using ReversiGameSystemEntities context = CreateFreshContext();
        Assert.AreEqual(1, context.GameMove.Count(move => move.matchId == match.Id));
    }

    [TestMethod]
    public void CancelInterruptedMatches_FinishedMatch_PreservesConclusion()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        Match match = CreateSystemMatch(repository, creatorId);
        GameplayMatchRules.ForfeitByParticipant(match, ReversiEngine.Black, DateTime.UtcNow);
        repository.SynchronizeMatch(match);

        MatchRepository.CancelInterruptedMatches();

        using ReversiGameSystemEntities context = CreateFreshContext();
        GameMatch persisted = context.GameMatch.Single(candidate => candidate.matchId == match.Id);
        Assert.AreEqual("FINISHED", persisted.statusCode);
        Assert.AreEqual("ABANDONMENT", persisted.endReasonCode);
    }

    [TestMethod]
    public void CancelInterruptedMatches_SecondExecution_DoesNotCancelAgain()
    {
        long creatorId = SeedAccount(CreatorUsername, CreatorEmail);
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        CreateSystemMatch(repository, creatorId);
        MatchRepository.CancelInterruptedMatches();

        int cancelledAgain = MatchRepository.CancelInterruptedMatches();

        Assert.AreEqual(0, cancelledAgain);
    }

    private static Match CreateSystemMatch(MatchRepository repository, long creatorId)
    {
        DateTime now = DateTime.UtcNow;
        Match created = repository.CreateMatch(CreatePlayer(creatorId, CreatorUsername),
            new MatchSettings(), now).Value
            ?? throw new InvalidOperationException("The waiting match could not be created.");
        return repository.StartSystemMatch(CreatePlayer(creatorId, CreatorUsername), created.Id,
            now).Value
            ?? throw new InvalidOperationException("The system match could not be started.");
    }

    private static void PlayLegalTurn(Match match, int seatNumber = ReversiEngine.Black)
    {
        if (match.Participants.Single(player => player.SeatNumber == seatNumber).IsSystem)
        {
            GameplayMatchRules.ApplySystemMoveIfReady(match,
                match.TurnStartedAtUtc!.Value.Add(GameplayMatchRules.SystemMoveDelay));
            return;
        }
        for (int row = 0; row < ReversiEngine.BoardSize; row++)
        {
            for (int column = 0; column < ReversiEngine.BoardSize; column++)
            {
                if (ReversiEngine.IsLegalMove(match.Board, row, column, seatNumber))
                {
                    MatchPlacement placement = new MatchPlacement(
                        match.Id, match.MatchStateVersion, row, column);
                    GameplayMatchRules.ApplyPlayerMove(match, placement,
                        match.TurnStartedAtUtc!.Value.AddSeconds(1));
                    return;
                }
            }
        }
        throw new InvalidOperationException("The human player has no legal move.");
    }

    private sealed class PersistenceWarningLogger : ILogger<MatchRepository>
    {
        internal int WarningCount { get; private set; }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return NullLogger.Instance.BeginScope(state);
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel == LogLevel.Warning;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                WarningCount++;
            }
        }
    }

    private static MatchPlayer CreatePlayer(long accountId, string username)
    {
        DateTime nowUtc = DateTime.UtcNow;
        return new MatchPlayer(new AuthenticatedSession(
            "token-" + accountId,
            accountId,
            username,
            username + "@example.com",
            "en-US",
            nowUtc.AddHours(1)));
    }
}
