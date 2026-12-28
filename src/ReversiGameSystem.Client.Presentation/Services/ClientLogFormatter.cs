using System.Globalization;
using System.IO;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Diagnostics;
using ReversiGameSystem.Infrastructure;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Display;

namespace ReversiGameSystem.Services;

internal sealed class ClientLogFormatter : ITextFormatter
{
    private const string MessageTemplate = "{SourceContext} {Message:lj}{NewLine}";
    private readonly MessageTemplateTextFormatter _messageFormatter =
        new MessageTemplateTextFormatter(MessageTemplate, CultureInfo.InvariantCulture);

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
            output.WriteLine(FailureDiagnostics.ForLogging(logEvent.Exception).Message);
        }
    }
}
