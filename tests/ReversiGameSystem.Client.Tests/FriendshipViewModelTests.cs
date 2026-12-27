using System;
using System.Collections.Generic;
using System.ServiceModel;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Features.Friendships;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Unit")]
[DoNotParallelize]
public sealed partial class FriendshipViewModelTests
{
    private const long CallerId = 1;
    private const long OtherId = 2;

    [TestMethod]
    public async Task RefreshConfirmedFriends_Disconnected_PreservesConfirmedFriend()
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            Friends = new[] { new FriendSummary(OtherId, "Bob", false, true) }
        };
        FriendshipViewModel model = new FriendshipViewModel(client, CreateSession());
        await model.LoadFriends();
        client.IsConnected = false;

        model.RefreshConfirmedFriends();

        Assert.AreEqual(OtherId, model.Friends[0].AccountId);
    }

    [TestMethod]
    public async Task RefreshConfirmedFriends_Disconnected_DoesNotClaimOnlinePresence()
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            Friends = new[] { new FriendSummary(OtherId, "Bob", false, true) }
        };
        FriendshipViewModel model = new FriendshipViewModel(client, CreateSession());
        await model.LoadFriends();
        client.IsConnected = false;

        model.RefreshConfirmedFriends();

        Assert.AreEqual(LocalizationManager.Instance["Friends_PresenceUnknown"],
            model.Friends[0].PresenceText);
    }

    [TestMethod]
    public async Task RefreshConfirmedFriends_Reconnected_RestoresConfirmedPresence()
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            Friends = new[] { new FriendSummary(OtherId, "Bob", false, true) },
            IsConnected = false
        };
        FriendshipViewModel model = new FriendshipViewModel(client, CreateSession());
        await model.LoadFriends();
        client.IsConnected = true;

        model.RefreshConfirmedFriends();

        Assert.AreEqual(LocalizationManager.Instance["Friends_Online"],
            model.Friends[0].PresenceText);
    }

    [TestMethod]
    public async Task FindPlayers_WhitespaceOnly_DoesNotCallServer()
    {
        FriendshipClientStub client = new FriendshipClientStub();
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());

        await viewModel.FindPlayers("  ");

        Assert.IsEmpty(client.Searches);
    }

    [TestMethod]
    public async Task FindPlayers_NewSearchWhilePending_DisplaysOnlyLatestSearch()
    {
        TaskCompletionSource<FriendshipStatus> completion =
            new TaskCompletionSource<FriendshipStatus>();
        FriendshipClientStub client = new FriendshipClientStub { SearchDelay = completion.Task };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());

        Task<FriendshipStatus> initialSearch = viewModel.FindPlayers("B");
        await client.SearchStarted.Task;
        await viewModel.FindPlayers("Bob");
        completion.SetResult(FriendshipStatus.Success);
        await initialSearch;

        Assert.AreEqual("Bob", viewModel.Players[0].Account.Username);
    }

    [TestMethod]
    public async Task FindPlayers_SessionChangedDuringRequest_DiscardsOldPlayers()
    {
        ClientSession session = CreateSession();
        TaskCompletionSource<FriendshipStatus> completion =
            new TaskCompletionSource<FriendshipStatus>();
        FriendshipClientStub client = new FriendshipClientStub { SearchDelay = completion.Task };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, session);

        Task<FriendshipStatus> search = viewModel.FindPlayers("Bob");
        await client.SearchStarted.Task;
        session.Clear();
        completion.SetResult(FriendshipStatus.Success);
        await search;

        Assert.IsEmpty(viewModel.Players);
    }

    [TestMethod]
    public async Task FindPlayers_TextChangesBeforeDelay_SendsOnlyLatestText()
    {
        FriendshipClientStub client = new FriendshipClientStub();
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());

        Task<FriendshipStatus> initialSearch = viewModel.FindPlayers("B");
        await viewModel.FindPlayers("Bob");
        await initialSearch;

        Assert.AreSequenceEqual(new[] { "Bob" }, client.Searches);
    }

    [TestMethod]
    public async Task FindPlayers_TextClearedDuringRequest_DiscardsOldPlayers()
    {
        TaskCompletionSource<FriendshipStatus> completion =
            new TaskCompletionSource<FriendshipStatus>();
        FriendshipClientStub client = new FriendshipClientStub { SearchDelay = completion.Task };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());

        Task<FriendshipStatus> search = viewModel.FindPlayers("Bob");
        await client.SearchStarted.Task;
        await viewModel.FindPlayers(string.Empty);
        completion.SetResult(FriendshipStatus.Success);
        await search;

        Assert.IsEmpty(viewModel.Players);
    }

    [TestMethod]
    public async Task FindPlayers_ViewClosedBeforeDelay_DoesNotCallServer()
    {
        FriendshipClientStub client = new FriendshipClientStub();
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());

        Task<FriendshipStatus> search = viewModel.FindPlayers("Bob");
        viewModel.IsActive = false;
        await search;

        Assert.IsEmpty(client.Searches);
    }

    [TestMethod]
    public async Task FindPlayers_TechnicalFailure_PropagatesOriginalFailure()
    {
        InvalidOperationException expectedFailure =
            new InvalidOperationException("Search test failure.");
        FriendshipClientStub client = new FriendshipClientStub
        {
            SearchDelay = Task.FromException<FriendshipStatus>(expectedFailure)
        };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());
        InvalidOperationException? actualFailure = null;

        try
        {
            await viewModel.FindPlayers("Bob");
        }
        catch (InvalidOperationException failure)
        {
            actualFailure = failure;
        }
        finally
        {
            viewModel.IsActive = false;
        }

        Assert.AreSame(expectedFailure, actualFailure);
    }

    [TestMethod]
    public async Task FindPlayers_Guest_DoesNotCallServer()
    {
        ClientSession session = new ClientSession();
        session.StartGuest(new GuestAccountSession("guest-session", "Guest", DateTime.MaxValue));
        FriendshipClientStub client = new FriendshipClientStub();
        FriendshipViewModel viewModel = new FriendshipViewModel(client, session);

        await viewModel.FindPlayers("Bob");

        Assert.IsEmpty(client.Searches);
    }

    [TestMethod]
    public async Task LoadPendingRequests_MixedDirections_ShowsOnlyIncomingRequests()
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            PendingRequests = new[]
            {
                CreateRequest("incoming", OtherId, CallerId),
                CreateRequest("outgoing", CallerId, OtherId)
            }
        };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());

        await viewModel.LoadPendingRequests();

        Assert.AreSequenceEqual(new[] { "incoming" },
            Array.ConvertAll(viewModel.IncomingRequests, item => item.Request.RequestId));
    }

    [TestMethod]
    public async Task LoadPendingRequests_NotificationDuringRefresh_DoesNotDropRefresh()
    {
        TaskCompletionSource<FriendshipStatus> completion =
            new TaskCompletionSource<FriendshipStatus>();
        FriendshipClientStub client = new FriendshipClientStub { RequestsDelay = completion.Task };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());

        Task<FriendshipStatus> refresh = viewModel.LoadPendingRequests();
        await viewModel.LoadPendingRequests();
        completion.SetResult(FriendshipStatus.Success);
        await refresh;

        Assert.AreEqual(2, client.RequestReads);
    }

    [TestMethod]
    public async Task SendFriendRequest_ConcurrentSubmission_DoesNotSendDuplicate()
    {
        TaskCompletionSource<FriendshipStatus> completion =
            new TaskCompletionSource<FriendshipStatus>();
        FriendshipClientStub client = new FriendshipClientStub { Operation = completion.Task };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());

        Task<FriendshipStatus> first = viewModel.SendFriendRequest(OtherId);
        await viewModel.SendFriendRequest(OtherId);
        completion.SetResult(FriendshipStatus.Success);
        await first;

        Assert.AreEqual(1, client.SendCalls);
    }

    [TestMethod]
    public async Task SendFriendRequest_SelfReference_DoesNotCallServer()
    {
        FriendshipClientStub client = new FriendshipClientStub();
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());

        await viewModel.SendFriendRequest(CallerId);

        Assert.AreEqual(0, client.SendCalls);
    }

    [TestMethod]
    public async Task RespondToFriendRequest_OutgoingRequest_DoesNotRespondAsSender()
    {
        FriendshipClientStub client = new FriendshipClientStub();
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());

        await viewModel.RespondToFriendRequest(
            CreateRequest("outgoing", CallerId, OtherId), true);

        Assert.AreEqual(0, client.ResponseCalls);
    }

    [TestMethod]
    public async Task SendFriendRequest_TechnicalFailure_ReleasesSubmissionState()
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            Operation = Task.FromException<FriendshipStatus>(new InvalidOperationException())
        };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => viewModel.SendFriendRequest(OtherId));

        Assert.IsFalse(viewModel.IsSubmitting);
    }

    [TestMethod]
    public async Task SessionChanged_PreviouslyLoadedRequests_DiscardsPrivateRequestData()
    {
        ClientSession session = CreateSession();
        FriendshipClientStub client = new FriendshipClientStub
        {
            PendingRequests = new[] { CreateRequest("incoming", OtherId, CallerId) }
        };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, session);
        await viewModel.LoadPendingRequests();

        session.Clear();

        Assert.IsEmpty(viewModel.IncomingRequests);
    }

    [TestMethod]
    public async Task SendFriendRequest_ServiceUnavailable_ReturnsConnectionFailure()
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            Operation = Task.FromResult(FriendshipStatus.ServiceUnavailable)
        };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());
        FriendshipStatus expectedStatus = FriendshipStatus.ServiceUnavailable;

        FriendshipStatus actualStatus = await viewModel.SendFriendRequest(OtherId);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public async Task LoadPendingRequests_ServiceUnavailable_ReturnsConnectionFailure()
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            RequestsStatus = FriendshipStatus.ServiceUnavailable
        };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());
        FriendshipStatus expectedStatus = FriendshipStatus.ServiceUnavailable;

        FriendshipStatus actualStatus = await viewModel.LoadPendingRequests();

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public async Task RespondToFriendRequest_ServiceUnavailable_ReturnsConnectionFailure()
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            Operation = Task.FromResult(FriendshipStatus.ServiceUnavailable)
        };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());
        FriendshipStatus expectedStatus = FriendshipStatus.ServiceUnavailable;

        FriendshipStatus actualStatus = await viewModel.RespondToFriendRequest(
            CreateRequest("incoming", OtherId, CallerId), true);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public async Task LoadFriends_ServiceUnavailable_ReturnsConnectionFailure()
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            FriendsStatus = FriendshipStatus.ServiceUnavailable
        };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());
        FriendshipStatus expectedStatus = FriendshipStatus.ServiceUnavailable;

        FriendshipStatus actualStatus = await viewModel.LoadFriends();

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public async Task RemoveFriend_ServiceUnavailable_ReturnsConnectionFailure()
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            Operation = Task.FromResult(FriendshipStatus.ServiceUnavailable)
        };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());
        FriendshipStatus expectedStatus = FriendshipStatus.ServiceUnavailable;

        FriendshipStatus actualStatus = await viewModel.RemoveFriend(OtherId);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public async Task LoadPendingRequests_EmptyConfirmedList_ClearsPreviouslyDisplayedItems()
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            PendingRequests = new[] { CreateRequest("incoming", OtherId, CallerId) }
        };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());
        await viewModel.LoadPendingRequests();
        client.PendingRequests = Array.Empty<PendingFriendRequest>();
        int expectedCount = 0;

        await viewModel.LoadPendingRequests();
        int actualCount = viewModel.IncomingRequests.Length;

        Assert.AreEqual(expectedCount, actualCount);
    }

    [TestMethod]
    public async Task LoadFriends_EmptyConfirmedList_ClearsPreviouslyDisplayedItems()
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            Friends = new[] { new FriendSummary(OtherId, "Bob", false, true) }
        };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());
        await viewModel.LoadFriends();
        client.Friends = Array.Empty<FriendSummary>();
        int expectedCount = 0;

        await viewModel.LoadFriends();
        int actualCount = viewModel.Friends.Length;

        Assert.AreEqual(expectedCount, actualCount);
    }

    [TestMethod]
    public async Task RespondToFriendRequest_TechnicalFailure_PreservesDisplayedItems()
    {
        FaultException<ServerProxy.ServiceFault> expectedFailure =
            new FaultException<ServerProxy.ServiceFault>(new ServerProxy.ServiceFault());
        FriendshipClientStub client = new FriendshipClientStub
        {
            PendingRequests = new[] { CreateRequest("incoming", OtherId, CallerId) },
            Operation = Task.FromException<FriendshipStatus>(expectedFailure)
        };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());
        await viewModel.LoadPendingRequests();
        FriendRequestItem[] expectedItems = viewModel.IncomingRequests;
        FaultException<ServerProxy.ServiceFault>? actualFailure = null;

        try
        {
            await viewModel.RespondToFriendRequest(
                CreateRequest("incoming", OtherId, CallerId), true);
        }
        catch (FaultException<ServerProxy.ServiceFault> failure)
        {
            actualFailure = failure;
        }

        Assert.AreEqual((expectedFailure, expectedItems),
            (actualFailure, viewModel.IncomingRequests));
    }

    [TestMethod]
    public async Task RemoveFriend_TechnicalFailure_PreservesDisplayedItems()
    {
        FaultException<ServerProxy.ServiceFault> expectedFailure =
            new FaultException<ServerProxy.ServiceFault>(new ServerProxy.ServiceFault());
        FriendshipClientStub client = new FriendshipClientStub
        {
            Friends = new[] { new FriendSummary(OtherId, "Bob", false, true) },
            Operation = Task.FromException<FriendshipStatus>(expectedFailure)
        };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());
        await viewModel.LoadFriends();
        FriendItem[] expectedItems = viewModel.Friends;
        FaultException<ServerProxy.ServiceFault>? actualFailure = null;

        try
        {
            await viewModel.RemoveFriend(OtherId);
        }
        catch (FaultException<ServerProxy.ServiceFault> failure)
        {
            actualFailure = failure;
        }

        Assert.AreEqual((expectedFailure, expectedItems), (actualFailure, viewModel.Friends));
    }

    private static ClientSession CreateSession()
    {
        ClientSession session = new ClientSession();
        session.StartAuthenticated(new AuthenticatedAccountSession("friendship-session", CallerId,
            "Alice", "alice@example.test", "en-US", DateTime.MaxValue));
        return session;
    }

    private static PendingFriendRequest CreateRequest(
        string requestId, long senderId, long recipientId)
    {
        return new PendingFriendRequest(requestId, new PlayerAccount(senderId, "Sender", false),
            new PlayerAccount(recipientId, "Recipient", false), DateTime.UtcNow);
    }

    internal sealed class FriendshipClientStub : IFriendshipClient
    {
        public bool IsConnected { get; set; } = true;
        internal List<string> Searches { get; } = new List<string>();
        internal bool SearchHasProfileImage { get; set; } = true;
        internal TaskCompletionSource<bool> SearchStarted { get; } =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        internal PlayerAccount[] Players { get; private set; } = Array.Empty<PlayerAccount>();
        internal PendingFriendRequest[] PendingRequests { get; set; }
            = Array.Empty<PendingFriendRequest>();
        internal FriendSummary[] Friends { get; set; } = Array.Empty<FriendSummary>();
        internal FriendshipStatus RequestsStatus { get; set; } = FriendshipStatus.Success;
        internal FriendshipStatus FriendsStatus { get; set; } = FriendshipStatus.Success;
        internal Exception? FriendsFailure { get; set; }
        internal Task<FriendshipStatus>? SearchDelay { get; set; }
        internal Task<FriendshipStatus>? RequestsDelay { get; set; }
        internal Task<FriendshipStatus> Operation { get; set; }
            = Task.FromResult(FriendshipStatus.Success);
        internal int SendCalls { get; private set; }
        internal int ResponseCalls { get; private set; }
        internal Action? BeforeResponse { get; set; }
        internal int RemovalCalls { get; private set; }
        internal int RequestReads { get; private set; }

        public async Task<FriendshipStatus> FindPlayers(string sessionToken, string searchText)
        {
            Searches.Add(searchText);
            Task<FriendshipStatus>? pending = SearchDelay;
            SearchDelay = null;
            SearchStarted.TrySetResult(true);
            if (pending != null)
            {
                await pending;
            }
            Players = new[] { new PlayerAccount(OtherId, searchText, SearchHasProfileImage) };
            return FriendshipStatus.Success;
        }

        public async Task<FriendshipStatus> LoadPendingRequests(string sessionToken)
        {
            RequestReads++;
            Task<FriendshipStatus>? pending = RequestsDelay;
            RequestsDelay = null;
            if (pending != null)
            {
                await pending;
            }
            return RequestsStatus;
        }

        public Task<FriendshipStatus> LoadFriends(string sessionToken)
        {
            return FriendsFailure == null ? Task.FromResult(FriendsStatus)
                : Task.FromException<FriendshipStatus>(FriendsFailure);
        }

        public FriendSummary[] ReadFriends()
        {
            return Friends;
        }

        public PlayerAccount[] ReadPlayers()
        {
            return Players;
        }

        public PendingFriendRequest[] ReadPendingRequests()
        {
            return PendingRequests;
        }

        public Task<FriendshipStatus> SendFriendRequest(
            string sessionToken, long recipientAccountId)
        {
            SendCalls++;
            return Operation;
        }

        public Task<FriendshipStatus> RespondToFriendRequest(
            string sessionToken, string requestId, bool accept)
        {
            ResponseCalls++;
            BeforeResponse?.Invoke();
            return Operation;
        }

        public Task<FriendshipStatus> RemoveFriend(string sessionToken, long friendAccountId)
        {
            RemovalCalls++;
            return Operation;
        }
    }
}
