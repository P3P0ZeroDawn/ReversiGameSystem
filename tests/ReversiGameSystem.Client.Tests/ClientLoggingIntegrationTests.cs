using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.ServiceModel;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class ClientLoggingIntegrationTests
{
    private const int RetainedCompletedFiles = 7;
    private const int ExcessCompletedFiles = 9;
    private const string Message = "A client execution test.";
    private string _directory = string.Empty;

    [TestInitialize]
    public void CreateLogDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(),
            nameof(ClientLoggingIntegrationTests) + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteLogDirectory()
    {
        Directory.Delete(_directory, true);
    }

    [TestMethod]
    public void StartExecution_ExcessCompletedFiles_KeepsSevenNewest()
    {
        string[] completedFiles = CreateCompletedLogs();
        string activePath = CreateLogPath();
        using ILoggerProvider provider = ClientLogFile.CreateProvider(activePath);

        provider.CreateLogger(nameof(ClientLoggingIntegrationTests)).LogInformation(Message);

        string[] remaining = completedFiles.Where(File.Exists).ToArray();
        Assert.AreSequenceEqual(
            completedFiles.Skip(ExcessCompletedFiles - RetainedCompletedFiles).ToArray(),
            remaining);
    }

    [TestMethod]
    public void StartExecution_OlderActiveFile_DoesNotDeleteIt()
    {
        string activePath = CreateLogPath();
        using ILoggerProvider active = ClientLogFile.CreateProvider(activePath);
        active.CreateLogger(nameof(ClientLoggingIntegrationTests)).LogInformation(Message);
        CreateCompletedLogs();
        using ILoggerProvider next = ClientLogFile.CreateProvider(CreateLogPath());

        next.CreateLogger(nameof(ClientLoggingIntegrationTests)).LogInformation(Message);

        Assert.IsTrue(File.Exists(activePath));
    }

    [TestMethod]
    public void StartExecution_AnotherActiveFile_KeepsSevenCompletedFiles()
    {
        using ILoggerProvider active = ClientLogFile.CreateProvider(CreateLogPath());
        active.CreateLogger(nameof(ClientLoggingIntegrationTests)).LogInformation(Message);
        string[] completedFiles = CreateCompletedLogs();
        using ILoggerProvider next = ClientLogFile.CreateProvider(CreateLogPath());

        next.CreateLogger(nameof(ClientLoggingIntegrationTests)).LogInformation(Message);

        Assert.AreEqual(RetainedCompletedFiles, completedFiles.Count(File.Exists));
    }

    [TestMethod]
    public void CloseExecution_NewlyCompletedFile_CountsTowardSeven()
    {
        CreateCompletedLogs();
        using (ILoggerProvider provider = ClientLogFile.CreateProvider(CreateLogPath()))
        {
            provider.CreateLogger(nameof(ClientLoggingIntegrationTests)).LogInformation(Message);
        }

        string[] remaining = Directory.GetFiles(_directory, "client-*.log");

        Assert.HasCount(RetainedCompletedFiles, remaining);
    }

    [TestMethod]
    public void CloseExecution_ActiveLongerThanOtherExecutions_KeepsItsLog()
    {
        string activePath = CreateLogPath();
        using (ILoggerProvider active = ClientLogFile.CreateProvider(activePath))
        {
            active.CreateLogger(nameof(ClientLoggingIntegrationTests)).LogInformation(Message);
            string[] completedFiles = CreateCompletedLogs();
            DateTime oldestCompletion = DateTime.UtcNow.AddDays(-1);
            foreach (string file in completedFiles)
            {
                File.SetLastWriteTimeUtc(file, oldestCompletion);
            }
        }

        Assert.IsTrue(File.Exists(activePath));
    }

    [TestMethod]
    public void CloseFactory_OwnedProvider_ClosesExecutionLog()
    {
        string path = CreateLogPath();
        using (ILoggerFactory factory = LoggerFactory.Create(builder =>
            builder.SetMinimumLevel(LogLevel.Information)))
        {
            factory.AddProvider(ClientLogFile.CreateProvider(path));
            factory.CreateLogger(nameof(ClientLoggingIntegrationTests)).LogInformation(Message);
        }

        using FileStream file = new FileStream(path, FileMode.Open,
            FileAccess.ReadWrite, FileShare.None);
        using StreamReader reader = new StreamReader(file);

        Assert.Contains("Client logging stopped.", reader.ReadToEnd());
    }

    [TestMethod]
    public void WriteEvent_ActiveFile_AllowsReadingWithWriteSharing()
    {
        string path = CreateLogPath();
        using ILoggerProvider provider = ClientLogFile.CreateProvider(path);
        provider.CreateLogger(nameof(ClientLoggingIntegrationTests)).LogInformation(Message);

        using FileStream file = new FileStream(path, FileMode.Open,
            FileAccess.Read, FileShare.ReadWrite);
        using StreamReader reader = new StreamReader(file);
        string entry = reader.ReadToEnd();

        Assert.Contains(Message, entry);
    }

    [TestMethod]
    public void StartExecution_UnrelatedFile_DoesNotDeleteIt()
    {
        string unrelatedPath = Path.Combine(_directory, "evidence.log");
        File.WriteAllText(unrelatedPath, Message);
        CreateCompletedLogs();
        using ILoggerProvider provider = ClientLogFile.CreateProvider(CreateLogPath());

        provider.CreateLogger(nameof(ClientLoggingIntegrationTests)).LogInformation(Message);

        Assert.IsTrue(File.Exists(unrelatedPath));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void RecordFailure_RemoteFault_DistinguishesIncidentFromRequest(bool primaryUnavailable)
    {
        const string RequestCorrelation = "request-correlation";
        string path = CreateLogPath();
        EmergencyFailureLog emergency = new EmergencyFailureLog(_directory, _directory);
        using ILoggerFactory factory = LoggerFactory.Create(builder =>
            builder.SetMinimumLevel(LogLevel.Information));
        factory.AddProvider(ClientLogFile.CreateProvider(
            primaryUnavailable ? _directory : path, emergency));
        ClientErrorHandler handler = new ClientErrorHandler(
            factory.CreateLogger<ClientErrorHandler>(),
            (title, message) => GC.KeepAlive(message), emergency);
        FaultException<ServerProxy.ServiceFault> fault =
            new FaultException<ServerProxy.ServiceFault>(
                new ServerProxy.ServiceFault { CorrelationId = RequestCorrelation });

        string incidentId = handler.RecordFailure(fault, "TestOperation", LogLevel.Error);

        string recordedPath = primaryUnavailable ? emergency.LastWrittenPath : path;
        using FileStream file = new FileStream(recordedPath, FileMode.Open,
            FileAccess.Read, FileShare.ReadWrite);
        using StreamReader reader = new StreamReader(file);
        Assert.Contains("ClientIncidentId: " + incidentId + ". CorrelationId: "
            + RequestCorrelation, reader.ReadToEnd());
    }

    [TestMethod]
    public void RecordFailure_FirstEmergencyDirectoryUnavailable_UsesSecondBackup()
    {
        const string RequestCorrelation = "second-backup-request";
        string blocker = Path.Combine(_directory, "blocked-emergency");
        File.WriteAllText(blocker, Message);
        string secondaryDirectory = Path.Combine(_directory, "secondary-emergency");
        EmergencyFailureLog emergency = new EmergencyFailureLog(
            Path.Combine(blocker, "logs"), secondaryDirectory);
        using ILoggerFactory factory = LoggerFactory.Create(builder =>
            builder.SetMinimumLevel(LogLevel.Information));
        factory.AddProvider(ClientLogFile.CreateProvider(_directory, emergency));
        ClientErrorHandler handler = new ClientErrorHandler(
            factory.CreateLogger<ClientErrorHandler>(),
            (title, message) => GC.KeepAlive(message), emergency);
        FaultException<ServerProxy.ServiceFault> fault =
            new FaultException<ServerProxy.ServiceFault>(
                new ServerProxy.ServiceFault { CorrelationId = RequestCorrelation });

        string incidentId = handler.RecordFailure(fault,
            nameof(RecordFailure_FirstEmergencyDirectoryUnavailable_UsesSecondBackup),
            LogLevel.Error);

        string backupPath = Path.Combine(secondaryDirectory,
            Path.GetFileName(emergency.LastWrittenPath));
        Assert.Contains("ClientIncidentId: " + incidentId + ". CorrelationId: "
            + RequestCorrelation, File.ReadAllText(backupPath));
    }

    [TestMethod]
    public void WriteEvent_AllStorageUnavailable_ReportsUnavailableDiagnostics()
    {
        string blocker = Path.Combine(_directory, "blocked");
        File.WriteAllText(blocker, Message);
        string unavailableDirectory = Path.Combine(blocker, "logs");
        EmergencyFailureLog emergency = new EmergencyFailureLog(
            unavailableDirectory, unavailableDirectory);
        using ILoggerFactory factory = LoggerFactory.Create(builder =>
            builder.SetMinimumLevel(LogLevel.Information));
        factory.AddProvider(ClientLogFile.CreateProvider(
            Path.Combine(unavailableDirectory, "client.log"), emergency));
        ClientErrorHandler handler = new ClientErrorHandler(
            factory.CreateLogger<ClientErrorHandler>(),
            (title, message) => GC.KeepAlive(message), emergency);

        handler.RecordFailure(new IOException("private-original-value"),
            nameof(WriteEvent_AllStorageUnavailable_ReportsUnavailableDiagnostics), LogLevel.Error);

        Assert.IsTrue(handler.DiagnosticsUnavailable);
    }

    private string CreateLogPath()
    {
        return Path.Combine(_directory, "client-"
            + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)
            + "-" + Guid.NewGuid().ToString("N") + ".log");
    }

    private string[] CreateCompletedLogs()
    {
        string[] paths = new string[ExcessCompletedFiles];
        DateTime completionTime = DateTime.UtcNow.AddMinutes(1);
        for (int index = 0; index < paths.Length; index++)
        {
            paths[index] = CreateLogPath();
            File.WriteAllText(paths[index], Message);
            File.SetLastWriteTimeUtc(paths[index], completionTime.AddSeconds(index));
        }
        return paths;
    }
}
