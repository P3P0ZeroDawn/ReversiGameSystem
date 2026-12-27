using System.IO;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class FriendshipClientOperationsTests
{
    [TestMethod]
    public async Task FindPlayers_InvalidIdentity_PreservesConfirmedPlayers()
    {
        using FriendshipHost host = new FriendshipHost();
        await host.Client.FindPlayers(SessionToken, "Bob");
        host.Service.Players = new[] { new Proxy.PlayerSummary() };

        long preservedAccountId = 0;
        try
        {
            await host.Client.FindPlayers(SessionToken, "Other");
        }
        catch (InvalidDataException)
        {
            preservedAccountId = host.Client.ReadPlayers()[0].AccountId;
        }

        Assert.AreEqual(RecipientId, preservedAccountId);
    }

    [TestMethod]
    public async Task LoadPendingRequests_InvalidIdentity_PreservesConfirmedRequests()
    {
        using FriendshipHost host = new FriendshipHost();
        host.Service.PendingRequests = new[] { CreateRequest() };
        await host.Client.LoadPendingRequests(SessionToken);
        host.Service.PendingRequests = new[] { new Proxy.FriendRequest() };

        string preservedRequestId = string.Empty;
        try
        {
            await host.Client.LoadPendingRequests(SessionToken);
        }
        catch (InvalidDataException)
        {
            preservedRequestId = host.Client.ReadPendingRequests()[0].RequestId;
        }

        Assert.AreEqual("opaque-request", preservedRequestId);
    }

    [TestMethod]
    public async Task SendFriendRequest_InvalidReply_DoesNotReportSuccess()
    {
        using FriendshipHost host = new FriendshipHost();
        host.Service.ReturnInvalidRequest = true;

        await Assert.ThrowsExactlyAsync<InvalidDataException>(
            () => host.Client.SendFriendRequest(SessionToken, RecipientId));
    }

    [TestMethod]
    public async Task LoadFriends_InvalidIdentity_PreservesConfirmedFriends()
    {
        using FriendshipHost host = new FriendshipHost();
        await host.Client.LoadFriends(SessionToken);
        host.Service.ReturnInvalidFriend = true;
        long preservedAccountId = 0;

        try
        {
            await host.Client.LoadFriends(SessionToken);
        }
        catch (InvalidDataException)
        {
            preservedAccountId = host.Client.ReadFriends()[0].AccountId;
        }

        Assert.AreEqual(RecipientId, preservedAccountId);
    }
}
