using System;
using System.IO;
using ReversiGameSystem.Server.ServiceApi;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Display;

namespace ReversiGameSystem.Server.Host;

internal sealed class SafeFileFormatter : ITextFormatter
{
    private const string RawExceptionTokenPrefix = "{Exception";
    private readonly MessageTemplateTextFormatter _messageFormatter;

    internal SafeFileFormatter(string outputTemplate)
    {
        if (outputTemplate == null)
        {
            throw new ArgumentNullException(nameof(outputTemplate));
        }
        if (outputTemplate.IndexOf(RawExceptionTokenPrefix, StringComparison.Ordinal) >= 0)
        {
            throw new ArgumentException(
                "Raw exception output is not allowed.", nameof(outputTemplate));
        }
        _messageFormatter = new MessageTemplateTextFormatter(
            outputTemplate, System.Globalization.CultureInfo.InvariantCulture);
    }

    public void Format(LogEvent logEvent, TextWriter output)
    {
        _messageFormatter.Format(logEvent, output);
        if (logEvent.Exception != null)
        {
            output.WriteLine(FailureDiagnostics.Describe(logEvent.Exception));
        }
    }
}
