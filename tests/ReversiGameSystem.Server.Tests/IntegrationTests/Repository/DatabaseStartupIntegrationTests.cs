using System.Data.Entity.Core;
using System.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Persistence.Model;

namespace ReversiGameSystem.Server.Tests.IntegrationTests.Repository;

[TestClass]
[DoNotParallelize]
[TestCategory("Integration")]
[TestCategory("Database")]
public sealed class DatabaseStartupIntegrationTests
{
    private const string RequiredCatalogsSql =
        "INSERT INTO dbo.ModerationRule (ruleCode, isEnabled) "
        + "VALUES ('OFFENSIVE_LANGUAGE', 1), ('HARASSMENT', 1); "
        + "INSERT INTO dbo.ModerationPattern "
        + "(ruleCode, localeCode, patternValue, isEnabled) "
        + "SELECT ruleCode, localeCode, N'test pattern', 1 "
        + "FROM dbo.ModerationRule CROSS JOIN dbo.SupportedLocale "
        + "WHERE ruleCode IN ('OFFENSIVE_LANGUAGE', 'HARASSMENT');";

    [TestMethod]
    public void WarmUp_EmptyApplicationTables_AcceptsRequiredCatalogs()
    {
        using LocalDbTestDatabase database = CreateReadyDatabase();

        ReversiGameSystemEntities.WarmUp();

        Assert.AreEqual(0, ReadAccountCount(database));
    }

    [TestMethod]
    public void WarmUp_DatabaseWithoutSchema_RejectsDatabase()
    {
        using LocalDbTestDatabase database = new LocalDbTestDatabase(applySchema: false);

        Assert.Throws<EntityCommandExecutionException>(ReversiGameSystemEntities.WarmUp);
    }

    [TestMethod]
    [DataRow("DROP TABLE dbo.ChatMute;")]
    [DataRow("ALTER TABLE dbo.Account DROP COLUMN profileImageUri;")]
    public void WarmUp_MissingMappedStructure_RejectsDatabase(string mutationSql)
    {
        using LocalDbTestDatabase database = CreateReadyDatabase();
        ExecuteSql(database, mutationSql);

        Assert.Throws<EntityCommandExecutionException>(ReversiGameSystemEntities.WarmUp);
    }

    [TestMethod]
    [DataRow("UPDATE dbo.SupportedLocale SET isEnabled = 0 WHERE localeCode = 'en-US';")]
    [DataRow("UPDATE dbo.SupportedLocale SET isEnabled = 0 WHERE localeCode = 'es-MX';")]
    [DataRow("UPDATE dbo.ModerationRule SET isEnabled = 0;")]
    [DataRow("DELETE FROM dbo.ModerationPattern;")]
    [DataRow("DELETE FROM dbo.ModerationPattern; DELETE FROM dbo.ModerationRule;")]
    [DataRow("DELETE FROM dbo.ModerationPattern; DELETE FROM dbo.SupportedLocale;")]
    [DataRow("UPDATE dbo.ModerationPattern SET patternValue = N'   ';")]
    [DataRow("UPDATE dbo.ModerationPattern SET isEnabled = 0 WHERE localeCode = 'es-MX';")]
    [DataRow("UPDATE dbo.ModerationPattern SET isEnabled = 0 WHERE ruleCode = 'HARASSMENT';")]
    public void WarmUp_IncompleteRequiredCatalogs_RejectsDatabase(string mutationSql)
    {
        using LocalDbTestDatabase database = CreateReadyDatabase();
        ExecuteSql(database, mutationSql);

        Assert.Throws<DatabaseStartupCatalogException>(ReversiGameSystemEntities.WarmUp);
    }

    [TestMethod]
    public void WarmUp_MissingRequiredRule_IdentifiesControlledRequirement()
    {
        using LocalDbTestDatabase database = CreateReadyDatabase();
        ExecuteSql(database,
            "UPDATE dbo.ModerationRule SET isEnabled = 0 WHERE ruleCode = 'HARASSMENT';");

        DatabaseStartupCatalogException failure = Assert.Throws<DatabaseStartupCatalogException>(
            ReversiGameSystemEntities.WarmUp);

        Assert.AreEqual(
            "Startup requires an enabled moderation rule. Rule: HARASSMENT.",
            failure.RequirementDescription);
    }

    [TestMethod]
    public void WarmUp_DisabledAdditionalCatalogs_AcceptsDatabase()
    {
        using LocalDbTestDatabase database = CreateReadyDatabase();
        ExecuteSql(database,
            "INSERT INTO dbo.SupportedLocale VALUES ('fr-FR', 0); "
            + "INSERT INTO dbo.ModerationRule VALUES ('OPTIONAL_RULE', 0);");

        ReversiGameSystemEntities.WarmUp();

        Assert.AreEqual(0, ReadAccountCount(database));
    }

    [TestMethod]
    public void WarmUp_RejectedCatalogs_PreservesPendingMatch()
    {
        using LocalDbTestDatabase database = CreateReadyDatabase();
        ExecuteSql(database,
            "INSERT INTO dbo.GameMatch "
            + "(matchCode, statusCode, turnDurationSeconds, countsTowardStatistics, createdAtUtc) "
            + "VALUES ('STARTUP', 'WAITING', 40, 0, SYSUTCDATETIME()); "
            + "UPDATE dbo.ModerationRule SET isEnabled = 0;");

        Assert.Throws<DatabaseStartupCatalogException>(ReversiGameSystemEntities.WarmUp);

        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        Assert.AreEqual("WAITING", context.GameMatch.Find(1L).statusCode);
    }

    private static LocalDbTestDatabase CreateReadyDatabase()
    {
        LocalDbTestDatabase database = new LocalDbTestDatabase();
        try
        {
            ExecuteSql(database, RequiredCatalogsSql);
            return database;
        }
        catch
        {
            database.Dispose();
            throw;
        }
    }

    private static void ExecuteSql(LocalDbTestDatabase database, string sql)
    {
        using SqlConnection connection = new SqlConnection(database.ConnectionString);
        connection.Open();
        using SqlCommand command = new SqlCommand(sql, connection);
        command.ExecuteNonQuery();
    }

    private static int ReadAccountCount(LocalDbTestDatabase database)
    {
        using SqlConnection connection = new SqlConnection(database.ConnectionString);
        connection.Open();
        using SqlCommand command = new SqlCommand("SELECT COUNT(*) FROM dbo.Account;", connection);
        return (int)command.ExecuteScalar();
    }
}
