using System;
using System.Collections.ObjectModel;
using System.Data.Common;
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
        if (error is SqlException sqlException)
        {
            diagnostic.Append("SqlErrorNumber=")
                .Append(sqlException.Number.ToString(CultureInfo.InvariantCulture))
                .AppendLine();
            diagnostic.AppendLine(DescribeSqlErrorCode(sqlException.Number));
        }
        else if (error is DbException)
        {
            diagnostic.AppendLine("The database provider operation failed.");
        }
        else if (error is TimeoutException)
        {
            diagnostic.AppendLine("The operation timed out.");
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

    internal static string DescribeSqlErrorCode(int errorNumber)
    {
        return errorNumber switch
        {
            18456 or 229 or 230 or 262 or 297 or 15247 =>
                "Database authentication or permission check failed.",
            4060 => "Database could not be opened or is unavailable.",
            208 or 2812 => "Database schema object is missing or uninitialized.",
            -2 => "Database operation timed out.",
            -1 or 2 or 40 or 53 or 233 or 10053 or 10054 or 10060 or 10061 or 11001 =>
                "Database server is unreachable or the connection was lost.",
            1205 => "Database transaction failed due to a deadlock.",
            2601 or 2627 => "Database unique constraint violation occurred.",
            547 => "Database referential or check constraint violation occurred.",
            _ => "The database operation could not be completed."
        };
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
