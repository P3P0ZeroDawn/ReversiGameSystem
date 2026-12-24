using System;
using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.ServiceApi;
using ReversiGameSystem.Server.Tests.TestDoubles;
using ReversiGameSystem.Server.Tests.UnitTests.Application.FriendshipApplicationService;
using HostProgram = ReversiGameSystem.Server.Host.Program;

namespace ReversiGameSystem.Server.Tests.UnitTests.Host;

[TestClass]
[TestCategory("Unit")]
public sealed class PresenceNotificationTests : FriendshipApplicationServiceTestBase
{
    private const long AccountId = 7;

    [TestMethod]
    public void PublishPresenceChange_RepositoryFailure_LogsError()
    {
        Friendships.ThrowOnReadConfirmedFriendIds = true;
        using FriendshipSubscriptions subscriptions = new FriendshipSubscriptions(
            NullLogger<FriendshipSubscriptions>.Instance);
        RecordingLogger<FriendshipSubscriptions> logger =
            new RecordingLogger<FriendshipSubscriptions>();

        HostProgram.PublishPresenceChange(AccountId, false, Service, subscriptions, logger);

        Assert.AreEqual(LogLevel.Error, logger.Entries.Single().Level);
    }

    [TestMethod]
    [DataRow("PublishPresenceChange")]
    [DataRow("AccountId: 7")]
    [DataRow("IsOnline: False")]
    [DataRow("CorrelationId: ")]
    public void PublishPresenceChange_RepositoryFailure_LogsContext(string expectedText)
    {
        Friendships.ThrowOnReadConfirmedFriendIds = true;
        using FriendshipSubscriptions subscriptions = new FriendshipSubscriptions(
            NullLogger<FriendshipSubscriptions>.Instance);
        RecordingLogger<FriendshipSubscriptions> logger =
            new RecordingLogger<FriendshipSubscriptions>();

        HostProgram.PublishPresenceChange(AccountId, false, Service, subscriptions, logger);

        Assert.Contains(expectedText, logger.Entries.Single().Message);
    }

    [TestMethod]
    public void PublishPresenceChange_FatalFailure_Propagates()
    {
        Friendships.ReadConfirmedFriendIdsFailure = new OutOfMemoryException();
        using FriendshipSubscriptions subscriptions = new FriendshipSubscriptions(
            NullLogger<FriendshipSubscriptions>.Instance);

        void PublishPresence()
        {
            HostProgram.PublishPresenceChange(AccountId, false, Service, subscriptions,
                NullLogger.Instance);
        }

        Assert.ThrowsExactly<OutOfMemoryException>(PublishPresence);
    }
}
