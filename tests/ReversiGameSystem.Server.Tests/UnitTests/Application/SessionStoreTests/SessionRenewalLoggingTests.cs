using System;
using System.Globalization;
using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.SessionStoreTests;

[TestClass]
[TestCategory("Unit")]
public sealed class SessionRenewalLoggingTests
{
    private const long MatchId = 100;
    private const long AccountId = 42;
    private const string AccountToken = "account-session-token";
    private const string GuestToken = "guest-session-token";
    private const string AccountEmail = "player@example.com";
    private readonly UtcClockStub _clock = new UtcClockStub();
    private readonly RecordingLogger<SessionStore> _logger = new RecordingLogger<SessionStore>();
    private SessionStore _sessions = null!;

    [TestInitialize]
    public void SetUp()
    {
        _sessions = new SessionStore(_clock, _logger);
        _sessions.TryAddAuthenticated(new AuthenticatedSession(
            AccountToken, AccountId, "PlayerOne", AccountEmail, "en-US",
            _sessions.CalculateExpirationUtc()));
        GuestSession guest = new GuestSession(
            GuestToken, "GuestPlayer", _sessions.CalculateExpirationUtc());
        guest.RegisterParticipation(MatchId, 1);
        _sessions.TryReserveGuest(guest);
        _sessions.ProtectMatchSessions(MatchId, new[] { AccountId });
    }

    [TestMethod]
    public void RenewMatchSessions_AuthenticatedParticipant_LogsAccountMatchAndNewExpiration()
    {
        string expectedExpiration = _clock.UtcNow.AddHours(1)
            .ToString("O", CultureInfo.InvariantCulture);

        _sessions.RenewMatchSessions(MatchId, _clock.UtcNow);
        bool actualLogged = _logger.Entries.Any(entry =>
            entry.Level == LogLevel.Information
            && entry.Message.Contains(
                "Authenticated session renewed for account 42 after match 100")
            && entry.Message.Contains("new expiration at " + expectedExpiration));

        Assert.IsTrue(actualLogged);
    }

    [TestMethod]
    public void RenewMatchSessions_GuestParticipant_LogsNameMatchAndNewExpiration()
    {
        string expectedExpiration = _clock.UtcNow.AddHours(1)
            .ToString("O", CultureInfo.InvariantCulture);

        _sessions.RenewMatchSessions(MatchId, _clock.UtcNow);
        bool actualLogged = _logger.Entries.Any(entry =>
            entry.Level == LogLevel.Information
            && entry.Message.Contains("Guest session renewed for GuestPlayer after match 100")
            && entry.Message.Contains("new expiration at " + expectedExpiration));

        Assert.IsTrue(actualLogged);
    }

    [TestMethod]
    public void RenewMatchSessions_ConfirmedRenewals_OmitsTokensAndEmail()
    {
        _sessions.RenewMatchSessions(MatchId, _clock.UtcNow);
        bool actualContainsSecrets = _logger.Entries.Any(entry =>
            entry.Message.Contains(AccountToken)
            || entry.Message.Contains(GuestToken)
            || entry.Message.Contains(AccountEmail));

        Assert.IsFalse(actualContainsSecrets);
    }

    [TestMethod]
    public void RenewMatchSessions_RepeatedCompletion_LogsEachRenewalOnlyOnce()
    {
        _sessions.RenewMatchSessions(MatchId, _clock.UtcNow);
        int expectedLogCount = _logger.Entries.Count;

        _sessions.RenewMatchSessions(MatchId, _clock.UtcNow);
        int actualLogCount = _logger.Entries.Count;

        Assert.AreEqual(expectedLogCount, actualLogCount);
    }

    [TestMethod]
    public void RenewMatchSessions_UnrelatedMatch_LogsNothing()
    {
        const long unrelatedMatchId = 200;

        _sessions.RenewMatchSessions(unrelatedMatchId, _clock.UtcNow);
        int actualLogCount = _logger.Entries.Count;

        Assert.AreEqual(0, actualLogCount);
    }

    [TestMethod]
    public void RenewMatchSessions_RevokedParticipants_LogsNoRenewal()
    {
        _sessions.RevokeSession(AccountToken);
        _sessions.RevokeSession(GuestToken);
        int expectedLogCount = _logger.Entries.Count;

        _sessions.RenewMatchSessions(MatchId, _clock.UtcNow);
        int actualLogCount = _logger.Entries.Count;

        Assert.AreEqual(expectedLogCount, actualLogCount);
    }
}
