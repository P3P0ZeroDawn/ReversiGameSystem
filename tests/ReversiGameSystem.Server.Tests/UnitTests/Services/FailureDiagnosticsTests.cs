using System;
using System.IO;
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

}
