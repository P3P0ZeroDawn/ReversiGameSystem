using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Infrastructure;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

namespace ReversiGameSystem.Services;

internal sealed class ClientLogFile : ILogEventSink, IDisposable
{
    private const int RetainedCompletedFileCount = 7;
    private const int SharingViolationHResult = -2147024864;
    private const int LockViolationHResult = -2147024863;
    private const string LogFilePattern =
        "client-????????-??????-????????????????????????????????.log";
    private const string ClosedMessage = "Client logging stopped.";
    private const string CloseFailureMessage = "Client log shutdown failed.";
    private const string RetentionFailureMessage = "Completed client log cleanup failed.";
    private readonly string _filePath;
    private readonly EmergencyFailureLog _emergencyLog;
    private readonly ClientLogFormatter _formatter = new ClientLogFormatter();
    private readonly object _logFileLock = new object();
    private Logger? _fileLogger;
    private bool _disposed;

    private ClientLogFile(string filePath, EmergencyFailureLog emergencyLog)
    {
        _filePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
        _emergencyLog = emergencyLog ?? throw new ArgumentNullException(nameof(emergencyLog));
    }

    internal static ILoggerProvider CreateProvider(string filePath)
    {
        return CreateProvider(filePath, new EmergencyFailureLog());
    }

    internal static ILoggerProvider CreateProvider(
        string filePath, EmergencyFailureLog emergencyLog)
    {
        ClientLogFile file = new ClientLogFile(filePath, emergencyLog);
        Logger logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .Enrich.FromLogContext()
            .AuditTo.Sink(file)
            .CreateLogger();
        return new SerilogLoggerProvider(logger, dispose: true);
    }

    public void Emit(LogEvent logEvent)
    {
        lock (_logFileLock)
        {
            if (_disposed)
            {
                return;
            }
            try
            {
                if (_fileLogger == null)
                {
                    _fileLogger = new LoggerConfiguration()
                        .MinimumLevel.Information()
                        .AuditTo.File(_formatter, _filePath)
                        .CreateLogger();
                    RemoveCompletedLogs();
                }
                _fileLogger.Write(logEvent);
            }
            catch (Exception failure) when (failure is IOException
                or UnauthorizedAccessException or SecurityException)
            {
                using StringWriter entry = new StringWriter(CultureInfo.InvariantCulture);
                _formatter.Format(logEvent, entry);
                if (!_emergencyLog.PersistEntry(entry.ToString(), failure))
                {
                    throw;
                }
            }
        }
    }

    private void RemoveCompletedLogs()
    {
        string directory = Path.GetDirectoryName(_filePath)
            ?? throw new InvalidOperationException("The log directory is unavailable.");
        string[] paths = Directory.GetFiles(directory, LogFilePattern)
            .OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
        int completedFileCount = 0;
        foreach (string path in paths)
        {
            try
            {
                using FileStream completedFile = new FileStream(path, FileMode.Open,
                    FileAccess.ReadWrite, FileShare.Read | FileShare.Delete);
                completedFileCount++;
                if (completedFileCount > RetainedCompletedFileCount)
                {
                    File.Delete(path);
                }
            }
            catch (IOException failure) when (failure.HResult is SharingViolationHResult
                or LockViolationHResult)
            {
                continue;
            }
            catch (FileNotFoundException)
            {
                continue;
            }
        }
    }

    public void Dispose()
    {
        lock (_logFileLock)
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            if (_fileLogger == null)
            {
                return;
            }
            string failureContext = CloseFailureMessage;
            try
            {
                try
                {
                    _fileLogger.ForContext<ClientLogFile>().Information(ClosedMessage);
                }
                finally
                {
                    _fileLogger.Dispose();
                }
                failureContext = RetentionFailureMessage;
                RemoveCompletedLogs();
            }
            catch (Exception failure) when (failure is IOException
                or UnauthorizedAccessException or SecurityException)
            {
                if (!_emergencyLog.PersistEntry(failureContext, failure))
                {
                    throw;
                }
            }
        }
    }
}
