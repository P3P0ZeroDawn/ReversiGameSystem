using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Infrastructure;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class FailureDiagnosticsTests
{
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
}
