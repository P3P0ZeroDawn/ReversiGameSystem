namespace ReversiGameSystem.Server.Application.Friendships;

public interface IFriendshipRepository
{
    public bool IsAccountActive(long accountId);

    public FriendAccount[] GetFriends(long accountId);

    public bool AreFriends(long accountId, long friendAccountId);

    public long[] ReadConfirmedFriendIds(long accountId);

    public FriendAccount[] FindPlayers(long accountId, string searchText);

    public FriendshipResult<PendingFriendRequest> CreatePendingRequest(long senderId,
        long recipientId);

    public PendingFriendRequest[] ReadPendingRequests(long accountId);

    public FriendshipStatus RespondToRequest(long accountId, PendingFriendRequest request,
        bool accept);

    public FriendshipStatus RemoveFriendship(long accountId, long friendAccountId);
}
