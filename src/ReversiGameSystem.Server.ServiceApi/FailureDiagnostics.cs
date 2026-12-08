using System;
using System.Collections.ObjectModel;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Players;

namespace ReversiGameSystem.Server.ServiceApi;

/// <summary>Formats bounded exception chains without provider messages or private data.</summary>
public static class FailureDiagnostics
{
    private static bool s_hasDiagnosticFailures;

    /// <summary>
    /// Indicates whether fallback output has failed during this process lifetime.
    /// </summary>
    public static bool HasDiagnosticFailures
    {
        get
        {
            return Volatile.Read(ref s_hasDiagnosticFailures);
        }
    }

    /// <summary>Preserves failure types, status codes and stack locations.</summary>
    /// <param name="exception">The captured failure.</param>
    /// <returns>
    /// A diagnostic description containing only approved context and no exception messages.
    /// </returns>
    public static string Describe(Exception exception)
    {
        const int MaximumDepth = 8;
        StringBuilder diagnostic = new StringBuilder();
        Exception? current = exception;
        for (int depth = 0; current != null && depth < MaximumDepth; depth++)
        {
            AppendException(diagnostic, current);

            if (current is AggregateException aggregateException)
            {
                ReadOnlyCollection<Exception> innerExceptions =
                    aggregateException.Flatten().InnerExceptions;
                int limit = Math.Min(innerExceptions.Count, MaximumDepth);
                for (int index = 0; index < limit; index++)
                {
                    Exception inner = innerExceptions[index];
                    AppendException(diagnostic, inner);
                }

                break;
            }

            current = current.InnerException;
        }

        return diagnostic.ToString();
    }

    private static void AppendException(StringBuilder diagnostic, Exception error)
    {
        diagnostic.Append(error.GetType().FullName);
        diagnostic.Append(" HResult=").Append(error.HResult).AppendLine();
        if (error is SqlException)
        {
            diagnostic.AppendLine("The database operation could not be completed.");
        }

        if (error.Data[FailureContext.AffectedAccountIdKey] is long accountId && accountId > 0)
        {
            diagnostic.Append("AffectedAccountId: ")
                .AppendLine(accountId.ToString(CultureInfo.InvariantCulture));
        }
        if (error.Data[FailureContext.ImageFailureReasonKey] is ImageFailureReason reason
            && Enum.IsDefined(typeof(ImageFailureReason), reason))
        {
            diagnostic.Append("ImageFailure: ").AppendLine(reason.ToString());
        }
        diagnostic.AppendLine(error.StackTrace);
    }

    /// <summary>
    /// Writes bounded fallback diagnostics to stderr when the primary logger fails.
    /// </summary>
    /// <param name="context">The operation or process context description.</param>
    /// <param name="originalError">The original failure, if available.</param>
    /// <param name="loggingFailure">The exception thrown by the primary logger.</param>
    public static void WriteLoggerFallback(
        string context,
        Exception? originalError,
        Exception loggingFailure)
    {
        try
        {
            Console.Error.WriteLine($"{DateTime.UtcNow:O} [Error] "
                + $"{typeof(FailureDiagnostics).FullName} {context}");
            if (originalError != null)
            {
                Console.Error.WriteLine("Original error:");
                Console.Error.WriteLine(Describe(originalError));
            }

            Console.Error.WriteLine("Logging failure:");
            Console.Error.WriteLine(Describe(loggingFailure));
        }
        catch (IOException)
        {
            Volatile.Write(ref s_hasDiagnosticFailures, true);
        }
        catch (ObjectDisposedException)
        {
            Volatile.Write(ref s_hasDiagnosticFailures, true);
        }
    }
}
