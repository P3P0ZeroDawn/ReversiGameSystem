using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Security.Authentication;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Players;
using ReversiGameSystem.Server.ServiceApi;

namespace ReversiGameSystem.Server.Tests.UnitTests.Services;

[TestClass]
[TestCategory("Unit")]
public sealed class FailureDiagnosticsTests
{
    [TestMethod]
    public void Describe_SourceLocation_OmitsDirectory()
    {
        Exception failure = CaptureSourceFailure();
        StackFrame frame = new StackTrace(failure, true).GetFrame(0)
            ?? throw new InvalidOperationException("The test failure has no source frame.");
        string directory = Path.GetDirectoryName(frame.GetFileName())
            ?? throw new InvalidOperationException("The test requires source symbols.");

        string output = FailureDiagnostics.Describe(failure);

        Assert.DoesNotContain(directory, output);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Describe_SourceLocation_PreservesMethodFileAndLine(bool innerFailure)
    {
        Exception failure = CaptureSourceFailure();
        Exception selected = innerFailure ? failure.InnerException! : failure;
        StackFrame frame = new StackTrace(selected, true).GetFrame(0)
            ?? throw new InvalidOperationException("The test failure has no source frame.");
        string path = frame.GetFileName()
            ?? throw new InvalidOperationException("The test requires source symbols.");
        string expected = selected.StackTrace!.Replace(path, Path.GetFileName(path));

        string output = FailureDiagnostics.Describe(failure);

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
    [DataRow("System.InvalidOperationException")]
    [DataRow("System.TimeoutException")]
    [DataRow("HResult=")]
    public void Describe_NestedProviderFailure_IncludesRequiredDiagnostics(string expectedToken)
    {
        Exception failure = CreateNestedFailure();
        bool expectedContains = true;

        string diagnostic = FailureDiagnostics.Describe(failure);
        bool actualContains = diagnostic.Contains(expectedToken);

        Assert.AreEqual(expectedContains, actualContains);
    }

    [TestMethod]
    public void Describe_NestedProviderFailure_ExcludesPrivateData()
    {
        Exception failure = CreateNestedFailure();
        bool expectedContains = false;

        string diagnostic = FailureDiagnostics.Describe(failure);
        bool actualContains = diagnostic.Contains("private-");

        Assert.AreEqual(expectedContains, actualContains);
    }

    [TestMethod]
    [DataRow("AffectedAccountId: 12")]
    [DataRow("ImageFailure: FileNotFound")]
    public void Describe_ImageFailure_IncludesApprovedContext(string expectedContext)
    {
        IOException failure = new IOException("private-storage-location");
        FailureContext.SetDiagnosticValueIfWritable(
            failure, FailureContext.AffectedAccountIdKey, 12L);
        FailureContext.SetDiagnosticValueIfWritable(failure, FailureContext.ImageFailureReasonKey,
            ImageFailureReason.FileNotFound);

        string actualDiagnostic = FailureDiagnostics.Describe(failure);

        Assert.Contains(expectedContext, actualDiagnostic);
    }

    [TestMethod]
    public void Describe_ContextWithUnexpectedTypes_OmitsPrivateData()
    {
        IOException failure = new IOException("private-storage-location");
        failure.Data[FailureContext.AffectedAccountIdKey] = "private-account-data";
        failure.Data[FailureContext.ImageFailureReasonKey] = "private-image-path";
        failure.Data["ImagePath"] = "private-storage-path";

        string actualDiagnostic = FailureDiagnostics.Describe(failure);

        Assert.DoesNotContain("private-", actualDiagnostic);
    }

    [TestMethod]
    public void Describe_UndefinedImageReason_OmitsUnapprovedValue()
    {
        IOException failure = new IOException();
        failure.Data[FailureContext.ImageFailureReasonKey] = (ImageFailureReason)(-1);

        string actualDiagnostic = FailureDiagnostics.Describe(failure);

        Assert.DoesNotContain("ImageFailure:", actualDiagnostic);
    }

    [TestMethod]
    public void Describe_AggregateFailure_PreservesApprovedInnerContext()
    {
        IOException cause = new IOException("private-storage-location");
        cause.Data[FailureContext.ImageFailureReasonKey] = ImageFailureReason.InvalidContent;
        AggregateException failure = new AggregateException(cause);

        string actualDiagnostic = FailureDiagnostics.Describe(failure);

        Assert.Contains("ImageFailure: InvalidContent", actualDiagnostic);
    }

    private static Exception CreateNestedFailure()
    {
        Exception cause = new TimeoutException("private-provider-message");
        Exception failure = new InvalidOperationException("private-configuration-value", cause);
        failure.Data.Add("Credential", "private-credential");
        return failure;
    }
    [TestMethod]
    [DataRow(ImageFailureReason.WriteFailure)]
    [DataRow(ImageFailureReason.DeleteFailure)]
    public void Describe_ImageStorageFailure_PreservesApprovedReason(ImageFailureReason reason)
    {
        IOException failure = new IOException("private-storage-location");
        failure.Data[FailureContext.ImageFailureReasonKey] = reason;

        string actualDiagnostic = FailureDiagnostics.Describe(failure);

        Assert.Contains("ImageFailure: " + reason, actualDiagnostic);
    }

    [TestMethod]
    public void Describe_TimeoutFailure_IncludesSafeMessageWithoutPrivateData()
    {
        TimeoutException failure = new TimeoutException("private-timeout-detail");

        string actualDiagnostic = FailureDiagnostics.Describe(failure);

        Assert.Contains("The operation timed out.", actualDiagnostic);
        Assert.DoesNotContain("private-", actualDiagnostic);
    }

    [TestMethod]
    [DataRow(18456, "Database authentication or permission check failed.")]
    [DataRow(229, "Database authentication or permission check failed.")]
    [DataRow(4060, "Database could not be opened or is unavailable.")]
    [DataRow(208, "Database schema object is missing or uninitialized.")]
    [DataRow(-2, "Database operation timed out.")]
    [DataRow(53, "Database server is unreachable or the connection was lost.")]
    [DataRow(1205, "Database transaction failed due to a deadlock.")]
    [DataRow(2627, "Database unique constraint violation occurred.")]
    [DataRow(547, "Database referential or check constraint violation occurred.")]
    [DataRow(99999, "The database operation could not be completed.")]
    public void DescribeSqlErrorCode_KnownAndUnknownNumbers_ReturnsSafeDescription(
        int sqlErrorNumber,
        string expectedDescription)
    {
        string actualDescription = FailureDiagnostics.DescribeSqlErrorCode(sqlErrorNumber);

        Assert.AreEqual(expectedDescription, actualDescription);
    }

    [TestMethod]
    [DataRow(SocketError.HostNotFound, "Remote host name could not be resolved.")]
    [DataRow(SocketError.NetworkUnreachable, "Remote network or host is unreachable.")]
    [DataRow(SocketError.ConnectionRefused, "Remote endpoint refused the connection.")]
    [DataRow(SocketError.TimedOut, "Network connection attempt timed out.")]
    [DataRow(SocketError.ConnectionReset, "Network connection was reset or aborted.")]
    [DataRow(SocketError.AccessDenied, "A network socket failure occurred.")]
    public void Describe_SocketFailure_IncludesSafeSocketDiagnostic(
        SocketError socketError,
        string expectedDescription)
    {
        SocketException failure = new SocketException((int)socketError);

        string actualDiagnostic = FailureDiagnostics.Describe(failure);

        Assert.Contains(expectedDescription, actualDiagnostic);
    }

    [TestMethod]
    public void Describe_AuthenticationFailure_IncludesSafeMessageWithoutPrivateData()
    {
        AuthenticationException failure =
            new AuthenticationException("private-smtp-credential");

        string actualDiagnostic = FailureDiagnostics.Describe(failure);

        Assert.Contains("Authentication with the remote endpoint failed.", actualDiagnostic);
        Assert.DoesNotContain("private-", actualDiagnostic);
    }

    [TestMethod]
    [DataRow(SmtpFailureStage.Connect, "SMTP connection to the mail server failed.")]
    [DataRow(SmtpFailureStage.Authenticate, "SMTP authentication failed.")]
    [DataRow(SmtpFailureStage.Send, "SMTP message delivery failed.")]
    public void Describe_SmtpFailureStage_IncludesSafeStageMessage(
        SmtpFailureStage stage,
        string expectedDescription)
    {
        IOException failure = new IOException("private-smtp-detail");
        FailureContext.SetDiagnosticValueIfWritable(
            failure, FailureContext.SmtpFailureStageKey, stage);

        string actualDiagnostic = FailureDiagnostics.Describe(failure);

        Assert.Contains(expectedDescription, actualDiagnostic);
    }
}
