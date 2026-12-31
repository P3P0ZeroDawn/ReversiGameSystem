using System;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Leaderboards;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.Application.Players;
using ReversiGameSystem.Server.Persistence.Leaderboards;
using ReversiGameSystem.Server.Persistence.Matches;
using ReversiGameSystem.Server.Persistence.Model;
using ReversiGameSystem.Server.Persistence.Players;
using ReversiGameSystem.Server.Tests.TestDoubles;
using MatchParticipant = ReversiGameSystem.Server.Persistence.Model.MatchParticipant;

namespace ReversiGameSystem.Server.Tests.IntegrationTests.Repository;

[TestClass]
[DoNotParallelize]
[TestCategory("Integration")]
[TestCategory("Database")]
public sealed class StoredMatchValidationIntegrationTests : RepositoryIntegrationTestBase
{
    private static LocalDbTestDatabase? _database;

    [ClassInitialize]
    public static void Initialize(TestContext context)
    {
        _database = InitializeDatabase();
    }

    [ClassCleanup]
    public static void Cleanup()
    {
        CleanupDatabase(_database);
    }

    [TestInitialize]
    public void ResetData()
    {
        _database?.ResetMutableTables();
    }

    [TestMethod]
    [DataRow("History")]
    [DataRow("Profile")]
    [DataRow("Leaderboard")]
    public void ReadMatchData_ValidAndInvalidMatches_PreservesValidMatches(string consumer)
    {
        long accountId = SeedMatches(includeValid: true, includeInvalid: true);

        (int MatchCount, bool HasExcludedMatches) actual = ReadData(consumer, accountId);

        Assert.AreEqual(1, actual.MatchCount);
    }

    [TestMethod]
    [DataRow("History")]
    [DataRow("Profile")]
    [DataRow("Leaderboard")]
    public void ReadMatchData_ValidAndInvalidMatches_ReportsExclusions(string consumer)
    {
        long accountId = SeedMatches(includeValid: true, includeInvalid: true);

        (int MatchCount, bool HasExcludedMatches) actual = ReadData(consumer, accountId);

        Assert.IsTrue(actual.HasExcludedMatches);
    }

    [TestMethod]
    [DataRow("History")]
    [DataRow("Profile")]
    [DataRow("Leaderboard")]
    public void ReadMatchData_OnlyInvalidMatches_ReturnsNoCountedMatches(string consumer)
    {
        long accountId = SeedMatches(includeValid: false, includeInvalid: true);

        (int MatchCount, bool HasExcludedMatches) actual = ReadData(consumer, accountId);

        Assert.AreEqual(0, actual.MatchCount);
    }

    [TestMethod]
    [DataRow("History")]
    [DataRow("Profile")]
    [DataRow("Leaderboard")]
    public void ReadMatchData_OnlyInvalidMatches_ReportsExclusions(string consumer)
    {
        long accountId = SeedMatches(includeValid: false, includeInvalid: true);

        (int MatchCount, bool HasExcludedMatches) actual = ReadData(consumer, accountId);

        Assert.IsTrue(actual.HasExcludedMatches);
    }

    [TestMethod]
    [DataRow("History")]
    [DataRow("Profile")]
    [DataRow("Leaderboard")]
    public void ReadMatchData_OnlyValidMatches_DoesNotReportExclusions(string consumer)
    {
        long accountId = SeedMatches(includeValid: true, includeInvalid: false);

        (int MatchCount, bool HasExcludedMatches) actual = ReadData(consumer, accountId);

        Assert.IsFalse(actual.HasExcludedMatches);
    }

    [TestMethod]
    public void LoadMatch_InvalidReplay_StillRejectsInconsistentMatch()
    {
        SeedMatches(includeValid: false, includeInvalid: true);
        using ReversiGameSystemEntities context = CreateFreshContext();
        long matchId = context.GameMatch.Single().matchId;
        MatchRepository repository = new MatchRepository(NullLogger<MatchRepository>.Instance);

        Assert.Throws<InvalidDataException>(() => repository.LoadMatch(matchId));
    }

    private static (int MatchCount, bool HasExcludedMatches) ReadData(
        string consumer, long accountId)
    {
        switch (consumer)
        {
            case "History":
                MatchRepository matches = new MatchRepository(NullLogger<MatchRepository>.Instance);
                MatchResult<Match[]> history = matches.LoadMatchHistory(accountId);
                return (history.Value!.Length, history.HasExcludedMatches);
            case "Profile":
                ProfileResult<PlayerProfile> profile = new PlayerProfileRepository()
                    .GetProfile(accountId);
                return (profile.Value!.MatchesPlayed, profile.Value.HasExcludedMatches);
            case "Leaderboard":
                LeaderboardPlayersResult leaderboard = new LeaderboardRepository()
                    .GetLeaderboardPlayers();
                return (leaderboard.Players.Single(player => player.AccountId == accountId)
                    .MatchesPlayed, leaderboard.HasExcludedMatches);
            default:
                throw new ArgumentOutOfRangeException(nameof(consumer));
        }
    }

    private static long SeedMatches(bool includeValid, bool includeInvalid)
    {
        long firstAccount = SeedAccount("ValidFirst", "first@example.test");
        long secondAccount = SeedAccount("ValidSecond", "second@example.test");
        using ReversiGameSystemEntities context = CreateFreshContext();
        if (includeValid)
        {
            context.GameMatch.Add(CreateMatch(firstAccount, secondAccount, "VALIDSEED"));
            context.SaveChanges();
        }
        if (includeInvalid)
        {
            GameMatch invalid = CreateMatch(firstAccount, secondAccount, "INVALIDSEED");
            invalid.MatchParticipant1.Single(player => player.seatNumber == 2).resultCode = "WIN";
            context.GameMatch.Add(invalid);
        }
        context.SaveChanges();
        return firstAccount;
    }

    private static GameMatch CreateMatch(long firstAccount, long secondAccount, string code)
    {
        GameMatch match = StoredMatchTestData.CreateFinished();
        match.matchCode = code;
        foreach (MatchParticipant player in match.MatchParticipant1)
        {
            player.accountId = player.seatNumber == 1 ? firstAccount : secondAccount;
        }
        return match;
    }
}
