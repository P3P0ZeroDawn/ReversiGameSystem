using System;
using System.Data.Entity.Core.EntityClient;
using System.Data.SqlClient;
using ReversiGameSystem.Server.Persistence.Configuration;

namespace ReversiGameSystem.Server.Persistence.Model;

internal static class DatabaseConnectionFactory
{
    internal const string ConnectionStringVariable = "REVERSI_DB_CONNECTION_STRING";
    private const string ModelMetadata =
        "res://*/Model.Database_model.csdl|"
        + "res://*/Model.Database_model.ssdl|res://*/Model.Database_model.msl";

    internal static string CreateEntityConnectionString()
    {
        string providerConnectionString = EnvironmentSettings.ReadRequired(
            ConnectionStringVariable);
        return CreateEntityConnectionString(providerConnectionString);
    }

    internal static string CreateEntityConnectionString(string providerConnectionString)
    {
        SqlConnectionStringBuilder sqlBuilder = ParseConnection(providerConnectionString);
        if (string.IsNullOrWhiteSpace(sqlBuilder.DataSource)
            || string.IsNullOrWhiteSpace(sqlBuilder.InitialCatalog))
        {
            throw new ServerConfigurationException(
                ConnectionStringVariable, "Server and Database are required.");
        }

        EntityConnectionStringBuilder entityBuilder = new EntityConnectionStringBuilder
        {
            Metadata = ModelMetadata,
            Provider = "System.Data.SqlClient",
            ProviderConnectionString = sqlBuilder.ConnectionString
        };
        return entityBuilder.ConnectionString;
    }

    private static SqlConnectionStringBuilder ParseConnection(string value)
    {
        try
        {
            return new SqlConnectionStringBuilder(value);
        }
        catch (ArgumentException exception)
        {
            throw new ServerConfigurationException(
                ConnectionStringVariable,
                "The SQL connection string format is invalid.", exception);
        }
    }
}
