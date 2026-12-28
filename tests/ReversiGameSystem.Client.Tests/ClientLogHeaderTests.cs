using System;
using System.Globalization;
using System.IO;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Unit")]
public sealed class ClientLogHeaderTests
{
    private const string Message = "A diagnostic header test.";
    private string _directory = string.Empty;

    [TestInitialize]
    public void CreateLogDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(),
            nameof(ClientLogHeaderTests) + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteLogDirectory()
    {
        Directory.Delete(_directory, true);
    }

    [TestMethod]
    [DataRow(LogLevel.Information)]
    [DataRow(LogLevel.Warning)]
    [DataRow(LogLevel.Error)]
    [DataRow(LogLevel.Critical)]
    public void FileLogger_LogLevel_WritesUnifiedHeader(LogLevel level)
    {
        string category = nameof(ClientLogHeaderTests);
        string path = Path.Combine(_directory, "client.log");
        using ILoggerProvider provider = ClientLogFile.CreateProvider(path);
        ILogger logger = provider.CreateLogger(category);
        string expectedEntry = " [" + level + "] " + category + " " + Message;

        logger.Log(level, Message);
        string actualEntry = ReadActiveEntry(path);
        actualEntry = actualEntry.Substring(actualEntry.IndexOf(" [", StringComparison.Ordinal));

        Assert.AreEqual(expectedEntry, actualEntry);
    }

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("es-MX")]
    public void FileLogger_SelectedCulture_WritesUniformLocalTimestamp(string cultureName)
    {
        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            string path = Path.Combine(_directory, "client.log");
            using ILoggerProvider provider = ClientLogFile.CreateProvider(path);
            ILogger logger = provider.CreateLogger(nameof(ClientLogHeaderTests));

            logger.LogInformation(Message);
            string timestamp = ReadActiveEntry(path)
                .Split(new[] { " (" }, StringSplitOptions.None)[0];
            bool validTimestamp = DateTime.TryParseExact(timestamp, "yyyy-MM-dd HH:mm:ss.fffffff",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

            Assert.IsTrue(validTimestamp);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [TestMethod]
    public void EmergencyLogger_ReportingFailure_WritesUnifiedHeader()
    {
        EmergencyFailureLog emergency = new EmergencyFailureLog(_directory, _directory);
        string expectedEntry = " [Error] " + typeof(EmergencyFailureLog).FullName
            + " Diagnostic persistence failed.";

        emergency.PersistEntry(Message, new IOException("private-provider-diagnostic"));
        string actualEntry = File.ReadAllLines(emergency.LastWrittenPath)[0];
        actualEntry = actualEntry.Substring(actualEntry.IndexOf(" [", StringComparison.Ordinal));

        Assert.AreEqual(expectedEntry, actualEntry);
    }
    private static string ReadActiveEntry(string path)
    {
        using FileStream logFile = new FileStream(path, FileMode.Open,
            FileAccess.Read, FileShare.ReadWrite);
        using StreamReader reader = new StreamReader(logFile);
        return reader.ReadLine()
            ?? throw new InvalidOperationException("The log entry is missing.");
    }
}
