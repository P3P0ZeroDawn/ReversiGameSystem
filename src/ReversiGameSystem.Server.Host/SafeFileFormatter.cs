using System;
using System.Globalization;
using System.IO;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Diagnostics;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.ServiceApi;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Display;

namespace ReversiGameSystem.Server.Host;

internal sealed class SafeFileFormatter : ITextFormatter
{
    private const string RawExceptionTokenPrefix = "{Exception";
    private readonly MessageTemplateTextFormatter _messageFormatter;

    internal SafeFileFormatter(string messageTemplate)
    {
        if (messageTemplate == null)
        {
            throw new ArgumentNullException(nameof(messageTemplate));
        }
        if (messageTemplate.IndexOf(RawExceptionTokenPrefix, StringComparison.Ordinal) >= 0)
        {
            throw new ArgumentException(
                "Raw exception output is not allowed.", nameof(messageTemplate));
        }
        _messageFormatter = new MessageTemplateTextFormatter(
            messageTemplate, CultureInfo.InvariantCulture);
    }

    public void Format(LogEvent logEvent, TextWriter output)
    {
        string level = logEvent.Level switch
        {
            LogEventLevel.Verbose => nameof(LogLevel.Trace),
            LogEventLevel.Fatal => nameof(LogLevel.Critical),
            _ => logEvent.Level.ToString()
        };
        output.Write(LogTimestampFormatter.Format(logEvent.Timestamp));
        output.Write(" [");
        output.Write(level);
        output.Write("] ");
        _messageFormatter.Format(logEvent, output);
        if (logEvent.Exception != null)
        {
            output.WriteLine(FailureDiagnostics.Describe(logEvent.Exception));
        }
    }
}
