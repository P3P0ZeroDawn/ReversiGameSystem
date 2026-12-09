using System;
using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Friendships;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.FriendshipApplicationService;

[TestClass]
[TestCategory("Unit")]
public sealed class FriendshipAuditLoggingTests : FriendshipApplicationServiceTestBase
{
    private const long SenderId = 10;
    private const long RecipientId = 20;

    [TestMethod]
    public void SendFriendRequest_ConfirmedWrite_LogsOnlyAccountIds()
    {
        string token = AddAuthenticatedSession(SenderId, "Sender");
        Friendships.CreatedRequest = new FriendshipResult<PendingFriendRequest>(CreateRequest());
        string expectedMessage = "Friend request sent. SenderAccountId: 10. "
            + "RecipientAccountId: 20.";

        Service.SendFriendRequest(token, RecipientId);

        Assert.AreEqual(expectedMessage, Logger.Entries.Single().Message);
    }

    [TestMethod]
    public void SendFriendRequest_DuplicateRequest_DoesNotLogSuccess()
    {
        string token = AddAuthenticatedSession(SenderId, "Sender");
        Friendships.CreatedRequest = new FriendshipResult<PendingFriendRequest>(
            FriendshipStatus.RequestAlreadyPending);
        int expectedLogCount = 0;

        Service.SendFriendRequest(token, RecipientId);

        Assert.AreEqual(expectedLogCount, Logger.Entries.Count);
    }

    [TestMethod]
    [DataRow(true, "accepted")]
    [DataRow(false, "rejected")]
    public void RespondToFriendRequest_ConfirmedWrite_LogsDecisionAndAccountIds(
        bool accept, string expectedDecision)
    {
        string token = AddAuthenticatedSession(RecipientId, "Recipient");
        PendingFriendRequest request = CreateRequest();
        Friendships.PendingRequests = new[] { request };
        string expectedMessage = "Friend request " + expectedDecision
            + ". SenderAccountId: 10. RecipientAccountId: 20.";

        Service.RespondToFriendRequest(token, request.RequestId, accept);

        Assert.AreEqual(expectedMessage, Logger.Entries.Single().Message);
    }

    [TestMethod]
    public void RespondToFriendRequest_UnavailableRequest_DoesNotLogSuccess()
    {
        string token = AddAuthenticatedSession(RecipientId, "Recipient");
        PendingFriendRequest request = CreateRequest();
        Friendships.PendingRequests = new[] { request };
        Friendships.ResponseStatus = FriendshipStatus.RequestUnavailable;
        int expectedLogCount = 0;

        Service.RespondToFriendRequest(token, request.RequestId, true);

        Assert.AreEqual(expectedLogCount, Logger.Entries.Count);
    }

    [TestMethod]
    public void RemoveFriendship_ConfirmedWrite_LogsOnlyAccountIds()
    {
        string token = AddAuthenticatedSession(SenderId, "Sender");
        string expectedMessage = "Friendship removed. AccountId: 10. FriendAccountId: 20.";

        Service.RemoveFriendship(token, RecipientId);

        Assert.AreEqual(expectedMessage, Logger.Entries.Single().Message);
    }

    [TestMethod]
    public void RemoveFriendship_MissingFriendship_DoesNotLogSuccess()
    {
        string token = AddAuthenticatedSession(SenderId, "Sender");
        Friendships.RemovalStatus = FriendshipStatus.FriendshipNotFound;
        int expectedLogCount = 0;

        Service.RemoveFriendship(token, RecipientId);

        Assert.AreEqual(expectedLogCount, Logger.Entries.Count);
    }

    [TestMethod]
    public void RemoveFriendship_ConfirmedWrite_LogsInformation()
    {
        string token = AddAuthenticatedSession(SenderId, "Sender");

        Service.RemoveFriendship(token, RecipientId);

        Assert.AreEqual(LogLevel.Information, Logger.Entries.Single().Level);
    }

    private static PendingFriendRequest CreateRequest()
    {
        return new PendingFriendRequest(new FriendAccount(SenderId, "Sender", false),
            new FriendAccount(RecipientId, "Recipient", false), DateTime.UtcNow);
    }
}
