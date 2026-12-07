using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;

namespace ReversiGameSystem.Server.Tests.TestDoubles;

internal sealed class RecordingLogger<T> : ILogger<T>
{
    private readonly ConcurrentQueue<RecordedLogEntry> _entries =
        new ConcurrentQueue<RecordedLogEntry>();

    public IReadOnlyList<RecordedLogEntry> Entries
    {
        get
        {
            return _entries.ToArray();
        }
    }

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    public bool IsEnabled(LogLevel logLevel)
    {
        return logLevel != LogLevel.None;
    }

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel))
        {
            return;
        }

        string message = formatter(state, exception);
        _entries.Enqueue(new RecordedLogEntry(logLevel, message, exception));
    }
}

internal sealed class RecordedLogEntry
{
    public RecordedLogEntry(LogLevel level, string message, Exception? exception)
    {
        Level = level;
        Message = message;
        Exception = exception;
    }

    public LogLevel Level { get; }

    public string Message { get; }

    public Exception? Exception { get; }
}
