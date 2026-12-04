using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Players;
using ReversiGameSystem.Server.Host;
using Serilog.Events;
using Serilog.Parsing;

namespace ReversiGameSystem.Server.Tests.UnitTests.Host;

[TestClass]
[TestCategory("Unit")]
public sealed class SafeFileFormatterTests
{
    private const string PrivateDiagnostic = "private-provider-diagnostic";
    private const string OutputTemplate = "{Message:lj}{NewLine}";

    [TestMethod]
    public void Format_ProviderFailure_OmitsPrivateExceptionMessage()
    {
        string actualOutput = FormatProviderFailure();

        Assert.DoesNotContain(PrivateDiagnostic, actualOutput);
    }

    [TestMethod]
    public void Format_ProviderFailure_PreservesExceptionType()
    {
        string expectedType = typeof(InvalidOperationException).FullName;

        string actualOutput = FormatProviderFailure();

        Assert.Contains(expectedType, actualOutput);
    }

    [TestMethod]
    public void Constructor_RawExceptionTemplate_RejectsUnsafeConfiguration()
    {
        Action configure = () => new SafeFileFormatter("{Exception}");

        Assert.Throws<ArgumentException>(configure);
    }

    [TestMethod]
    [DataRow("AffectedAccountId: 12")]
    [DataRow("ImageFailure: FileNotFound")]
    public void Format_ImageFailure_PreservesApprovedContext(string expectedContext)
    {
        IOException failure = new IOException(PrivateDiagnostic);
        failure.Data[FailureContext.AffectedAccountIdKey] = 12L;
        failure.Data[FailureContext.ImageFailureReasonKey] = ImageFailureReason.FileNotFound;

        string actualOutput = FormatProviderFailure(failure);

        Assert.Contains(expectedContext, actualOutput);
    }

    private static string FormatProviderFailure(Exception? error = null)
    {
        Exception failure = error ?? new InvalidOperationException(PrivateDiagnostic);
        LogEvent logEvent = new LogEvent(DateTimeOffset.UtcNow, LogEventLevel.Error,
            failure, new MessageTemplateParser().Parse("Delivery failed."),
            Array.Empty<LogEventProperty>());
        SafeFileFormatter formatter = new SafeFileFormatter(OutputTemplate);
        using StringWriter output = new StringWriter();
        formatter.Format(logEvent, output);
        return output.ToString();
    }
}
