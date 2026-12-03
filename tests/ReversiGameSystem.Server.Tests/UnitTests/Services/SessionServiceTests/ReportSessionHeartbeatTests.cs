using System;
using System.ServiceModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Contracts.Faults;

namespace ReversiGameSystem.Server.Tests.UnitTests.Services.SessionServiceTests;

[TestClass]
[TestCategory("Unit")]
public sealed class ReportSessionHeartbeatTests : SessionServiceTestBase
{
    [TestMethod]
    public void ReportSessionHeartbeat_EmptyToken_ThrowsMissingSessionTokenFault()
    {
        SessionFailure expectedReason = SessionFailure.MissingSessionToken;
        Action action = () => Service.ReportSessionHeartbeat(string.Empty);

        FaultException<SessionFault> actualException =
            Assert.Throws<FaultException<SessionFault>>(action);

        Assert.AreEqual(expectedReason, actualException.Detail.Reason);
    }

    [TestMethod]
    public void ReportSessionHeartbeat_InvalidToken_ThrowsInvalidSessionFault()
    {
        SessionFailure expectedReason = SessionFailure.InvalidSession;
        Action action = () => Service.ReportSessionHeartbeat("missing-token");

        FaultException<SessionFault> actualException =
            Assert.Throws<FaultException<SessionFault>>(action);

        Assert.AreEqual(expectedReason, actualException.Detail.Reason);
    }

    [TestMethod]
    public void ReportSessionHeartbeat_ActiveSession_CompletesWithoutFault()
    {
        AuthenticatedSession session = TestSessionHelper.CreateSession(
            Sessions,
            42,
            "PlayerOne");

        Service.ReportSessionHeartbeat(session.SessionToken);

        Assert.AreEqual(
            SessionStatus.Success,
            Sessions.FindAuthenticated(session.SessionToken).Status);
    }
}
