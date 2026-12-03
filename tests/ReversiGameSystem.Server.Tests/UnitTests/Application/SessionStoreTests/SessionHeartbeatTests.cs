using System;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.SessionStoreTests;

[TestClass]
[TestCategory("Unit")]
public sealed class SessionHeartbeatTests : SessionStoreTestBase
{
    [TestMethod]
    public void RecordSessionHeartbeat_EmptyToken_ReturnsMissingSessionToken()
    {
        SessionStatus expectedStatus = SessionStatus.MissingSessionToken;

        SessionStatus actualStatus = Store.RecordSessionHeartbeat(string.Empty);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public void RecordSessionHeartbeat_UnknownToken_ReturnsInvalidSession()
    {
        SessionStatus expectedStatus = SessionStatus.InvalidSession;

        SessionStatus actualStatus = Store.RecordSessionHeartbeat("unknown-token");

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public void RecordSessionHeartbeat_ActiveAuthenticatedSession_ReturnsSuccess()
    {
        AuthenticatedSession session = CreateAuthenticatedSession("token-active", 42);
        Store.TryAddAuthenticated(session);
        SessionStatus expectedStatus = SessionStatus.Success;

        SessionStatus actualStatus = Store.RecordSessionHeartbeat(session.SessionToken);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public void TryAddAuthenticated_NewSession_RaisesSessionOpened()
    {
        AuthenticatedSession session = CreateAuthenticatedSession("token-open", 42);
        string? actualToken = null;
        long? actualAccountId = null;
        Store.SessionOpened += (token, accountId) =>
        {
            actualToken = token;
            actualAccountId = accountId;
        };

        Store.TryAddAuthenticated(session);

        Assert.AreEqual(42L, actualAccountId);
        Assert.AreEqual(session.SessionToken, actualToken);
    }

    [TestMethod]
    public void ProcessConnectivityAndExpirations_MissedHeartbeat_MarksOfflineWithoutRevoking()
    {
        SessionStore store = new SessionStore(
            Clock,
            TimeSpan.FromMinutes(30),
            TimeSpan.FromSeconds(25),
            TimeSpan.FromMinutes(3),
            NullLogger<SessionStore>.Instance);
        AuthenticatedSession session = CreateAuthenticatedSession(
            "token-stage1",
            42,
            Clock.UtcNow.AddMinutes(30));
        store.TryAddAuthenticated(session);
        bool? actualConnected = null;
        store.SessionConnectivityChanged += (_, _, isConnected) =>
            actualConnected = isConnected;
        Clock.UtcNow = Clock.UtcNow.AddSeconds(26);

        store.ProcessConnectivityAndExpirations();

        Assert.AreEqual(false, actualConnected);
    }

    [TestMethod]
    public void ProcessConnectivityAndExpirations_MissedHeartbeat_KeepsSessionValid()
    {
        SessionStore store = new SessionStore(
            Clock,
            TimeSpan.FromMinutes(30),
            TimeSpan.FromSeconds(25),
            TimeSpan.FromMinutes(3),
            NullLogger<SessionStore>.Instance);
        AuthenticatedSession session = CreateAuthenticatedSession(
            "token-stage1-valid",
            42,
            Clock.UtcNow.AddMinutes(30));
        store.TryAddAuthenticated(session);
        Clock.UtcNow = Clock.UtcNow.AddSeconds(26);

        store.ProcessConnectivityAndExpirations();

        Assert.AreEqual(
            SessionStatus.Success,
            store.FindAuthenticated(session.SessionToken).Status);
    }

    [TestMethod]
    public void RecordSessionHeartbeat_AfterStageOneDisconnect_RestoresConnectivity()
    {
        SessionStore store = new SessionStore(
            Clock,
            TimeSpan.FromMinutes(30),
            TimeSpan.FromSeconds(25),
            TimeSpan.FromMinutes(3),
            NullLogger<SessionStore>.Instance);
        AuthenticatedSession session = CreateAuthenticatedSession(
            "token-restore",
            42,
            Clock.UtcNow.AddMinutes(30));
        store.TryAddAuthenticated(session);
        bool? actualConnected = null;
        store.SessionConnectivityChanged += (_, _, isConnected) =>
            actualConnected = isConnected;
        Clock.UtcNow = Clock.UtcNow.AddSeconds(26);
        store.ProcessConnectivityAndExpirations();
        Clock.UtcNow = Clock.UtcNow.AddSeconds(5);

        store.RecordSessionHeartbeat(session.SessionToken);

        Assert.AreEqual(true, actualConnected);
    }

    [TestMethod]
    public void ProcessConnectivityAndExpirations_InactivityExceeded_RevokesGuestSession()
    {
        SessionStore store = new SessionStore(
            Clock,
            TimeSpan.FromMinutes(30),
            TimeSpan.FromSeconds(25),
            TimeSpan.FromMinutes(3),
            NullLogger<SessionStore>.Instance);
        GuestSession guest = CreateGuestSession(
            "guest-expired",
            "Guest-Alpha",
            Clock.UtcNow.AddMinutes(30));
        store.TryReserveGuest(guest);
        string? revokedToken = null;
        store.SessionRevoked += token => revokedToken = token;
        Clock.UtcNow = Clock.UtcNow.AddMinutes(3);

        store.ProcessConnectivityAndExpirations();

        Assert.AreEqual(guest.SessionToken, revokedToken);
    }

    [TestMethod]
    public void ProcessConnectivityAndExpirations_InactivityExceeded_FreesGuestDisplayName()
    {
        SessionStore store = new SessionStore(
            Clock,
            TimeSpan.FromMinutes(30),
            TimeSpan.FromSeconds(25),
            TimeSpan.FromMinutes(3),
            NullLogger<SessionStore>.Instance);
        GuestSession guest = CreateGuestSession(
            "guest-expired-name",
            "Guest-Alpha",
            Clock.UtcNow.AddMinutes(30));
        store.TryReserveGuest(guest);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(3);
        store.ProcessConnectivityAndExpirations();

        bool reserved = store.TryReserveGuest(CreateGuestSession(
            "guest-reused",
            "Guest-Alpha",
            Clock.UtcNow.AddMinutes(30)));

        Assert.IsTrue(reserved);
    }
}
