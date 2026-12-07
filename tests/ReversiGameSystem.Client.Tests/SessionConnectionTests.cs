using System;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class SessionConnectionTests
{
    [TestMethod]
    public void GuestLifecycle_ThroughGeneratedProxy()
    {
        using InMemoryClientWcfHost host = new InMemoryClientWcfHost();
        SessionClient client = new SessionClient(
            NullLogger<SessionClient>.Instance,
            () => new Proxy.SessionServiceClient(
                InMemoryClientWcfHost.CreateBinding(),
                host.SessionEndpoint));
        string name = "Test_" + Guid.NewGuid().ToString("N").Substring(0, 12);
        SessionStatus firstStatus =
            client.OpenGuestSession(name).GetAwaiter().GetResult();
        Assert.AreEqual(SessionStatus.Success, firstStatus);
        GuestAccountSession first = client.ReadGuestSession();
        try
        {
            Assert.AreEqual("Guest-" + name, first.DisplayName);
            Assert.AreEqual(false, string.IsNullOrWhiteSpace(first.SessionToken));
            AssertNameReserved(client, name);
            client.CloseSession(first.SessionToken).GetAwaiter().GetResult();
            client.CloseSession(first.SessionToken).GetAwaiter().GetResult();
            SessionStatus secondStatus =
                client.OpenGuestSession(name).GetAwaiter().GetResult();
            Assert.AreEqual(SessionStatus.Success, secondStatus);
            GuestAccountSession second = client.ReadGuestSession();
            try
            {
                Assert.AreEqual("Guest-" + name, second.DisplayName);
                Assert.AreEqual(false, first.SessionToken == second.SessionToken);
            }
            finally
            {
                client.CloseSession(second.SessionToken).GetAwaiter().GetResult();
            }
        }
        finally
        {
            client.CloseSession(first.SessionToken).GetAwaiter().GetResult();
        }
    }

    private static void AssertNameReserved(SessionClient client, string name)
    {
        SessionStatus status =
            client.OpenGuestSession(name).GetAwaiter().GetResult();
        Assert.AreEqual(SessionStatus.GuestNameUnavailable, status);
    }

    [TestMethod]
    public void ReportSessionHeartbeat_ThroughGeneratedProxy_ReturnsSuccessThenInvalidSession()
    {
        using InMemoryClientWcfHost host = new InMemoryClientWcfHost();
        SessionClient client = new SessionClient(
            NullLogger<SessionClient>.Instance,
            () => new Proxy.SessionServiceClient(
                InMemoryClientWcfHost.CreateBinding(),
                host.SessionEndpoint));
        string name = "Hb_" + Guid.NewGuid().ToString("N").Substring(0, 12);
        SessionStatus openStatus = client.OpenGuestSession(name).GetAwaiter().GetResult();
        Assert.AreEqual(SessionStatus.Success, openStatus);
        GuestAccountSession guest = client.ReadGuestSession();

        SessionStatus activeHeartbeat =
            client.ReportSessionHeartbeat(guest.SessionToken).GetAwaiter().GetResult();
        SessionStatus closeStatus =
            client.CloseSession(guest.SessionToken).GetAwaiter().GetResult();
        SessionStatus revokedHeartbeat =
            client.ReportSessionHeartbeat(guest.SessionToken).GetAwaiter().GetResult();

        Assert.AreEqual(SessionStatus.Success, activeHeartbeat);
        Assert.AreEqual(SessionStatus.Success, closeStatus);
        Assert.AreEqual(SessionStatus.InvalidSession, revokedHeartbeat);
    }
}
