using System;
using System.Data;
using System.Data.Entity;
using System.Data.SqlClient;
using System.Linq;
using ReversiGameSystem.Server.Application.Friendships;
using ReversiGameSystem.Server.Persistence.Model;

namespace ReversiGameSystem.Server.Persistence.Friendships;

public sealed class FriendRepository : IFriendshipRepository
{
    private const string ActiveStatus = "ACTIVE";
    private const string AcceptedStatus = "ACCEPTED";
    private const string PendingStatus = "PENDING";
    private const string RejectedStatus = "REJECTED";
    private const string RemovedStatus = "REMOVED";
    private const string FirstAccountParameter = "@firstAccountId";
    private const string SecondAccountParameter = "@secondAccountId";
    private const int PairAccountCount = 2;
    private const int NextRequestMillisecond = 1;
    private const string LockedRelationshipSql =
        "SELECT accountIdA, accountIdB, requestedByAccountId, statusCode, "
        + "requestedAtUtc, respondedAtUtc, endedAtUtc "
        + "FROM dbo.Friendship WITH (UPDLOCK, HOLDLOCK) "
        + "WHERE accountIdA = @firstAccountId AND accountIdB = @secondAccountId";

    public bool IsAccountActive(long accountId)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        return context.Account.AsNoTracking().Any(account =>
            account.accountId == accountId && account.statusCode == ActiveStatus);
    }

    public FriendAccount[] GetFriends(long accountId)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        return context.Friendship.AsNoTracking()
            .Join(
                context.Account,
                relationship => accountId,
                caller => caller.accountId,
                (relationship, caller) => new { Relationship = relationship, Caller = caller })
            .Join(
                context.Account,
                pair => pair.Relationship.accountIdA == accountId
                    ? pair.Relationship.accountIdB
                    : pair.Relationship.accountIdA,
                friend => friend.accountId,
                (pair, friend) => new { pair.Relationship, pair.Caller, Friend = friend })
            .Where(item => (item.Relationship.accountIdA == accountId
                    || item.Relationship.accountIdB == accountId)
                && item.Relationship.statusCode == AcceptedStatus
                && item.Relationship.endedAtUtc == null
                && item.Friend.accountId != accountId
                && item.Caller.statusCode == ActiveStatus
                && item.Friend.statusCode == ActiveStatus)
            .OrderBy(item => item.Friend.username)
            .ThenBy(item => item.Friend.accountId)
            .Select(item => new
            {
                item.Friend.accountId,
                item.Friend.username,
                HasProfileImage = item.Friend.profileImageUri != null
                    && item.Friend.profileImageUri != ""
            })
            .ToArray()
            .Select(friend => new FriendAccount(
                friend.accountId, friend.username, friend.HasProfileImage))
            .ToArray();
    }

    public bool AreFriends(long accountId, long friendAccountId)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        return context.Friendship.AsNoTracking()
            .Join(
                context.Account,
                relationship => accountId,
                caller => caller.accountId,
                (relationship, caller) => new { Relationship = relationship, Caller = caller })
            .Join(
                context.Account,
                pair => friendAccountId,
                friend => friend.accountId,
                (pair, friend) => new { pair.Relationship, pair.Caller, Friend = friend })
            .Any(item => ((item.Relationship.accountIdA == accountId
                        && item.Relationship.accountIdB == friendAccountId)
                    || (item.Relationship.accountIdB == accountId
                        && item.Relationship.accountIdA == friendAccountId))
                && accountId != friendAccountId
                && item.Relationship.statusCode == AcceptedStatus
                && item.Relationship.endedAtUtc == null
                && item.Caller.statusCode == ActiveStatus
                && item.Friend.statusCode == ActiveStatus);
    }

    public long[] ReadConfirmedFriendIds(long accountId)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        return context.Friendship.AsNoTracking()
            .Join(
                context.Account,
                relationship => accountId,
                caller => caller.accountId,
                (relationship, caller) => new { Relationship = relationship, Caller = caller })
            .Join(
                context.Account,
                pair => pair.Relationship.accountIdA == accountId
                    ? pair.Relationship.accountIdB
                    : pair.Relationship.accountIdA,
                friend => friend.accountId,
                (pair, friend) => new { pair.Relationship, pair.Caller, Friend = friend })
            .Where(item => (item.Relationship.accountIdA == accountId
                    || item.Relationship.accountIdB == accountId)
                && item.Relationship.statusCode == AcceptedStatus
                && item.Relationship.endedAtUtc == null
                && item.Friend.accountId != accountId
                && item.Caller.statusCode == ActiveStatus
                && item.Friend.statusCode == ActiveStatus)
            .Select(item => item.Friend.accountId)
            .ToArray();
    }
    public FriendAccount[] FindPlayers(long accountId, string searchText)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        IQueryable<Account> accounts = context.Account.AsNoTracking()
            .Where(account => account.accountId != accountId
                && account.statusCode == ActiveStatus && account.username.Contains(searchText))
            .Where(account => !context.Friendship.Any(relationship =>
                relationship.statusCode == AcceptedStatus && relationship.endedAtUtc == null
                && ((relationship.accountIdA == accountId
                        && relationship.accountIdB == account.accountId)
                    || (relationship.accountIdB == accountId
                        && relationship.accountIdA == account.accountId))))
            .OrderBy(account => account.username).ThenBy(account => account.accountId);
        return ReadFriendAccounts(accounts);
    }

    public FriendshipResult<PendingFriendRequest> CreatePendingRequest(
        long senderId, long recipientId)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        using DbContextTransaction transaction = context.Database.BeginTransaction(
            IsolationLevel.Serializable);
        Friendship? relationship = ReadLockedRelationship(context, senderId, recipientId)
            .SingleOrDefault();
        FriendAccount[] accounts = ReadActiveAccounts(context, senderId, recipientId);
        FriendAccount? sender = accounts.SingleOrDefault(account => account.AccountId == senderId);
        FriendAccount? recipient = accounts.SingleOrDefault(
            account => account.AccountId == recipientId);
        if (sender == null)
        {
            return new FriendshipResult<PendingFriendRequest>(FriendshipStatus.InactiveAccount);
        }
        if (recipient == null)
        {
            return new FriendshipResult<PendingFriendRequest>(FriendshipStatus.AccountNotFound);
        }
        if (relationship != null && relationship.endedAtUtc == null)
        {
            if (relationship.statusCode == AcceptedStatus)
            {
                return new FriendshipResult<PendingFriendRequest>(
                    FriendshipStatus.FriendshipAlreadyExists);
            }
            if (relationship.statusCode == PendingStatus)
            {
                return new FriendshipResult<PendingFriendRequest>(
                    FriendshipStatus.RequestAlreadyPending);
            }
        }
        Friendship pending = PreparePendingRelationship(relationship, senderId, recipientId);
        if (relationship == null)
        {
            context.Friendship.Add(pending);
        }
        context.SaveChanges();
        transaction.Commit();
        PendingFriendRequest request = MapRequest(pending, sender, recipient);
        return new FriendshipResult<PendingFriendRequest>(request);
    }

    public PendingFriendRequest[] ReadPendingRequests(long accountId)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        return context.Friendship.AsNoTracking()
            .Join(
                context.Account,
                relationship => relationship.requestedByAccountId,
                sender => sender.accountId,
                (relationship, sender) => new { Relationship = relationship, Sender = sender })
            .Join(
                context.Account,
                pair => pair.Relationship.accountIdA == pair.Relationship.requestedByAccountId
                    ? pair.Relationship.accountIdB
                    : pair.Relationship.accountIdA,
                recipient => recipient.accountId,
                (pair, recipient) => new
                {
                    pair.Relationship,
                    pair.Sender,
                    Recipient = recipient
                })
            .Where(item => (item.Relationship.accountIdA == accountId
                    || item.Relationship.accountIdB == accountId)
                && item.Relationship.requestedByAccountId != accountId
                && item.Relationship.statusCode == PendingStatus
                && item.Relationship.endedAtUtc == null
                && item.Sender.statusCode == ActiveStatus
                && item.Recipient.statusCode == ActiveStatus)
            .OrderBy(item => item.Relationship.requestedAtUtc)
            .ThenBy(item => item.Relationship.accountIdA)
            .ThenBy(item => item.Relationship.accountIdB)
            .Select(item => new
            {
                item.Relationship,
                SenderId = item.Sender.accountId,
                SenderName = item.Sender.username,
                SenderHasImage = item.Sender.profileImageUri != null
                    && item.Sender.profileImageUri != "",
                RecipientId = item.Recipient.accountId,
                RecipientName = item.Recipient.username,
                RecipientHasImage = item.Recipient.profileImageUri != null
                    && item.Recipient.profileImageUri != ""
            })
            .ToArray()
            .Select(item => MapRequest(
                item.Relationship,
                new FriendAccount(item.SenderId, item.SenderName, item.SenderHasImage),
                new FriendAccount(item.RecipientId, item.RecipientName, item.RecipientHasImage)))
            .ToArray();
    }

    public FriendshipStatus RespondToRequest(
        long accountId, PendingFriendRequest request, bool accept)
    {
        if (request.Recipient.AccountId != accountId)
        {
            return FriendshipStatus.UnauthorizedRequest;
        }
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        using DbContextTransaction transaction = context.Database.BeginTransaction(
            IsolationLevel.Serializable);
        Friendship? relationship = ReadLockedRelationship(
            context, request.Sender.AccountId, request.Recipient.AccountId).SingleOrDefault();
        if (relationship == null || relationship.statusCode != PendingStatus
            || relationship.endedAtUtc != null
            || relationship.requestedAtUtc != request.CreatedAtUtc
            || relationship.requestedByAccountId != request.Sender.AccountId)
        {
            return FriendshipStatus.RequestUnavailable;
        }
        FriendAccount[] accounts = ReadActiveAccounts(context, accountId, request.Sender.AccountId);
        if (!accounts.Any(account => account.AccountId == accountId))
        {
            return FriendshipStatus.InactiveAccount;
        }
        if (accounts.Length != PairAccountCount)
        {
            return FriendshipStatus.AccountNotFound;
        }
        relationship.statusCode = accept ? AcceptedStatus : RejectedStatus;
        relationship.respondedAtUtc = DateTime.UtcNow;
        context.SaveChanges();
        transaction.Commit();
        return FriendshipStatus.Success;
    }

    public FriendshipStatus RemoveFriendship(long accountId, long friendAccountId)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        using DbContextTransaction transaction = context.Database.BeginTransaction(
            IsolationLevel.Serializable);
        Friendship? relationship = ReadLockedRelationship(context, accountId, friendAccountId)
            .SingleOrDefault();
        if (relationship == null || relationship.statusCode != AcceptedStatus
            || relationship.endedAtUtc != null)
        {
            return FriendshipStatus.FriendshipNotFound;
        }
        if (!context.Account.Any(account => account.accountId == accountId
            && account.statusCode == ActiveStatus))
        {
            return FriendshipStatus.InactiveAccount;
        }
        relationship.statusCode = RemovedStatus;
        relationship.endedAtUtc = DateTime.UtcNow;
        context.SaveChanges();
        transaction.Commit();
        return FriendshipStatus.Success;
    }

    private static Friendship[] ReadLockedRelationship(
        ReversiGameSystemEntities context, long accountId, long friendAccountId)
    {
        long firstAccountId = Math.Min(accountId, friendAccountId);
        long secondAccountId = Math.Max(accountId, friendAccountId);
        return context.Friendship.SqlQuery(LockedRelationshipSql,
            new SqlParameter(FirstAccountParameter, firstAccountId),
            new SqlParameter(SecondAccountParameter, secondAccountId)).ToArray();
    }

    private static FriendAccount[] ReadActiveAccounts(
        ReversiGameSystemEntities context, long accountId, long otherAccountId)
    {
        IQueryable<Account> accounts = context.Account.AsNoTracking()
            .Where(account => (account.accountId == accountId
                    || account.accountId == otherAccountId)
                && account.statusCode == ActiveStatus);
        return ReadFriendAccounts(accounts);
    }

    private static Friendship PreparePendingRelationship(
        Friendship? relationship, long senderId, long recipientId)
    {
        DateTime now = DateTime.UtcNow;
        long ticks = now.Ticks - now.Ticks % TimeSpan.TicksPerMillisecond;
        DateTime createdAtUtc = new DateTime(ticks, DateTimeKind.Utc);
        if (relationship == null)
        {
            relationship = new Friendship
            {
                accountIdA = Math.Min(senderId, recipientId),
                accountIdB = Math.Max(senderId, recipientId)
            };
        }
        else if (createdAtUtc <= relationship.requestedAtUtc)
        {
            createdAtUtc = relationship.requestedAtUtc.AddMilliseconds(NextRequestMillisecond);
        }
        relationship.requestedByAccountId = senderId;
        relationship.statusCode = PendingStatus;
        relationship.requestedAtUtc = createdAtUtc;
        relationship.respondedAtUtc = null;
        relationship.endedAtUtc = null;
        return relationship;
    }

    private static FriendAccount[] ReadFriendAccounts(IQueryable<Account> accounts)
    {
        return accounts.Select(account => new
        {
            account.accountId,
            account.username,
            HasProfileImage = account.profileImageUri != null && account.profileImageUri != ""
        }).ToArray()
            .Select(account => new FriendAccount(
                account.accountId, account.username, account.HasProfileImage)).ToArray();
    }

    private static PendingFriendRequest MapRequest(
        Friendship relationship, FriendAccount sender, FriendAccount recipient)
    {
        return new PendingFriendRequest(sender, recipient, relationship.requestedAtUtc);
    }
}
