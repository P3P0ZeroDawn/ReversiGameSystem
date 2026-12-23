using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Friendships;
using ReversiGameSystem.Friendships;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class FriendshipViewModelTests
{
    [TestMethod]
    public async Task FindPlayers_TypingDelay_DoesNotShowLoadingBeforeRequest()
    {
        FriendshipClientStub client = new FriendshipClientStub();
        FriendshipViewModel model = new FriendshipViewModel(client, CreateSession());
        Task<FriendshipStatus> search = model.FindPlayers("Player");
        try
        {
            Assert.IsFalse(model.IsSearching);
        }
        finally
        {
            model.IsActive = false;
            await search;
        }
    }

    [TestMethod]
    public async Task FindPlayers_RequestPending_ShowsLoading()
    {
        TaskCompletionSource<FriendshipStatus> completion =
            new TaskCompletionSource<FriendshipStatus>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        FriendshipClientStub client = new FriendshipClientStub { SearchDelay = completion.Task };
        FriendshipViewModel model = new FriendshipViewModel(client, CreateSession());
        Task<FriendshipStatus> search = model.FindPlayers("Player");
        try
        {
            await client.SearchStarted.Task;

            Assert.IsTrue(model.IsSearching);
        }
        finally
        {
            completion.TrySetResult(FriendshipStatus.Success);
            await search;
            model.IsActive = false;
        }
    }

    [TestMethod]
    public async Task FindPlayers_RequestFinished_RemovesLoading()
    {
        FriendshipClientStub client = new FriendshipClientStub();
        FriendshipViewModel model = new FriendshipViewModel(client, CreateSession());
        try
        {
            await model.FindPlayers("Player");

            Assert.IsFalse(model.IsSearching);
        }
        finally
        {
            model.IsActive = false;
        }
    }
}
