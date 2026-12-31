using System;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.ServiceApi;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests.Services;

[TestClass]
public sealed class StoredMatchExclusionLogTests
{
    [TestMethod]
    public void Write_ExcludedMatch_UsesWarningSeverity()
    {
        RecordingLogger<StoredMatchExclusionLogTests> logger =
            new RecordingLogger<StoredMatchExclusionLogTests>();

        StoredMatchExclusionLog.Write(logger, CreateFailure());

        Assert.AreEqual(LogLevel.Warning, logger.Entries.Single().Level);
    }

    [TestMethod]
    public void Write_ExcludedMatch_PassesOriginalExceptionForSanitizedDiagnostics()
    {
        RecordingLogger<StoredMatchExclusionLogTests> logger =
            new RecordingLogger<StoredMatchExclusionLogTests>();
        InvalidDataException failure = CreateFailure();

        StoredMatchExclusionLog.Write(logger, failure);

        Assert.AreSame(failure, logger.Entries.Single().Exception);
    }

    [TestMethod]
    public void Write_OutsideWcfRequest_IncludesValidCorrelationIdentifier()
    {
        RecordingLogger<StoredMatchExclusionLogTests> logger =
            new RecordingLogger<StoredMatchExclusionLogTests>();

        StoredMatchExclusionLog.Write(logger, CreateFailure());
        string[] messageWords = logger.Entries.Single().Message.Split(' ');
        string correlationId = messageWords[messageWords.Length - 1];

        Assert.IsTrue(Guid.TryParse(correlationId, out _));
    }

    [TestMethod]
    [DataRow("MatchId: 42")]
    [DataRow("MatchDataFailure: InvalidResults")]
    public void Write_ExcludedMatch_KeepsApprovedDiagnosticContext(string expected)
    {
        RecordingLogger<StoredMatchExclusionLogTests> logger =
            new RecordingLogger<StoredMatchExclusionLogTests>();
        StoredMatchExclusionLog.Write(logger, CreateFailure());

        string diagnostics = FailureDiagnostics.Describe(logger.Entries.Single().Exception!);

        Assert.Contains(expected, diagnostics);
    }

    private static InvalidDataException CreateFailure()
    {
        InvalidDataException failure = new InvalidDataException("private-match-detail");
        FailureContext.SetDiagnosticValueIfWritable(failure, FailureContext.MatchIdKey, 42L);
        FailureContext.SetDiagnosticValueIfWritable(failure,
            FailureContext.MatchDataFailureKey, StoredMatchFailureReason.InvalidResults);
        return failure;
    }
}
