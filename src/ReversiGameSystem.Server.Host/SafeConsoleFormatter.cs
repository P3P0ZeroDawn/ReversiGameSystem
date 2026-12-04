using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;
using ReversiGameSystem.Server.ServiceApi;

namespace ReversiGameSystem.Server.Host;

public sealed class SafeConsoleFormatter : ConsoleFormatter
{
    public const string FormatterName = "safe-diagnostics";

    public SafeConsoleFormatter() : base(FormatterName)
    {
    }

    public override void Write<TState>(in LogEntry<TState> logEntry,
        IExternalScopeProvider? scopeProvider, TextWriter textWriter)
    {
        textWriter.Write(DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        textWriter.Write(' ');
        textWriter.Write(logEntry.LogLevel);
        textWriter.Write(": ");
        textWriter.Write(logEntry.Category);
        textWriter.Write('[');
        textWriter.Write(logEntry.EventId.Id);
        textWriter.Write("] ");
        scopeProvider?.ForEachScope(WriteScope, textWriter);
        textWriter.WriteLine(logEntry.Formatter(logEntry.State, null));
        if (logEntry.Exception != null)
        {
            textWriter.Write(FailureDiagnostics.Describe(logEntry.Exception));
        }
    }

    private static void WriteScope(object? scope, TextWriter writer)
    {
        writer.Write("=> ");
        if (scope is IEnumerable<KeyValuePair<string, object?>> properties)
        {
            foreach (KeyValuePair<string, object?> property in properties)
            {
                if (property.Key == "{OriginalFormat}")
                {
                    continue;
                }
                writer.Write(property.Key);
                writer.Write('=');
                writer.Write(property.Value);
                writer.Write(' ');
            }
        }
        else
        {
            writer.Write(scope);
            writer.Write(' ');
        }
    }
}
