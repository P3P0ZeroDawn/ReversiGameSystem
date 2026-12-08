using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.SessionStoreTests;

[TestClass]
[TestCategory("Unit")]
public sealed class MatchSessionLifetimeTests : SessionStoreTestBase
{
    private const long MatchId = 100;
    private const long PlayerAccountId = 42;
    private const long ObserverAccountId = 99;

    [TestMethod]
    public void FindAuthenticated_ProtectedParticipant_RemainsActiveAfterDeadline()
    {
        AuthenticatedSession session = CreateAuthenticatedSession(accountId: PlayerAccountId);
        Store.TryAddAuthenticated(session);
        Store.ProtectMatchSessions(MatchId, new[] { PlayerAccountId });
        Clock.UtcNow = session.ExpiresAtUtc;

        SessionStatus actualStatus = Store.FindAuthenticated(session.SessionToken).Status;

        Assert.AreEqual(SessionStatus.Success, actualStatus);
    }

    [TestMethod]
    public void RemoveExpiredSessions_ProtectedParticipant_DoesNotRevokeSession()
    {
        AuthenticatedSession session = CreateAuthenticatedSession(accountId: PlayerAccountId);
        Store.TryAddAuthenticated(session);
        Store.ProtectMatchSessions(MatchId, new[] { PlayerAccountId });
        Clock.UtcNow = session.ExpiresAtUtc;
        int actualRevocations = 0;
        Store.SessionRevoked += token => actualRevocations++;

        Store.RemoveExpiredSessions();

        Assert.AreEqual(0, actualRevocations);
    }

    [TestMethod]
    public void FindAuthenticated_Observer_ExpiresAtOriginalDeadline()
    {
        AuthenticatedSession session = CreateAuthenticatedSession(accountId: ObserverAccountId);
        Store.TryAddAuthenticated(session);
        Store.ProtectMatchSessions(MatchId, new[] { PlayerAccountId });
        Clock.UtcNow = session.ExpiresAtUtc;

        SessionStatus actualStatus = Store.FindAuthenticated(session.SessionToken).Status;

        Assert.AreEqual(SessionStatus.InvalidSession, actualStatus);
    }

    [TestMethod]
    public void RenewMatchSessions_CompletedMatch_StartsNewLifetime()
    {
        AuthenticatedSession session = CreateAuthenticatedSession(accountId: PlayerAccountId);
        Store.TryAddAuthenticated(session);
        Store.ProtectMatchSessions(MatchId, new[] { PlayerAccountId });
        Clock.UtcNow = session.ExpiresAtUtc.AddMinutes(10);
        DateTime expectedExpiration = Store.CalculateExpirationUtc();

        Store.RenewMatchSessions(MatchId, Clock.UtcNow);
        DateTime actualExpiration = Store.FindAuthenticated(session.SessionToken)
            .Value!.ExpiresAtUtc;

        Assert.AreEqual(expectedExpiration, actualExpiration);
    }

    [TestMethod]
    public void RenewMatchSessions_RepeatedCompletion_DoesNotRenewAgain()
    {
        AuthenticatedSession session = CreateAuthenticatedSession(accountId: PlayerAccountId);
        Store.TryAddAuthenticated(session);
        Store.ProtectMatchSessions(MatchId, new[] { PlayerAccountId });
        Store.RenewMatchSessions(MatchId, Clock.UtcNow);
        DateTime expectedExpiration = session.ExpiresAtUtc;
        Clock.UtcNow = Clock.UtcNow.AddMinutes(10);

        Store.RenewMatchSessions(MatchId, Clock.UtcNow);

        Assert.AreEqual(expectedExpiration, session.ExpiresAtUtc);
    }

    [TestMethod]
    public void FindAuthenticated_AfterRenewedDeadline_ExpiresNormally()
    {
        AuthenticatedSession session = CreateAuthenticatedSession(accountId: PlayerAccountId);
        Store.TryAddAuthenticated(session);
        Store.ProtectMatchSessions(MatchId, new[] { PlayerAccountId });
        Store.RenewMatchSessions(MatchId, Clock.UtcNow);
        Clock.UtcNow = session.ExpiresAtUtc;

        SessionStatus actualStatus = Store.FindAuthenticated(session.SessionToken).Status;

        Assert.AreEqual(SessionStatus.InvalidSession, actualStatus);
    }

    [TestMethod]
    public void RevokeSession_ProtectedParticipant_RemainsRevokedAfterCompletion()
    {
        AuthenticatedSession session = CreateAuthenticatedSession(accountId: PlayerAccountId);
        Store.TryAddAuthenticated(session);
        Store.ProtectMatchSessions(MatchId, new[] { PlayerAccountId });

        Store.RevokeSession(session.SessionToken);
        Store.RenewMatchSessions(MatchId, Clock.UtcNow);
        SessionStatus actualStatus = Store.FindAuthenticated(session.SessionToken).Status;

        Assert.AreEqual(SessionStatus.InvalidSession, actualStatus);
    }

