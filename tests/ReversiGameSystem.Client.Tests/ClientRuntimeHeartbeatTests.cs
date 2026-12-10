using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Services;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Unit")]
public sealed class ClientRuntimeHeartbeatTests
{
    [TestInitialize]
    public void ResetHeartbeatStateBeforeTest()
    {
        StubSessionClient resetClient = new StubSessionClient(SessionStatus.Success);
        ClientRuntime.SendSessionHeartbeat(resetClient, "reset-token").GetAwaiter().GetResult();
    }

    [TestCleanup]
    public void ResetHeartbeatStateAfterTest()
    {
        StubSessionClient resetClient = new StubSessionClient(SessionStatus.Success);
        ClientRuntime.SendSessionHeartbeat(resetClient, "reset-token").GetAwaiter().GetResult();
    }

    [TestMethod]
    public void CreateSessionHeartbeatClient_ConfiguresTwoSecondTimeouts()
    {
        TimeSpan expectedTimeout = TimeSpan.FromSeconds(2);
        Proxy.SessionServiceClient client = ServerConnectionFactory.CreateSessionHeartbeatClient();

        try
        {
            TimeSpan actualOpenTimeout = client.Endpoint.Binding.OpenTimeout;
            TimeSpan actualSendTimeout = client.Endpoint.Binding.SendTimeout;

            Assert.AreEqual(expectedTimeout, actualOpenTimeout);
            Assert.AreEqual(expectedTimeout, actualSendTimeout);
        }
        finally
        {
            client.Abort();
        }
    }

    [TestMethod]
    public void SendSessionHeartbeat_UnavailableThenSuccess_RaisesNetworkRecoveredOnce()
    {
        StubSessionClient sessionClient = new StubSessionClient(
            SessionStatus.ServiceUnavailable,
            SessionStatus.Success,
            SessionStatus.Success);
        int recoveredCount = 0;
        Action handler = () => recoveredCount++;
        ClientRuntime.NetworkRecovered += handler;

        try
        {
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();

            Assert.AreEqual(1, recoveredCount);
        }
        finally
        {
            ClientRuntime.NetworkRecovered -= handler;
        }
    }

    [TestMethod]
    public void SendSessionHeartbeat_AlwaysSuccess_DoesNotRaiseNetworkRecovered()
    {
        StubSessionClient sessionClient = new StubSessionClient(
            SessionStatus.Success,
            SessionStatus.Success);
        int recoveredCount = 0;
        Action handler = () => recoveredCount++;
        ClientRuntime.NetworkRecovered += handler;

        try
        {
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();

            Assert.AreEqual(0, recoveredCount);
        }
        finally
        {
            ClientRuntime.NetworkRecovered -= handler;
        }
    }

    [TestMethod]
    public void SendSessionHeartbeat_MissingToken_DoesNotCallService()
    {
        StubSessionClient sessionClient = new StubSessionClient(SessionStatus.Success);

        ClientRuntime.SendSessionHeartbeat(sessionClient, string.Empty).GetAwaiter().GetResult();

        Assert.AreEqual(0, sessionClient.HeartbeatCalls);
    }

    [TestMethod]
    public void SendSessionHeartbeat_SingleUnavailable_DoesNotRaiseNetworkLost()
    {
        StubSessionClient sessionClient = new StubSessionClient(SessionStatus.ServiceUnavailable);
        int expectedLostCount = 0;
        int actualLostCount = 0;
        Action handler = () => actualLostCount++;
        ClientRuntime.NetworkLost += handler;

        try
        {
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();

            Assert.AreEqual(expectedLostCount, actualLostCount);
        }
        finally
        {
            ClientRuntime.NetworkLost -= handler;
        }
    }

    [TestMethod]
    public void SendSessionHeartbeat_TwoConsecutiveUnavailable_RaisesNetworkLostOnce()
    {
        StubSessionClient sessionClient = new StubSessionClient(
            SessionStatus.ServiceUnavailable,
            SessionStatus.ServiceUnavailable);
        int expectedLostCount = 1;
        int actualLostCount = 0;
        Action handler = () => actualLostCount++;
        ClientRuntime.NetworkLost += handler;

        try
        {
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();

            Assert.AreEqual(expectedLostCount, actualLostCount);
        }
        finally
        {
            ClientRuntime.NetworkLost -= handler;
        }
    }

