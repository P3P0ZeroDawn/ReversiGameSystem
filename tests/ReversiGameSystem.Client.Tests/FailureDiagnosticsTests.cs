using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.ServiceModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Infrastructure;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class FailureDiagnosticsTests
{
    [TestMethod]
    public void ForLogging_SourceLocation_OmitsDirectory()
    {
        Exception failure = CaptureSourceFailure();
        StackFrame frame = new StackTrace(failure, true).GetFrame(0)
            ?? throw new InvalidOperationException("The test failure has no source frame.");
        string directory = Path.GetDirectoryName(frame.GetFileName())
            ?? throw new InvalidOperationException("The test requires source symbols.");

        string output = FailureDiagnostics.ForLogging(failure).Message;

        Assert.DoesNotContain(directory, output);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ForLogging_SourceLocation_PreservesMethodFileAndLine(bool innerFailure)
    {
        Exception failure = CaptureSourceFailure();
        Exception selected = innerFailure ? failure.InnerException! : failure;
        StackFrame frame = new StackTrace(selected, true).GetFrame(0)
            ?? throw new InvalidOperationException("The test failure has no source frame.");
        string path = frame.GetFileName()
            ?? throw new InvalidOperationException("The test requires source symbols.");
        string expected = selected.StackTrace!.Replace(path, Path.GetFileName(path));

        string output = FailureDiagnostics.ForLogging(failure).Message;

        Assert.Contains(expected, output);
    }

    private static Exception CaptureSourceFailure()
    {
        try
        {
            throw new IOException("private-source-cause");
        }
        catch (IOException cause)
        {
            try
            {
                throw new InvalidOperationException("private-source-failure", cause);
            }
            catch (InvalidOperationException failure)
            {
                return failure;
            }
        }
    }

    [TestMethod]
    public void ForLogging_ThrownFailure_PreservesOnlySafeDiagnostics()
    {
        Exception failure = CaptureFailure();
        failure.Data.Add("Credential", "private-credential");

        Exception diagnostic = FailureDiagnostics.ForLogging(failure);
        string output = diagnostic.ToString();

        Assert.IsNull(diagnostic.InnerException);
        Assert.IsEmpty(diagnostic.Data);
        Assert.Contains(typeof(InvalidOperationException).FullName, output);
        Assert.Contains(typeof(TimeoutException).FullName, output);
        Assert.Contains(nameof(CaptureFailure), output);
        Assert.DoesNotContain("private-", output);
    }

    private static Exception CaptureFailure()
    {
        try
        {
            throw new InvalidOperationException("private-provider-value",
                new TimeoutException("private-provider-cause"));
        }
        catch (InvalidOperationException exception)
        {
            return exception;
        }
    }

    [TestMethod]
    [DataRow(SocketError.HostNotFound, "Remote host name could not be resolved.")]
    [DataRow(SocketError.ConnectionRefused, "Remote endpoint refused the connection.")]
    [DataRow(SocketError.TimedOut, "Network connection attempt timed out.")]
    public void ForLogging_SocketFailure_IncludesSafeSocketDiagnostic(
        SocketError socketError,
        string expectedDescription)
    {
        SocketException failure = new SocketException((int)socketError);

        Exception diagnostic = FailureDiagnostics.ForLogging(failure);

        Assert.Contains(expectedDescription, diagnostic.Message);
    }

    [TestMethod]
    public void ForLogging_ServiceFault_IncludesServerCorrelationWithoutPrivateMessage()
    {
        FaultException<Proxy.ServiceFault> failure =
            new FaultException<Proxy.ServiceFault>(
                new Proxy.ServiceFault { CorrelationId = "server-corr-42" },
                "private-fault-reason");

        Exception diagnostic = FailureDiagnostics.ForLogging(failure);

        Assert.Contains("CorrelationId=server-corr-42", diagnostic.Message);
        Assert.DoesNotContain("private-", diagnostic.Message);
    }
}
