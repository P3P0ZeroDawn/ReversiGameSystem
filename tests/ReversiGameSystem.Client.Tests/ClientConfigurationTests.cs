using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Configuration;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class ClientConfigurationTests
{
    private const string SettingName = "REVERSI_SERVER_HOST";

    [TestMethod]
    public void ReadOptional_MissingSetting_IdentifiesFallback()
    {
        (string Value, bool IsFallback) actual = ClientEnvironmentSettings.ReadOptional(
            SettingName, "localhost", null, EmptySettings);

        Assert.IsTrue(actual.IsFallback);
    }

    [TestMethod]
    public void ReadOptional_ExplicitLocalhost_DoesNotIdentifyFallback()
    {
        (string Value, bool IsFallback) actual = ClientEnvironmentSettings.ReadOptional(
            SettingName, "localhost", "localhost", EmptySettings);

        Assert.IsFalse(actual.IsFallback);
    }

    [TestMethod]
    public void ReadOptional_EnvironmentValue_TakesPrecedence()
    {
        (string Value, bool IsFallback) actual = ClientEnvironmentSettings.ReadOptional(
            SettingName, "localhost", "environment-host", RejectFileRead);

        Assert.AreEqual("environment-host", actual.Value);

        static IReadOnlyDictionary<string, string> RejectFileRead()
        {
            throw new InvalidOperationException("The file must not be read.");
        }
    }

    [TestMethod]
    public void ReadOptional_UnreadableFile_IdentifiesConfigurationFailure()
    {
        ClientConfigurationException failure = Assert.Throws<ClientConfigurationException>(
            () => ClientEnvironmentSettings.ReadOptional(
                SettingName, "localhost", null, RejectFileRead));

        Assert.AreEqual(ClientConfigurationFailure.UnreadableSettingsFile, failure.Failure);

        static IReadOnlyDictionary<string, string> RejectFileRead()
        {
            throw new UnauthorizedAccessException("private-test-path");
        }
    }

    [TestMethod]
    public void LoadFileValues_QuotedTemporarySetting_ReadsHost()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, SettingName + "=\"file-host\"");

            IReadOnlyDictionary<string, string> actual =
                ClientEnvironmentSettings.LoadFileValues(path);

            Assert.AreEqual("file-host", actual[SettingName]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    [DataRow((int)ClientConfigurationFailure.InvalidServerHost)]
    [DataRow((int)ClientConfigurationFailure.UnreadableSettingsFile)]
    public void ReportConfigurationFailure_KnownFailure_ShowsOneAlert(
        int failureKind)
    {
        int alertCount = 0;
        ClientErrorHandler handler = new ClientErrorHandler(
            NullLogger<ClientErrorHandler>.Instance, ShowAlert);

        handler.ReportConfigurationFailure(new ClientConfigurationException(
            SettingName, (ClientConfigurationFailure)failureKind));

        Assert.AreEqual(1, alertCount);

        void ShowAlert(string title, string message)
        {
            alertCount++;
        }
    }

    [TestMethod]
    [DataRow("en-US", (int)ClientConfigurationFailure.InvalidServerHost,
        "Client_ConfigurationInvalidHostMessage")]
    [DataRow("es-MX", (int)ClientConfigurationFailure.InvalidServerHost,
        "Client_ConfigurationInvalidHostMessage")]
    [DataRow("en-US", (int)ClientConfigurationFailure.UnreadableSettingsFile,
        "Client_ConfigurationUnreadableMessage")]
    [DataRow("es-MX", (int)ClientConfigurationFailure.UnreadableSettingsFile,
        "Client_ConfigurationUnreadableMessage")]
    public void ReportConfigurationFailure_SelectedLanguage_ShowsSpecificMessage(
        string culture, int failureKind, string messageKey)
    {
        WpfTestApplication.Current.VerifyScreen(VerifyMessage);

        void VerifyMessage()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            try
            {
                localization.CultureName = culture;
                string actualMessage = string.Empty;
                ClientErrorHandler handler = new ClientErrorHandler(
                    NullLogger<ClientErrorHandler>.Instance, CaptureMessage);
                handler.ReportConfigurationFailure(new ClientConfigurationException(
                    SettingName, (ClientConfigurationFailure)failureKind));

                Assert.AreEqual(localization[messageKey], actualMessage);

                void CaptureMessage(string title, string message)
                {
                    actualMessage = message;
                }
            }
            finally
            {
                localization.CultureName = previousCulture;
            }
        }
    }

    private static IReadOnlyDictionary<string, string> EmptySettings()
    {
        return new Dictionary<string, string>();
    }
}
