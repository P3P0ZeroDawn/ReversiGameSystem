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

        Assert.AreEqual<Exception?>(null, diagnostic.InnerException);
        Assert.AreEqual(0, diagnostic.Data.Count);
        Assert.IsTrue(output.Contains(typeof(InvalidOperationException).FullName));
        Assert.IsTrue(output.Contains(typeof(TimeoutException).FullName));
        Assert.IsTrue(output.Contains(nameof(CaptureFailure)));
        Assert.IsFalse(output.Contains("private-"));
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
