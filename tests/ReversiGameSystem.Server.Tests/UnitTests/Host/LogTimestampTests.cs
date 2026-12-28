using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Host;
using ReversiGameSystem.Server.ServiceApi;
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

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("es-MX")]
    public void ConsoleFormatter_SelectedCulture_WritesUniformLocalTimestamp(string cultureName)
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
            string timestamp = output.ToString().Split(new[] { " (" }, StringSplitOptions.None)[0];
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
    [DataRow("en-US")]
    [DataRow("es-MX")]
    public void FileFormatter_OffsetTimestamp_WritesEquivalentNamedLocalTimestamp(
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
            SafeFileFormatter formatter = new SafeFileFormatter(ReadConfiguredMessageTemplate());
            using StringWriter output = new StringWriter(CultureInfo.InvariantCulture);

            formatter.Format(entry, output);
            string actualTimestamp = output.ToString().Substring(0,
                output.ToString().IndexOf(" [", StringComparison.Ordinal));

            TimeZoneInfo zone = TimeZoneInfo.Local;
            string zoneName = zone.IsDaylightSavingTime(timestamp.UtcDateTime)
                ? zone.DaylightName : zone.StandardName;
            string expectedTimestamp = timestamp.ToLocalTime().ToString(
                "yyyy-MM-dd HH:mm:ss.fffffff", CultureInfo.InvariantCulture)
                + " (" + zoneName + ")";
            Assert.AreEqual(expectedTimestamp, actualTimestamp);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [TestMethod]
    public void FileSink_ConfiguredFormatter_PersistsNamedLocalTimestamp()
    {
        string path = Path.Combine(Path.GetTempPath(),
            nameof(LogTimestampTests) + Guid.NewGuid().ToString("N") + ".log");
        try
        {
            using (Logger logger = new LoggerConfiguration()
                .WriteTo.File(new SafeFileFormatter(ReadConfiguredMessageTemplate()), path)
                .CreateLogger())
            {
                logger.Information(Message);
            }
            string timestamp = File.ReadAllText(path)
                .Split(new[] { " (" }, StringSplitOptions.None)[0];
            bool validTimestamp = DateTime.TryParseExact(timestamp, "yyyy-MM-dd HH:mm:ss.fffffff",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

            Assert.IsTrue(validTimestamp);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    [DataRow(LogLevel.Trace)]
    [DataRow(LogLevel.Debug)]
    [DataRow(LogLevel.Information)]
    [DataRow(LogLevel.Warning)]
    [DataRow(LogLevel.Error)]
    [DataRow(LogLevel.Critical)]
    public void ConsoleFormatter_LogLevel_WritesUnifiedHeader(LogLevel level)
    {
        string category = nameof(LogTimestampTests);
        LogEntry<string> entry = new LogEntry<string>(level, category, new EventId(0),
            Message, null, (message, exception) => message);
        using StringWriter output = new StringWriter(CultureInfo.InvariantCulture);
        string expectedEntry = " [" + level + "] " + category + " " + Message + Environment.NewLine;

        new SafeConsoleFormatter().Write(entry, null, output);
        string actualEntry = output.ToString();
        actualEntry = actualEntry.Substring(actualEntry.IndexOf(" [", StringComparison.Ordinal));

        Assert.AreEqual(expectedEntry, actualEntry);
    }

    [TestMethod]
    [DataRow(LogEventLevel.Verbose, LogLevel.Trace)]
    [DataRow(LogEventLevel.Debug, LogLevel.Debug)]
    [DataRow(LogEventLevel.Information, LogLevel.Information)]
    [DataRow(LogEventLevel.Warning, LogLevel.Warning)]
    [DataRow(LogEventLevel.Error, LogLevel.Error)]
    [DataRow(LogEventLevel.Fatal, LogLevel.Critical)]
    public void FileFormatter_LogLevel_WritesUnifiedHeader(
        LogEventLevel sourceLevel, LogLevel expectedLevel)
    {
        string category = nameof(LogTimestampTests);
        LogEvent entry = new LogEvent(DateTimeOffset.UtcNow, sourceLevel, null,
            new MessageTemplateParser().Parse(Message), new[]
            {
                new LogEventProperty("SourceContext", new ScalarValue(category))
            });
        SafeFileFormatter formatter = new SafeFileFormatter(ReadConfiguredMessageTemplate());
        using StringWriter output = new StringWriter(CultureInfo.InvariantCulture);
        string expectedEntry = " [" + expectedLevel + "] " + category + " "
            + Message + Environment.NewLine;

        formatter.Format(entry, output);
        string actualEntry = output.ToString();
        actualEntry = actualEntry.Substring(actualEntry.IndexOf(" [", StringComparison.Ordinal));

        Assert.AreEqual(expectedEntry, actualEntry);
    }

    [TestMethod]
    public void LoggerFallback_ReportingFailure_WritesUnifiedHeader()
    {
        TextWriter previousOutput = Console.Error;
        using StringWriter output = new StringWriter(CultureInfo.InvariantCulture);
        string expectedEntry = " [Error] " + typeof(FailureDiagnostics).FullName + " " + Message;
        try
        {
            Console.SetError(output);

            FailureDiagnostics.WriteLoggerFallback(Message, null,
                new IOException("private-provider-diagnostic"));
        }
        finally
        {
            Console.SetError(previousOutput);
        }
        string actualEntry = output.ToString().Split(new[] { Environment.NewLine },
            StringSplitOptions.None)[0];
        actualEntry = actualEntry.Substring(actualEntry.IndexOf(" [", StringComparison.Ordinal));

        Assert.AreEqual(expectedEntry, actualEntry);
    }

    private static string ReadConfiguredMessageTemplate()
    {
        FieldInfo configuration = typeof(Program).GetField("PersistentLogMessageTemplate",
            BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException("The host log template was not found.");
        return (string)configuration.GetRawConstantValue();
    }
}
