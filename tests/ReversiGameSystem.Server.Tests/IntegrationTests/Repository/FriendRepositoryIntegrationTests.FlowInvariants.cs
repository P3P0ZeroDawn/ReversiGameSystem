using System;
using System.Data.Entity.Infrastructure;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Friendships;
using ReversiGameSystem.Server.Persistence.Friendships;
using ReversiGameSystem.Server.Persistence.Model;

namespace ReversiGameSystem.Server.Tests.IntegrationTests.Repository;

public sealed partial class FriendRepositoryIntegrationTests
{
    private const string RejectedStatus = "REJECTED";

    [TestMethod]
    public void RespondToRequest_Reject_PersistsRejectionWithoutConfirmedFriendship()
    {
        long senderId = SeedAccount(CallerUsername, CallerEmail);
        long recipientId = SeedAccount(AmyUsername, "amy.reject@example.com");
        FriendRepository repository = new FriendRepository();
        repository.CreatePendingRequest(senderId, recipientId);
        PendingFriendRequest pending = repository.ReadPendingRequests(recipientId).Single();

        repository.RespondToRequest(recipientId, pending, false);

        using ReversiGameSystemEntities verification = CreateFreshContext();
        Friendship persisted = verification.Friendship.Single();
        bool actualRejectedWithoutFriendship = persisted.statusCode == RejectedStatus
            && persisted.respondedAtUtc.HasValue
            && !repository.AreFriends(senderId, recipientId);
        Assert.IsTrue(actualRejectedWithoutFriendship);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void CreatePendingRequest_DatabaseRejectsWrite_PreservesPreviousState(bool retryRejected)
    {
        long senderId = SeedAccount(CallerUsername, CallerEmail);
        long recipientId = SeedAccount(AmyUsername, "amy.write@example.com");
        FriendRepository repository = new FriendRepository();
        if (retryRejected)
        {
            repository.CreatePendingRequest(senderId, recipientId);
            PendingFriendRequest pending = repository.ReadPendingRequests(recipientId).Single();
            repository.RespondToRequest(recipientId, pending, false);
        }

        VerifyRejectedFriendshipWrite(() => repository.CreatePendingRequest(senderId, recipientId));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void RespondToRequest_DatabaseRejectsWrite_PreservesPendingRequest(bool accept)
    {
        long senderId = SeedAccount(CallerUsername, CallerEmail);
        long recipientId = SeedAccount(AmyUsername, "amy.response@example.com");
        FriendRepository repository = new FriendRepository();
        repository.CreatePendingRequest(senderId, recipientId);
        PendingFriendRequest pending = repository.ReadPendingRequests(recipientId).Single();

        VerifyRejectedFriendshipWrite(
            () => repository.RespondToRequest(recipientId, pending, accept));
    }

    [TestMethod]
    public void RemoveFriendship_DatabaseRejectsWrite_PreservesAcceptedFriendship()
    {
        long senderId = SeedAccount(CallerUsername, CallerEmail);
        long recipientId = SeedAccount(AmyUsername, "amy.remove@example.com");
        FriendRepository repository = new FriendRepository();
        repository.CreatePendingRequest(senderId, recipientId);
        PendingFriendRequest pending = repository.ReadPendingRequests(recipientId).Single();
        repository.RespondToRequest(recipientId, pending, true);

        VerifyRejectedFriendshipWrite(() => repository.RemoveFriendship(senderId, recipientId));
    }

    [TestMethod]
    public void RemoveFriendship_ExistingMatchAndMessage_PreservesHistory()
    {
        const string MatchCode = "HISTORY1";
        const string FinishedStatus = "FINISHED";
        const string MessageContent = "Historical message";
        const int DurationSeconds = 30;
        const byte SenderSeat = 1;
        const byte RecipientSeat = 2;
        const int ParticipantCount = 2;
        const int MessageNumber = 1;
        long senderId = SeedAccount(CallerUsername, CallerEmail);
        long recipientId = SeedAccount(AmyUsername, "amy.history@example.com");
        FriendRepository repository = new FriendRepository();
        repository.CreatePendingRequest(senderId, recipientId);
        PendingFriendRequest pending = repository.ReadPendingRequests(recipientId).Single();
        repository.RespondToRequest(recipientId, pending, true);
        DateTime nowUtc = DateTime.UtcNow;
        if (!repository.AreFriends(senderId, recipientId))
        {
            throw new InvalidOperationException("The historical friendship was not established.");
        }
        using ReversiGameSystemEntities context = CreateFreshContext();
        GameMatch match = new GameMatch
        {
            matchCode = MatchCode,
            statusCode = FinishedStatus,
            turnDurationSeconds = DurationSeconds,
            countsTowardStatistics = true,
            createdAtUtc = nowUtc,
            startedAtUtc = nowUtc,
            endedAtUtc = nowUtc
        };
        context.GameMatch.Add(match);
        context.SaveChanges();
        SeedHistoricalParticipant(context, match.matchId, senderId, SenderSeat, CallerUsername);
        SeedHistoricalParticipant(context, match.matchId, recipientId, RecipientSeat, AmyUsername);
        context.ChatMessage.Add(new ChatMessage
        {
            matchId = match.matchId,
            messageNumber = MessageNumber,
            senderSeatNumber = SenderSeat,
            content = MessageContent,
            sentAtUtc = nowUtc
        });
        context.SaveChanges();

        repository.RemoveFriendship(senderId, recipientId);

        using ReversiGameSystemEntities verification = CreateFreshContext();
        bool actualHistoryPreserved = verification.GameMatch.Any(row => row.matchId == match.matchId
                && row.statusCode == FinishedStatus)
            && verification.MatchParticipant.Count(row => row.matchId == match.matchId
                && (row.accountId == senderId || row.accountId == recipientId)) == ParticipantCount
            && verification.ChatMessage.Any(row => row.matchId == match.matchId
                && row.messageNumber == MessageNumber && row.content == MessageContent
                && row.senderSeatNumber == SenderSeat)
            && !repository.AreFriends(senderId, recipientId);
        Assert.IsTrue(actualHistoryPreserved);
    }

    private static void VerifyRejectedFriendshipWrite(Action operation)
    {
        const string CreateTrigger = "CREATE TRIGGER dbo.RejectFriendshipWrite ON dbo.Friendship "
            + "AFTER INSERT, UPDATE AS BEGIN "
            + "THROW 51000, 'Rejected test friendship write.', 1; END";
        const string DropTrigger = "DROP TRIGGER dbo.RejectFriendshipWrite";
        object[] expectedState = ReadFriendshipState();
        using ReversiGameSystemEntities context = CreateFreshContext();
        context.Database.ExecuteSqlCommand(CreateTrigger);
        try
        {
            Assert.Throws<DbUpdateException>(operation);

            object[] actualState = ReadFriendshipState();
            CollectionAssert.AreEqual(expectedState, actualState);
        }
        finally
        {
            context.Database.ExecuteSqlCommand(DropTrigger);
        }
    }

    private static object[] ReadFriendshipState()
    {
        using ReversiGameSystemEntities context = CreateFreshContext();
        return context.Friendship.OrderBy(row => row.accountIdA).ThenBy(row => row.accountIdB)
            .Select(row => new
            {
                row.accountIdA,
                row.accountIdB,
                row.requestedByAccountId,
                row.statusCode,
                row.requestedAtUtc,
                row.respondedAtUtc,
                row.endedAtUtc
            }).ToArray().Cast<object>().ToArray();
    }

    private static void SeedHistoricalParticipant(
        ReversiGameSystemEntities context, long matchId, long accountId, byte seat, string username)
    {
        const string RegisteredType = "REGISTERED";
        const string BlackColor = "BLACK";
        const string WhiteColor = "WHITE";
        const byte FirstSeat = 1;
        context.MatchParticipant.Add(new MatchParticipant
        {
            matchId = matchId,
            seatNumber = seat,
            accountId = accountId,
            participantTypeCode = RegisteredType,
            displayNameSnapshot = username,
            pieceColorCode = seat == FirstSeat ? BlackColor : WhiteColor,
            joinedAtUtc = DateTime.UtcNow,
            isCreator = seat == FirstSeat
        });
        context.SaveChanges();
    }
}
