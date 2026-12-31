using System;
using System.Collections.Generic;
using System.Data.Entity.Core.EntityClient;
using System.Data.SqlClient;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Verification;
using ReversiGameSystem.Server.Host;
using ReversiGameSystem.Server.Persistence.Configuration;
using ReversiGameSystem.Server.Persistence.Mail;
using ReversiGameSystem.Server.Persistence.Model;
using ReversiGameSystem.Server.ServiceApi;

namespace ReversiGameSystem.Server.Tests.UnitTests.Configuration;

[TestClass]
[TestCategory("Unit")]
public sealed class ServerConfigurationTests
{
    private const string TestSettingName = "REVERSI_TEST_SETTING";
    private const string PrivateValue = "private-invalid-test-value";
    private const int VerificationKeyLengthBytes = 32;

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void ReadRequired_NoConfiguredValue_RejectsMissingSetting(string? value)
    {
        Assert.Throws<ServerConfigurationException>(
            () => EnvironmentSettings.ReadRequired(TestSettingName, value, () => null));
    }

    [TestMethod]
    public void ReadRequired_EnvironmentValue_DoesNotSearchForFile()
    {
        string actual = EnvironmentSettings.ReadRequired(
            TestSettingName, "environment-value", RejectFileSearch);

        Assert.AreEqual("environment-value", actual);

        static string? RejectFileSearch()
        {
            throw new InvalidOperationException("The environment value must take precedence.");
        }
    }

