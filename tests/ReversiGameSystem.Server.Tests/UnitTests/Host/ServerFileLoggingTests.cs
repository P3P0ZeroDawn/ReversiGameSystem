using System;
using System.Globalization;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Host;
using Serilog.Core;
using Serilog.Debugging;
using Serilog.Events;
using Serilog.Parsing;

namespace ReversiGameSystem.Server.Tests.UnitTests.Host;

[TestClass]
[TestCategory("Unit")]
public sealed class ServerFileLoggingTests
{
    private const string PrivateDetail = "private-log-location";
    private const string ConfirmedMessage = "The server continued after the file logger failure.";
    private const int CompletedServerExitCode = 37;
    private const int FailedServerExitCode = 1;
    private string _directory = string.Empty;

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(),
            nameof(ServerFileLoggingTests) + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void Cleanup()
    {
        string directory = Path.GetFullPath(_directory);
        string temporaryRoot = Path.GetFullPath(Path.GetTempPath());
        if (!directory.StartsWith(temporaryRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The test directory is outside temporary storage.");
        }
        Directory.Delete(directory, true);
    }

    [TestMethod]
    [DataRow(LoggingScenario.BlockedDirectory)]
    [DataRow(LoggingScenario.BlockedFile)]
    public void RunWithFileLogging_InitializationFails_ReturnsFailedExitCode(
        LoggingScenario scenario)
    {
        (int ExitCode, int ServerCalls, string Diagnostics, string FileContent) actual =
            ObserveLogging(scenario);

        Assert.AreEqual(FailedServerExitCode, actual.ExitCode);
    }

    [TestMethod]
    [DataRow(LoggingScenario.BlockedDirectory)]
    [DataRow(LoggingScenario.BlockedFile)]
    public void RunWithFileLogging_InitializationFails_DoesNotStartServices(
        LoggingScenario scenario)
    {
        (int ExitCode, int ServerCalls, string Diagnostics, string FileContent) actual =
            ObserveLogging(scenario);

        Assert.AreEqual(0, actual.ServerCalls);
    }

    [TestMethod]
    [DataRow(LoggingScenario.BlockedDirectory)]
    [DataRow(LoggingScenario.BlockedFile)]
    public void RunWithFileLogging_InitializationFails_ReportsFallbackError(
        LoggingScenario scenario)
    {
        (int ExitCode, int ServerCalls, string Diagnostics, string FileContent) actual =
            ObserveLogging(scenario);

        Assert.Contains(" [Error] ", actual.Diagnostics);
    }

    [TestMethod]
    [DataRow(LoggingScenario.BlockedDirectory)]
    [DataRow(LoggingScenario.BlockedFile)]
    [DataRow(LoggingScenario.RuntimeSinkFailure)]
    public void RunWithFileLogging_FileFailure_OmitsPrivateDetails(LoggingScenario scenario)
    {
        (int ExitCode, int ServerCalls, string Diagnostics, string FileContent) actual =
            ObserveLogging(scenario);

        Assert.DoesNotContain(PrivateDetail, actual.Diagnostics);
    }

    [TestMethod]
    [DataRow(LoggingScenario.BlockedDirectory, "could not initialize persistent file logging")]
    [DataRow(LoggingScenario.BlockedFile, "could not initialize persistent file logging")]
    [DataRow(LoggingScenario.RuntimeSinkFailure, "file output may be incomplete")]
    public void RunWithFileLogging_FileFailure_IdentifiesFailedPhase(
        LoggingScenario scenario, string expectedMessage)
    {
        (int ExitCode, int ServerCalls, string Diagnostics, string FileContent) actual =
            ObserveLogging(scenario);

        Assert.Contains(expectedMessage, actual.Diagnostics);
    }

    [TestMethod]
    public void RunWithFileLogging_RuntimeSinkFails_ReportsFallbackError()
    {
        (int ExitCode, int ServerCalls, string Diagnostics, string FileContent) actual =
            ObserveLogging(LoggingScenario.RuntimeSinkFailure);

        Assert.Contains(" [Error] ", actual.Diagnostics);
    }

    [TestMethod]
    public void RunWithFileLogging_RuntimeSinkFails_PreservesServerResult()
    {
        (int ExitCode, int ServerCalls, string Diagnostics, string FileContent) actual =
            ObserveLogging(LoggingScenario.RuntimeSinkFailure);

        Assert.AreEqual(CompletedServerExitCode, actual.ExitCode);
    }

    [TestMethod]
    public void RunWithFileLogging_RuntimeSinkFails_PersistsLaterEvents()
    {
        (int ExitCode, int ServerCalls, string Diagnostics, string FileContent) actual =
            ObserveLogging(LoggingScenario.RuntimeSinkFailure);

        Assert.Contains(ConfirmedMessage, actual.FileContent);
    }

    [TestMethod]
    public void RunWithFileLogging_ServerCompletes_DisablesInternalDiagnosticCallback()
    {
        TextWriter previousError = Console.Error;
        using StringWriter output = new StringWriter(CultureInfo.InvariantCulture);
        try
        {
            Console.SetError(output);
            ObserveLogging(LoggingScenario.None);

            SelfLog.WriteLine(PrivateDetail);

            Assert.AreEqual(string.Empty, output.ToString());
        }
        finally
        {
            Console.SetError(previousError);
        }
    }

    private (int ExitCode, int ServerCalls, string Diagnostics, string FileContent) ObserveLogging(
        LoggingScenario scenario)
    {
        string storage = Path.Combine(_directory, PrivateDetail);
        PrepareStorage(storage, scenario);
        int serverCalls = 0;
        int RunServices(Logger logger)
        {
            serverCalls++;
            if (scenario == LoggingScenario.RuntimeSinkFailure)
            {
                logger.Write(CreateFailingEvent());
            }
            logger.Information(ConfirmedMessage);
            return CompletedServerExitCode;
        }

        TextWriter previousError = Console.Error;
        using StringWriter output = new StringWriter(CultureInfo.InvariantCulture);
        int exitCode;
        try
        {
            Console.SetError(output);
            exitCode = Program.RunWithFileLogging(storage, RunServices);
        }
        finally
        {
            Console.SetError(previousError);
        }
        string content = string.Empty;
        if (Directory.Exists(storage))
        {
            foreach (string path in Directory.GetFiles(storage, "*.log"))
            {
                content += File.ReadAllText(path);
            }
        }
        return (exitCode, serverCalls, output.ToString(), content);
    }

    private static void PrepareStorage(string storage, LoggingScenario scenario)
    {
        if (scenario == LoggingScenario.BlockedDirectory)
        {
            File.WriteAllText(storage, string.Empty);
            return;
        }
        Directory.CreateDirectory(storage);
        if (scenario == LoggingScenario.BlockedFile)
        {
            for (int offset = -1; offset <= 1; offset++)
            {
                string date = DateTime.Now.AddDays(offset).ToString(
                    "yyyyMMdd", CultureInfo.InvariantCulture);
                Directory.CreateDirectory(Path.Combine(storage, "server-" + date + ".log"));
            }
        }
    }

    private static LogEvent CreateFailingEvent()
    {
        return new LogEvent(DateTimeOffset.Now, LogEventLevel.Error, null,
            new MessageTemplateParser().Parse("The file event contains {BrokenValue}."),
            new[] { new LogEventProperty("BrokenValue", new FailingLogValueStub()) });
    }

    public enum LoggingScenario
    {
        None,
        BlockedDirectory,
        BlockedFile,
        RuntimeSinkFailure
    }

    private sealed class FailingLogValueStub : LogEventPropertyValue
    {
        public override void Render(TextWriter output, string? format = null,
            IFormatProvider? formatProvider = null)
        {
            throw new IOException(PrivateDetail);
        }
    }
}
