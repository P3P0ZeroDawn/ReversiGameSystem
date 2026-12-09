using System.Threading.Tasks;

namespace ReversiGameSystem.Friendships;

internal interface IFriendshipClient
{
    public bool IsConnected { get; }

    public FriendSummary[] ReadFriends();

    public PlayerAccount[] ReadPlayers();

    public PendingFriendRequest[] ReadPendingRequests();

    public Task<FriendshipStatus> LoadFriends(string sessionToken);

    public Task<FriendshipStatus> FindPlayers(string sessionToken, string searchText);

    public Task<FriendshipStatus> LoadPendingRequests(string sessionToken);

    public Task<FriendshipStatus> SendFriendRequest(string sessionToken, long recipientAccountId);

    public Task<FriendshipStatus> RespondToFriendRequest(
        string sessionToken, string requestId, bool accept);

    public Task<FriendshipStatus> RemoveFriend(string sessionToken, long friendAccountId);
}
