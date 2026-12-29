using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Sockets;
using System.ServiceModel;
using System.Text;

namespace ReversiGameSystem.Infrastructure;

internal static class FailureDiagnostics
{
    private static readonly char[] SourcePathSeparators = { '\\', '/' };

    internal static Exception ForLogging(Exception exception)
    {
        const int MaximumFailures = 8;
        StringBuilder diagnostic = new StringBuilder();
        List<Exception> failures = new List<Exception> { exception };
        for (int index = 0; index < failures.Count && index < MaximumFailures; index++)
        {
            Exception current = failures[index];
            diagnostic.Append(current.GetType().FullName);
            diagnostic.Append(" HResult=").Append(current.HResult).AppendLine();
            AppendSafeSummary(diagnostic, current);
            diagnostic.AppendLine(SanitizeStackTrace(current));
            AppendInnerFailures(failures, current, MaximumFailures);
        }

        return new Exception(diagnostic.ToString());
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

    private static void AppendSafeSummary(StringBuilder diagnostic, Exception current)
    {
        if (current is FaultException<ServerProxy.ServiceFault> serviceFault)
        {
            string correlationId = serviceFault.Detail?.CorrelationId ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(correlationId))
            {
                diagnostic.Append("CorrelationId=").AppendLine(correlationId.Trim());
            }
            diagnostic.AppendLine("The server reported an unexpected service failure.");
        }
        else if (current is SocketException socketException)
        {
            diagnostic.Append("SocketError=")
                .AppendLine(socketException.SocketErrorCode.ToString());
            diagnostic.AppendLine(DescribeSocketErrorCode(socketException.SocketErrorCode));
        }
        else if (current is TimeoutException)
        {
            diagnostic.AppendLine("The operation timed out.");
        }
        else if (current is CommunicationException && current is not FaultException)
        {
            diagnostic.AppendLine("A WCF communication failure occurred.");
        }
    }

    private static void AppendInnerFailures(
        List<Exception> failures,
        Exception current,
        int maximumFailures)
    {
        if (current is AggregateException aggregate)
        {
            foreach (Exception inner in aggregate.InnerExceptions)
            {
                if (failures.Count < maximumFailures)
                {
                    failures.Add(inner);
                }
            }
        }
        else if (current.InnerException != null && failures.Count < maximumFailures)
        {
            failures.Add(current.InnerException);
        }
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
}
