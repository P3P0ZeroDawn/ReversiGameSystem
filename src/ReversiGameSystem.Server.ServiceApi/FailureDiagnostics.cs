using System;
using System.Collections.ObjectModel;
using System.Data.Common;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Players;

namespace ReversiGameSystem.Server.ServiceApi;

/// <summary>Formats bounded exception chains without provider messages or private data.</summary>
public static class FailureDiagnostics
{
    private static readonly char[] SourcePathSeparators = { '\\', '/' };

    private static bool _hasDiagnosticFailures;

    /// <summary>
    /// Indicates whether fallback output has failed during this process lifetime.
    /// </summary>
    public static bool HasDiagnosticFailures
    {
        get
        {
            return Volatile.Read(ref _hasDiagnosticFailures);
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

    private static string SanitizeStackTrace(Exception error)
    {
        string trace = error.StackTrace ?? string.Empty;
        StackFrame[] frames = new StackTrace(error, true).GetFrames()
            ?? Array.Empty<StackFrame>();
        foreach (StackFrame frame in frames)
        {
            string? path = frame.GetFileName();
            if (!string.IsNullOrEmpty(path))
            {
                int separator = path.LastIndexOfAny(SourcePathSeparators);
                trace = trace.Replace(path, path.Substring(separator + 1));
            }
        }
        return trace;
    }

    private static void AppendException(StringBuilder diagnostic, Exception error)
    {
        diagnostic.Append(error.GetType().FullName);
        diagnostic.Append(" HResult=").Append(error.HResult).AppendLine();
        AppendSafeFailureSummary(diagnostic, error);
        AppendApprovedContext(diagnostic, error);
        diagnostic.AppendLine(SanitizeStackTrace(error));
    }

    private static void AppendSafeFailureSummary(StringBuilder diagnostic, Exception error)
    {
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
        else if (error is SocketException socketException)
        {
            diagnostic.Append("SocketError=")
                .AppendLine(socketException.SocketErrorCode.ToString());
            diagnostic.AppendLine(DescribeSocketErrorCode(socketException.SocketErrorCode));
        }
        else if (error is AuthenticationException)
        {
            diagnostic.AppendLine("Authentication with the remote endpoint failed.");
        }
    }

    private static void AppendApprovedContext(StringBuilder diagnostic, Exception error)
    {
        if (error.Data[FailureContext.AffectedAccountIdKey] is long accountId && accountId > 0)
        {
            diagnostic.Append("AffectedAccountId: ")
                .AppendLine(accountId.ToString(CultureInfo.InvariantCulture));
        }
        if (error.Data[FailureContext.MatchIdKey] is long matchId && matchId > 0)
        {
            diagnostic.Append("MatchId: ")
                .AppendLine(matchId.ToString(CultureInfo.InvariantCulture));
        }
        if (error.Data[FailureContext.MatchDataFailureKey] is StoredMatchFailureReason matchFailure
            && Enum.IsDefined(typeof(StoredMatchFailureReason), matchFailure))
        {
            diagnostic.Append("MatchDataFailure: ").AppendLine(matchFailure.ToString());
        }
        if (error.Data[FailureContext.ImageFailureReasonKey] is ImageFailureReason reason
            && Enum.IsDefined(typeof(ImageFailureReason), reason))
        {
            diagnostic.Append("ImageFailure: ").AppendLine(reason.ToString());
        }
        if (error.Data[FailureContext.SmtpFailureStageKey] is SmtpFailureStage smtpStage
            && Enum.IsDefined(typeof(SmtpFailureStage), smtpStage))
        {
            diagnostic.AppendLine(DescribeSmtpStage(smtpStage));
        }
    }

    private static string DescribeSmtpStage(SmtpFailureStage stage)
    {
        string description = stage switch
        {
            SmtpFailureStage.Connect => "SMTP connection to the mail server failed.",
            SmtpFailureStage.Authenticate => "SMTP authentication failed.",
            SmtpFailureStage.Send => "SMTP message delivery failed.",
            _ => "An SMTP operation failed."
        };
        return description;
    }

    internal static string DescribeSqlErrorCode(int errorNumber)
    {
        string description = errorNumber switch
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
        return description;
    }

    private static string DescribeSocketErrorCode(SocketError socketError)
    {
        string description = socketError switch
        {
            SocketError.HostNotFound or SocketError.TryAgain or SocketError.NoData =>
                "Remote host name could not be resolved.",
            SocketError.NetworkUnreachable or SocketError.HostUnreachable =>
                "Remote network or host is unreachable.",
            SocketError.ConnectionRefused =>
                "Remote endpoint refused the connection.",
            SocketError.TimedOut =>
                "Network connection attempt timed out.",
            SocketError.ConnectionReset or SocketError.ConnectionAborted =>
                "Network connection was reset or aborted.",
            _ => "A network socket failure occurred."
        };
        return description;
    }

    /// <summary>
    /// Writes bounded fallback diagnostics to stderr when the primary logger fails.
    /// </summary>
    /// <param name="context">The operation or process context description.</param>
    /// <param name="originalError">The original failure, if available.</param>
    /// <param name="loggingFailure">The primary logger exception, if available.</param>
    public static void WriteLoggerFallback(
        string context,
        Exception? originalError,
        Exception? loggingFailure)
    {
        try
        {
            Console.Error.WriteLine($"{LogTimestampFormatter.Format(DateTimeOffset.Now)} [Error] "
                + $"{typeof(FailureDiagnostics).FullName} {context}");
            if (originalError != null)
            {
                Console.Error.WriteLine("Original error:");
                Console.Error.WriteLine(Describe(originalError));
            }

            if (loggingFailure != null)
            {
                Console.Error.WriteLine("Logging failure:");
                Console.Error.WriteLine(Describe(loggingFailure));
            }
        }
        catch (IOException)
        {
            Volatile.Write(ref _hasDiagnosticFailures, true);
        }
        catch (ObjectDisposedException)
        {
            Volatile.Write(ref _hasDiagnosticFailures, true);
        }
    }
}
