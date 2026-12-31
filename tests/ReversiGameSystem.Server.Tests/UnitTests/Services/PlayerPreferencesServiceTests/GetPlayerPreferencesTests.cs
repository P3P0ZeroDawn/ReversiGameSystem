using System;
using System.ServiceModel;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Contracts.Faults;
using ReversiGameSystem.Server.ServiceApi;
using ContractPreferences = ReversiGameSystem.Server.Contracts.Players.PlayerPreferences;

namespace ReversiGameSystem.Server.Tests.UnitTests.Services.PlayerPreferencesServiceTests;

[TestClass]
[TestCategory("Unit")]
public sealed class GetPlayerPreferencesTests : PlayerPreferencesServiceTestBase
{
    [TestMethod]
    public void GetPlayerPreferences_ValidSession_MapsAllPreferenceFields()
    {
        const string ExpectedLocaleCode = "en-US";
        const string ExpectedTimeZoneId = "UTC";
        const string ExpectedPieceStyleCode = "PROFILE_PICTURES";
        const bool ExpectedUseCustomBackground = true;
        Repository.StoredPreferences.PreferredLocaleCode = ExpectedLocaleCode;
        Repository.StoredPreferences.TimeZoneId = ExpectedTimeZoneId;
        Repository.StoredPreferences.PieceStyleCode = ExpectedPieceStyleCode;
        Repository.StoredPreferences.UseCustomBoardBackground = ExpectedUseCustomBackground;

        ContractPreferences result = Service.GetPlayerPreferences(Session.SessionToken);
        string actualLocaleCode = result.PreferredLocaleCode;
        string? actualTimeZoneId = result.TimeZoneId;
        string actualPieceStyleCode = result.PieceStyleCode;
        bool actualUseCustomBackground = result.UseCustomBoardBackground;

        Assert.AreEqual(ExpectedLocaleCode, actualLocaleCode);
        Assert.AreEqual(ExpectedTimeZoneId, actualTimeZoneId);
        Assert.AreEqual(ExpectedPieceStyleCode, actualPieceStyleCode);
        Assert.AreEqual(ExpectedUseCustomBackground, actualUseCustomBackground);
    }

    [TestMethod]
    public void GetPlayerPreferences_MissingSessionToken_ThrowsSessionFault()
    {
        SessionFailure expectedReason = SessionFailure.MissingSessionToken;
        Action action = () => Service.GetPlayerPreferences(string.Empty);

        FaultException<SessionFault> exception =
            Assert.Throws<FaultException<SessionFault>>(action);
        SessionFailure actualReason = exception.Detail.Reason;

        Assert.AreEqual(expectedReason, actualReason);
    }

    [TestMethod]
    public void GetPlayerPreferences_InvalidSession_ThrowsSessionFault()
    {
        Sessions.RevokeSession(Session.SessionToken);
        SessionFailure expectedReason = SessionFailure.InvalidSession;
        Action action = () => Service.GetPlayerPreferences(Session.SessionToken);

        FaultException<SessionFault> exception =
            Assert.Throws<FaultException<SessionFault>>(action);
        SessionFailure actualReason = exception.Detail.Reason;

        Assert.AreEqual(expectedReason, actualReason);
    }

    [TestMethod]
    public void GetPlayerPreferences_InactiveAccount_ThrowsPreferencesFault()
    {
        Repository.IsActiveAccount = false;
        PreferencesFailure expectedReason = PreferencesFailure.InactiveAccount;
        Action action = () => Service.GetPlayerPreferences(Session.SessionToken);

        FaultException<PreferencesFault> exception =
            Assert.Throws<FaultException<PreferencesFault>>(action);
        PreferencesFailure actualReason = exception.Detail.Reason;

        Assert.AreEqual(expectedReason, actualReason);
    }

    [TestMethod]
    public void GetPlayerPreferences_InvalidSession_LogsSingleWarning()
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();
        int expectedWarningCount = 1;

        InvokeInvalidSessionWithLogger(logger);

        Assert.AreEqual(expectedWarningCount, logger.WarningCount);
    }

    [TestMethod]
    [DataRow(nameof(SessionFailure.InvalidSession))]
    [DataRow("CorrelationId:")]
    [DataRow("unrecognized session")]
    public void GetPlayerPreferences_InvalidSession_LogsExpectedDetail(string expectedDetail)
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();

        InvokeInvalidSessionWithLogger(logger);

        Assert.Contains(expectedDetail, logger.LastMessage);
    }

    [TestMethod]
    public void GetPlayerPreferences_InvalidSession_LogOmitsSessionToken()
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();

        InvokeInvalidSessionWithLogger(logger);

        Assert.DoesNotContain(Session.SessionToken, logger.LastMessage);
    }

    [TestMethod]
    [DataRow("expired")]
    [DataRow("revoked")]
    public void GetPlayerPreferences_InvalidSession_LogOmitsUnverifiedCause(string forbiddenTerm)
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();

        InvokeInvalidSessionWithLogger(logger);

        Assert.DoesNotContain(
            forbiddenTerm,
            logger.LastMessage,
            StringComparison.OrdinalIgnoreCase);
    }

    private void InvokeInvalidSessionWithLogger(RecordingLoggerStub logger)
    {
        Sessions.RevokeSession(Session.SessionToken);
        ServiceFaultFactory.ConfigureLogger(logger);
        try
        {
            Action action = () => Service.GetPlayerPreferences(Session.SessionToken);
            Assert.Throws<FaultException<SessionFault>>(action);
        }
        finally
        {
            ServiceFaultFactory.ConfigureLogger(null);
        }
    }

    private sealed class RecordingLoggerStub : ILogger
    {
        internal int WarningCount { get; private set; }

        internal string LastMessage { get; private set; } = string.Empty;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel == LogLevel.Warning;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                WarningCount++;
                LastMessage = formatter(state, exception);
            }
        }
    }
}