    [TestMethod]
    public void ProtectMatchSessions_AlreadyExpiredSession_DoesNotReactivateSession()
    {
        AuthenticatedSession session = CreateAuthenticatedSession(accountId: PlayerAccountId);
        Store.TryAddAuthenticated(session);
        Clock.UtcNow = session.ExpiresAtUtc;

        Store.ProtectMatchSessions(MatchId, new[] { PlayerAccountId });
        SessionStatus actualStatus = Store.FindAuthenticated(session.SessionToken).Status;

        Assert.AreEqual(SessionStatus.InvalidSession, actualStatus);
    }

    [TestMethod]
    public void RecordSessionHeartbeat_OutsideMatch_DoesNotExtendLifetime()
    {
        AuthenticatedSession session = CreateAuthenticatedSession(accountId: PlayerAccountId);
        Store.TryAddAuthenticated(session);
        DateTime expectedExpiration = session.ExpiresAtUtc;
        Clock.UtcNow = Clock.UtcNow.AddMinutes(10);

        Store.RecordSessionHeartbeat(session.SessionToken);

        Assert.AreEqual(expectedExpiration, session.ExpiresAtUtc);
    }

    [TestMethod]
    public void ProcessConnectivityAndExpirations_ProtectedWithoutHeartbeat_RevokesSession()
    {
        AuthenticatedSession session = CreateAuthenticatedSession(accountId: PlayerAccountId);
        Store.TryAddAuthenticated(session);
        Store.ProtectMatchSessions(MatchId, new[] { PlayerAccountId });
        Clock.UtcNow = Clock.UtcNow.AddMinutes(3);

        Store.ProcessConnectivityAndExpirations();
        SessionStatus actualStatus = Store.FindAuthenticated(session.SessionToken).Status;

        Assert.AreEqual(SessionStatus.InvalidSession, actualStatus);
    }

    [TestMethod]
    public void IsGuestActive_ProtectedParticipant_RemainsActiveAfterDeadline()
    {
        GuestSession session = CreateGuestSession();
        session.RegisterParticipation(MatchId, 1);
        Store.TryReserveGuest(session);
        Store.ProtectMatchSessions(MatchId, Array.Empty<long>());
        Clock.UtcNow = session.ExpiresAtUtc;

        bool actualActive = Store.IsGuestActive(session.SessionToken);

        Assert.IsTrue(actualActive);
    }

    [TestMethod]
    public void RenewMatchSessions_GuestParticipant_StartsNewLifetime()
    {
        GuestSession session = CreateGuestSession();
        session.RegisterParticipation(MatchId, 1);
        Store.TryReserveGuest(session);
        Store.ProtectMatchSessions(MatchId, Array.Empty<long>());
        Clock.UtcNow = session.ExpiresAtUtc.AddMinutes(10);
        DateTime expectedExpiration = Store.CalculateExpirationUtc();

        Store.RenewMatchSessions(MatchId, Clock.UtcNow);

        Assert.AreEqual(expectedExpiration, session.ExpiresAtUtc);
    }

    [TestMethod]
    public void RenewMatchSessions_UnrelatedMatch_DoesNotExtendSession()
    {
        AuthenticatedSession session = CreateAuthenticatedSession(accountId: PlayerAccountId);
        Store.TryAddAuthenticated(session);
        Store.ProtectMatchSessions(MatchId, new[] { PlayerAccountId });
        DateTime expectedExpiration = session.ExpiresAtUtc;
        Clock.UtcNow = Clock.UtcNow.AddMinutes(10);
        const long unrelatedMatchId = 200;

        Store.RenewMatchSessions(unrelatedMatchId, Clock.UtcNow);

        Assert.AreEqual(expectedExpiration, session.ExpiresAtUtc);
    }

    [TestMethod]
    public void RenewMatchSessions_AnotherMatchStillActive_PreservesProtection()
    {
        AuthenticatedSession session = CreateAuthenticatedSession(accountId: PlayerAccountId);
        Store.TryAddAuthenticated(session);
        Store.ProtectMatchSessions(MatchId, new[] { PlayerAccountId });
        const long otherMatchId = 200;
        Store.ProtectMatchSessions(otherMatchId, new[] { PlayerAccountId });
        Store.RenewMatchSessions(MatchId, Clock.UtcNow);
        Clock.UtcNow = session.ExpiresAtUtc;

        SessionStatus actualStatus = Store.FindAuthenticated(session.SessionToken).Status;

        Assert.AreEqual(SessionStatus.Success, actualStatus);
    }

    [TestMethod]
    public void RenewMatchSessions_DelayedProcessing_UsesMatchEndTime()
    {
        AuthenticatedSession session = CreateAuthenticatedSession(accountId: PlayerAccountId);
        Store.TryAddAuthenticated(session);
        Store.ProtectMatchSessions(MatchId, new[] { PlayerAccountId });
        DateTime endedAtUtc = Clock.UtcNow;
        DateTime expectedExpiration = Store.CalculateExpirationUtc();
        Clock.UtcNow = Clock.UtcNow.AddMinutes(10);

        Store.RenewMatchSessions(MatchId, endedAtUtc);

        Assert.AreEqual(expectedExpiration, session.ExpiresAtUtc);
    }
}
