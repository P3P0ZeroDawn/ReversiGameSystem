using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Host;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Parsing;

namespace ReversiGameSystem.Server.Tests.UnitTests.Host;

[TestClass]
[TestCategory("Unit")]
public sealed class LogTimestampTests
{
    private const string Message = "A diagnostic timestamp test.";
    private const string ExpectedUtcTimestamp = "2026-12-03T22:05:06.0000000Z";

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("es-MX")]
    public void ConsoleFormatter_SelectedCulture_WritesRoundTripUtcTimestamp(string cultureName)
    {
        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            LogEntry<string> entry = new LogEntry<string>(LogLevel.Information,
                nameof(LogTimestampTests), new EventId(0), Message, null,
                (message, exception) => message);
            SafeConsoleFormatter formatter = new SafeConsoleFormatter();
            using StringWriter output = new StringWriter(CultureInfo.InvariantCulture);

            formatter.Write(entry, null, output);
            string timestamp = output.ToString().Split(' ')[0];
            DateTime actualTimestamp = DateTime.ParseExact(timestamp, "O",
                CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

            Assert.AreEqual(DateTimeKind.Utc, actualTimestamp.Kind);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("es-MX")]
    public void FileFormatter_OffsetTimestamp_WritesEquivalentRoundTripUtcTimestamp(
        string cultureName)
    {
        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            DateTimeOffset timestamp = new DateTimeOffset(
                2026, 12, 3, 16, 5, 6, TimeSpan.FromHours(-6));
            LogEvent entry = new LogEvent(timestamp, LogEventLevel.Information, null,
                new MessageTemplateParser().Parse(Message), Array.Empty<LogEventProperty>());
            SafeFileFormatter formatter = new SafeFileFormatter(ReadConfiguredOutputTemplate());
            using StringWriter output = new StringWriter(CultureInfo.InvariantCulture);

            formatter.Format(entry, output);
            string actualTimestamp = output.ToString().Split(' ')[0];

            Assert.AreEqual(ExpectedUtcTimestamp, actualTimestamp);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [TestMethod]
    public void FileSink_ConfiguredFormatter_PersistsRoundTripUtcTimestamp()
    {
        string path = Path.Combine(Path.GetTempPath(),
            nameof(LogTimestampTests) + Guid.NewGuid().ToString("N") + ".log");
        try
        {
            using (Logger logger = new LoggerConfiguration()
                .WriteTo.File(new SafeFileFormatter(ReadConfiguredOutputTemplate()), path)
                .CreateLogger())
            {
                logger.Information(Message);
            }
            string timestamp = File.ReadAllText(path).Split(' ')[0];
            DateTime actualTimestamp = DateTime.ParseExact(timestamp, "O",
                CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

            Assert.AreEqual(DateTimeKind.Utc, actualTimestamp.Kind);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string ReadConfiguredOutputTemplate()
    {
        FieldInfo configuration = typeof(Program).GetField("PersistentLogOutputTemplate",
            BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException("The host log template was not found.");
        return (string)configuration.GetRawConstantValue();
    }
}
