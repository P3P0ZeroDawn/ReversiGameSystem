using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.IO;
using System.Text.RegularExpressions;

namespace ReversiGameSystem.Server.Tests.IntegrationTests.Repository;

internal sealed class LocalDbTestDatabase : IDisposable
{
    private const string LocalDbServer = @"(localdb)\MSSQLLocalDB";
    private const string MasterDatabaseName = "master";
    private const string ConnectionVariable = "REVERSI_DB_CONNECTION_STRING";
    private const string SchemaDirectoryName = "Fixtures";
    private const string SchemaFileName = "RepositoryIntegrationSchema.sql";
    private const string DatabaseNamePrefix = "ReversiRepoTests_";
    private const int BatchRegexTimeoutSeconds = 1;
    private static readonly TimeSpan BatchRegexTimeout =
        TimeSpan.FromSeconds(BatchRegexTimeoutSeconds);

    private readonly string _databaseName;
    private readonly string _previousEnvironmentConnection;
    private bool _disposed;
    private bool _isOffline;

    internal LocalDbTestDatabase(bool applySchema = true)
    {
        _databaseName = DatabaseNamePrefix + Guid.NewGuid().ToString("N");
        _previousEnvironmentConnection =
            Environment.GetEnvironmentVariable(ConnectionVariable) ?? string.Empty;

        ConnectionString = BuildConnectionString(_databaseName);
        try
        {
            CreateDatabase();
            if (applySchema)
            {
                ApplySchema();
            }
            Environment.SetEnvironmentVariable(ConnectionVariable, ConnectionString);
        }
        catch
        {
            DropDatabase();
            throw;
        }
    }

    internal string ConnectionString { get; }

    internal void TakeOffline()
    {
        string masterConnectionString = BuildConnectionString(MasterDatabaseName);
        using SqlConnection connection = new SqlConnection(masterConnectionString);
        connection.Open();
        using SqlCommand command = new SqlCommand(
            $"ALTER DATABASE [{_databaseName}] SET OFFLINE WITH ROLLBACK IMMEDIATE;",
            connection);
        _isOffline = true;
        command.ExecuteNonQuery();
    }

    internal void BringOnline()
    {
        string masterConnectionString = BuildConnectionString(MasterDatabaseName);
        using SqlConnection connection = new SqlConnection(masterConnectionString);
        connection.Open();
        using SqlCommand command = new SqlCommand(
            $"ALTER DATABASE [{_databaseName}] SET ONLINE;", connection);
        command.ExecuteNonQuery();
        _isOffline = false;
    }

    internal void ResetMutableTables()
    {
        string resetSql =
            "UPDATE dbo.GameMatch SET currentTurnSeatNumber = NULL "
            + "WHERE currentTurnSeatNumber IS NOT NULL; "
            + "DELETE FROM dbo.ChatMute; "
            + "DELETE FROM dbo.ChatViolation; "
            + "DELETE FROM dbo.ChatMessage; "
            + "DELETE FROM dbo.GameMove; "
            + "DELETE FROM dbo.MatchParticipant; "
            + "DELETE FROM dbo.GameMatch; "
            + "DELETE FROM dbo.VerificationCode; "
            + "DELETE FROM dbo.Friendship; "
            + "DELETE FROM dbo.AccountSettings; "
            + "DELETE FROM dbo.Account;";

        using SqlConnection connection = new SqlConnection(ConnectionString);
        connection.Open();
        using SqlCommand command = new SqlCommand(resetSql, connection);
        command.ExecuteNonQuery();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        string? restoredValue = string.IsNullOrEmpty(_previousEnvironmentConnection)
            ? null
            : _previousEnvironmentConnection;
        Environment.SetEnvironmentVariable(ConnectionVariable, restoredValue);

        List<Exception> failures = new List<Exception>();
        try
        {
            if (_isOffline)
            {
                BringOnline();
            }
        }
        catch (SqlException exception)
        {
            failures.Add(exception);
        }
        try
        {
            DropDatabase();
            _disposed = true;
        }
        catch (SqlException exception)
        {
            failures.Add(exception);
        }
        if (failures.Count != 0)
        {
            throw new AggregateException("The temporary test database could not be cleaned up.",
                failures);
        }
    }

    private static string BuildConnectionString(string databaseName)
    {
        SqlConnectionStringBuilder builder = new SqlConnectionStringBuilder
        {
            DataSource = LocalDbServer,
            InitialCatalog = databaseName,
            IntegratedSecurity = true,
            MultipleActiveResultSets = true
        };
        return builder.ConnectionString;
    }

    private void CreateDatabase()
    {
        string masterConnectionString = BuildConnectionString(MasterDatabaseName);
        using SqlConnection connection = new SqlConnection(masterConnectionString);
        connection.Open();
        using SqlCommand command = new SqlCommand(
            $"CREATE DATABASE [{_databaseName}];",
            connection);
        command.ExecuteNonQuery();
    }

    private void ApplySchema()
    {
        string schemaPath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            SchemaDirectoryName,
            SchemaFileName);
        string script = File.ReadAllText(schemaPath);
        string[] batches = Regex.Split(
            script,
            @"^\s*GO\s*$",
            RegexOptions.Multiline | RegexOptions.IgnoreCase,
            BatchRegexTimeout);

        using SqlConnection connection = new SqlConnection(ConnectionString);
        connection.Open();
        foreach (string batch in batches)
        {
            if (string.IsNullOrWhiteSpace(batch))
            {
                continue;
            }

            using SqlCommand command = new SqlCommand(batch, connection);
            command.ExecuteNonQuery();
        }
    }

    private void DropDatabase()
    {
        SqlConnection.ClearAllPools();
        string masterConnectionString = BuildConnectionString(MasterDatabaseName);
        using SqlConnection connection = new SqlConnection(masterConnectionString);
        connection.Open();
        string dropSql =
            $"IF DB_ID(N'{_databaseName}') IS NOT NULL "
            + "BEGIN "
            + $"ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; "
            + $"DROP DATABASE [{_databaseName}]; "
            + "END";
        using SqlCommand command = new SqlCommand(dropSql, connection);
        command.ExecuteNonQuery();
    }
}