    [TestMethod]
    public void SendSessionHeartbeat_RepeatedUnavailableAfterThreshold_RaisesNetworkLostOnce()
    {
        StubSessionClient sessionClient = new StubSessionClient(
            SessionStatus.ServiceUnavailable,
            SessionStatus.ServiceUnavailable,
            SessionStatus.ServiceUnavailable);
        int expectedLostCount = 1;
        int actualLostCount = 0;
        Action handler = () => actualLostCount++;
        ClientRuntime.NetworkLost += handler;

        try
        {
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();

            Assert.AreEqual(expectedLostCount, actualLostCount);
        }
        finally
        {
            ClientRuntime.NetworkLost -= handler;
        }
    }

    [TestMethod]
    public void SendSessionHeartbeat_UnavailableResetBySuccess_RaisesNetworkLostOnNextPair()
    {
        StubSessionClient sessionClient = new StubSessionClient(
            SessionStatus.ServiceUnavailable,
            SessionStatus.Success,
            SessionStatus.ServiceUnavailable,
            SessionStatus.ServiceUnavailable);
        int expectedLostCount = 1;
        int actualLostCount = 0;
        Action handler = () => actualLostCount++;
        ClientRuntime.NetworkLost += handler;

        try
        {
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();

            Assert.AreEqual(expectedLostCount, actualLostCount);
        }
        finally
        {
            ClientRuntime.NetworkLost -= handler;
        }
    }

    [TestMethod]
    public void SendSessionHeartbeat_UnexpectedNonFatalException_CountsTowardNetworkLost()
    {
        StubSessionClient sessionClient = new StubSessionClient
        {
            HeartbeatFailure = new NotSupportedException("Unexpected heartbeat failure.")
        };
        int expectedLostCount = 1;
        int actualLostCount = 0;
        Action handler = () => actualLostCount++;
        ClientRuntime.NetworkLost += handler;

        try
        {
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();
            ClientRuntime.SendSessionHeartbeat(sessionClient, "token-1").GetAwaiter().GetResult();

            Assert.AreEqual(expectedLostCount, actualLostCount);
        }
        finally
        {
            ClientRuntime.NetworkLost -= handler;
        }
    }

    internal sealed class StubSessionClient : ISessionClient
    {
        private readonly Queue<SessionStatus> _statuses;

        internal StubSessionClient(params SessionStatus[] statuses)
        {
            _statuses = new Queue<SessionStatus>(statuses);
        }

        internal int HeartbeatCalls { get; private set; }
        internal Task<SessionStatus>? PendingHeartbeat { get; set; }
        internal Exception? HeartbeatFailure { get; set; }

        public Task<SessionStatus> ReportSessionHeartbeat(string sessionToken)
        {
            HeartbeatCalls++;
            if (HeartbeatFailure != null)
            {
                throw HeartbeatFailure;
            }
            if (PendingHeartbeat != null)
            {
                return PendingHeartbeat;
            }
            SessionStatus next = _statuses.Count > 0
                ? _statuses.Dequeue()
                : SessionStatus.Success;
            return Task.FromResult(next);
        }

        public Task<SessionStatus> RequestLoginCode(string loginIdentifier, string password)
        {
            throw new NotSupportedException();
        }

        public Task<SessionStatus> CompleteLogin(string loginIdentifier, string verificationCode)
        {
            throw new NotSupportedException();
        }

        public Task<SessionStatus> OpenGuestSession(string displayName)
        {
            throw new NotSupportedException();
        }

        public Task<SessionStatus> CloseSession(string sessionToken)
        {
            throw new NotSupportedException();
        }

        public AuthenticatedAccountSession ReadAuthenticatedSession()
        {
            throw new NotSupportedException();
        }

        public GuestAccountSession ReadGuestSession()
        {
            throw new NotSupportedException();
        }

        public void DiscardSession()
        {
        }
    }
}