    [TestMethod]
    public void ReadRequired_TemporaryQuotedValue_ReadsFileFallback()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, TestSettingName + "=\"file-value\"");

            string actual = EnvironmentSettings.ReadRequired(TestSettingName, null, () => path);

            Assert.AreEqual("file-value", actual);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void ReadRequired_UnreadableConfiguration_ReportsControlledReason()
    {
        ServerConfigurationException failure = Assert.Throws<ServerConfigurationException>(
            () => EnvironmentSettings.ReadRequired(TestSettingName, null, RejectFileRead));

        Assert.AreEqual("The local configuration file could not be read.", failure.FailureReason);

        static string? RejectFileRead()
        {
            throw new UnauthorizedAccessException(PrivateValue);
        }
    }

    [TestMethod]
    [DataRow("not-a-connection-string")]
    [DataRow("Server=localhost")]
    [DataRow("Database=ConfigurationTests")]
    [DataRow("Server=;Database=ConfigurationTests")]
    public void CreateEntityConnectionString_InvalidConfiguration_RejectsWithoutConnecting(
        string connectionString)
    {
        Assert.Throws<ServerConfigurationException>(
            () => DatabaseConnectionFactory.CreateEntityConnectionString(connectionString));
    }

    [TestMethod]
    public void CreateEntityConnectionString_ValidConfiguration_PreservesDatabaseName()
    {
        string actual = DatabaseConnectionFactory.CreateEntityConnectionString(
            "Server=localhost;Database=ConfigurationTests;Integrated Security=True;");
        EntityConnectionStringBuilder entity = new EntityConnectionStringBuilder(actual);
        SqlConnectionStringBuilder provider = new SqlConnectionStringBuilder(
            entity.ProviderConnectionString);

        Assert.AreEqual("ConfigurationTests", provider.InitialCatalog);
    }

    [TestMethod]
    [DataRow("REVERSI_MAIL_HOST", "https://mail.example.invalid")]
    [DataRow("REVERSI_MAIL_HOST", "mail.example.invalid:587")]
    [DataRow("REVERSI_MAIL_FROM_ADDRESS", "not-an-address")]
    [DataRow("REVERSI_MAIL_FROM_ADDRESS", "Sender <sender@example.invalid>")]
    [DataRow("REVERSI_MAIL_PORT", "0")]
    [DataRow("REVERSI_MAIL_PORT", "65536")]
    [DataRow("REVERSI_MAIL_PORT", "not-a-number")]
    [DataRow("REVERSI_MAIL_SECURITY", "None")]
    public void LoadMail_InvalidSetting_IdentifiesSetting(string settingName, string invalidValue)
    {
        Dictionary<string, string> settings = CreateMailSettings();
        settings[settingName] = invalidValue;

        ServerConfigurationException failure = Assert.Throws<ServerConfigurationException>(
            () => LoadMail(settings));

        Assert.AreEqual(settingName, failure.SettingName);
    }

    [TestMethod]
    [DataRow("REVERSI_MAIL_HOST")]
    [DataRow("REVERSI_MAIL_USERNAME")]
    [DataRow("REVERSI_MAIL_PASSWORD")]
    [DataRow("REVERSI_MAIL_FROM_ADDRESS")]
    [DataRow("REVERSI_MAIL_FROM_NAME")]
    [DataRow("REVERSI_MAIL_PORT")]
    [DataRow("REVERSI_MAIL_SECURITY")]
    public void LoadMail_MissingSetting_IdentifiesSetting(string settingName)
    {
        Dictionary<string, string> settings = CreateMailSettings();
        settings.Remove(settingName);

        ServerConfigurationException failure = Assert.Throws<ServerConfigurationException>(
            () => LoadMail(settings));

        Assert.AreEqual(settingName, failure.SettingName);
    }

    [TestMethod]
    [DataRow("StartTls", false)]
    [DataRow("Tls", true)]
    public void LoadMail_ValidSecurity_PreservesMode(string mode, bool expectedEncryptOnConnect)
    {
        Dictionary<string, string> settings = CreateMailSettings();
        settings["REVERSI_MAIL_SECURITY"] = mode;

        MailSettings actual = LoadMail(settings);

        Assert.AreEqual(expectedEncryptOnConnect, actual.EncryptOnConnect);
    }

    [TestMethod]
    [DataRow("not-base64")]
    [DataRow("")]
    [DataRow("AA==")]
    public void LoadVerificationCodeProtector_InvalidKey_IdentifiesSetting(string encodedSecret)
    {
        ServerConfigurationException failure = Assert.Throws<ServerConfigurationException>(
            () => Program.LoadVerificationCodeProtector(encodedSecret));

        Assert.AreEqual("REVERSI_VERIFICATION_SECRET", failure.SettingName);
    }

    [TestMethod]
    public void LoadVerificationCodeProtector_ValidKey_CreatesUsableProtector()
    {
        byte[] key = new byte[VerificationKeyLengthBytes];
        VerificationCodeProtector expected = new VerificationCodeProtector(key);

        VerificationCodeProtector actual = Program.LoadVerificationCodeProtector(
            Convert.ToBase64String(key));

        Assert.AreSequenceEqual(
            expected.ComputeCodeDigest("test-identity", "test-code"),
            actual.ComputeCodeDigest("test-identity", "test-code"));
    }

    [TestMethod]
    public void ConfigurationFailure_PrivateInnerMessage_OmitsPrivateValueFromDiagnostic()
    {
        ServerConfigurationException failure = new ServerConfigurationException(
            TestSettingName, "A nonempty value is required.",
            new IOException(PrivateValue));

        string diagnostic = failure.SettingName + failure.FailureReason
            + FailureDiagnostics.Describe(failure);

        Assert.DoesNotContain(PrivateValue, diagnostic);
    }

    private static Dictionary<string, string> CreateMailSettings()
    {
        return new Dictionary<string, string>
        {
            ["REVERSI_MAIL_HOST"] = "mail.example.invalid",
            ["REVERSI_MAIL_PORT"] = "587",
            ["REVERSI_MAIL_SECURITY"] = "StartTls",
            ["REVERSI_MAIL_USERNAME"] = "test-user",
            ["REVERSI_MAIL_PASSWORD"] = "test-password",
            ["REVERSI_MAIL_FROM_ADDRESS"] = "sender@example.invalid",
            ["REVERSI_MAIL_FROM_NAME"] = "Configuration Tests"
        };
    }

    private static MailSettings LoadMail(IReadOnlyDictionary<string, string> settings)
    {
        return MailSettings.Load(ReadSetting);

        string ReadSetting(string name)
        {
            settings.TryGetValue(name, out string? value);
            return EnvironmentSettings.ReadRequired(name, value, () => null);
        }
    }
}
