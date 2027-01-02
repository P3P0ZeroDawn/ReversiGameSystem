using System;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.Persistence.Matches;
using ReversiGameSystem.Server.Persistence.Model;

namespace ReversiGameSystem.Server.Tests.IntegrationTests.Repository;

[TestClass]
[DoNotParallelize]
[TestCategory("Integration")]
[TestCategory("Database")]
public sealed class MatchInvitationRepositoryIntegrationTests : RepositoryIntegrationTestBase
{
    private const string CreatorUsername = "invitationCreator";
    private const string CreatorEmail = "creator@example.com";
    private const string InvitedUsername = "invitedPlayer";
    private const string InvitedEmail = "invited@example.com";
    private const string RivalUsername = "otherPlayer";
    private const string RivalEmail = "other@example.com";
    private const string AcceptedFriendshipStatus = "ACCEPTED";
    private const int InvalidTurnDurationSeconds = 121;
    private static readonly DateTime InvitationTimestampUtc =
        new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private static LocalDbTestDatabase? _database;
    private MatchRepository _repository = null!;
    private AuthenticatedSession _creator = null!;
    private AuthenticatedSession _invited = null!;
    private AuthenticatedSession _rival = null!;

    [ClassInitialize]
    public static void ClassInitialize(TestContext context)
    {
        _database = InitializeDatabase();
    }

    [ClassCleanup]
    public static void ClassCleanup()
    {
        CleanupDatabase(_database);
    }

    [TestInitialize]
    public void TestInitialize()
    {
        _database?.ResetMutableTables();
        _repository = new MatchRepository(NullLogger<MatchRepository>.Instance);
        _creator = CreateSession(CreatorUsername, CreatorEmail);
        _invited = CreateSession(InvitedUsername, InvitedEmail);
        _rival = CreateSession(RivalUsername, RivalEmail);
        using ReversiGameSystemEntities context = CreateFreshContext();
        context.Friendship.Add(new Friendship
        {
            accountIdA = _creator.AccountId,
            accountIdB = _invited.AccountId,
            requestedByAccountId = _creator.AccountId,
            statusCode = AcceptedFriendshipStatus,
            requestedAtUtc = InvitationTimestampUtc,
            respondedAtUtc = InvitationTimestampUtc
        });
        context.SaveChanges();
    }

    [TestMethod]
    public void PreparePrivateInvitation_ConnectedFriend_PersistsPrivacyAndInvitedAccount()
    {
        Match invitation = PrepareInvitation();

        using ReversiGameSystemEntities context = CreateFreshContext();
        GameMatch actualMatch = context.GameMatch.AsNoTracking().Include(match => match.Account)
            .Single(match => match.matchId == invitation.Id);

        Assert.IsTrue(actualMatch.isPrivate);
        Assert.AreEqual(_invited.AccountId, actualMatch.invitedAccountId);
        Assert.AreEqual(_invited.AccountId, actualMatch.Account.accountId);
        Assert.IsNull(actualMatch.invitationConfirmedAtUtc);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void GetAvailableMatches_PrivateInvitation_DoesNotExposeMatch(bool confirmDelivery)
    {
        Match invitation = PrepareInvitation();
        if (confirmDelivery)
        {
            _repository.MarkInvitationDelivered(
                _creator.AccountId, invitation.Id, InvitationTimestampUtc);
        }

        Match[] actualMatches = TestAssert.IsNotNull(
            _repository.GetAvailableMatches(new MatchPlayer(_rival)).Value);

        Assert.IsEmpty(actualMatches);
    }

    [TestMethod]
    public void JoinMatch_PendingInvitation_RejectsInvitedPlayer()
    {
        Match invitation = PrepareInvitation();
        string code = TestAssert.IsNotNull(invitation.Code);

        MatchResult<Match> actualResult = _repository.JoinMatch(
            new MatchPlayer(_invited), code, InvitationTimestampUtc);

        Assert.AreEqual(MatchStatus.MatchCodeUnavailable, actualResult.Status);
    }

    [TestMethod]
    public void MarkInvitationDelivered_Creator_PersistsConfirmationTimestamp()
    {
        Match invitation = PrepareInvitation();
        DateTime expectedTimestamp = InvitationTimestampUtc.AddSeconds(1);

        _repository.MarkInvitationDelivered(_creator.AccountId, invitation.Id, expectedTimestamp);

        using ReversiGameSystemEntities context = CreateFreshContext();
        DateTime? actualTimestamp = context.GameMatch.AsNoTracking()
            .Single(match => match.matchId == invitation.Id).invitationConfirmedAtUtc;
        Assert.AreEqual(expectedTimestamp, actualTimestamp);
    }

    [TestMethod]
    public void MarkInvitationDelivered_OtherPlayer_DoesNotConfirmInvitation()
    {
        Match invitation = PrepareInvitation();

        MatchResult<Match> actualResult = _repository.MarkInvitationDelivered(
            _rival.AccountId, invitation.Id, InvitationTimestampUtc);

        Assert.AreEqual(MatchStatus.Unauthorized, actualResult.Status);
        using ReversiGameSystemEntities context = CreateFreshContext();
        DateTime? actualTimestamp = context.GameMatch.AsNoTracking()
            .Single(match => match.matchId == invitation.Id).invitationConfirmedAtUtc;
        Assert.IsNull(actualTimestamp);
    }

    [TestMethod]
    public void JoinMatch_ConfirmedInvitation_RejectsOtherPlayer()
    {
        Match invitation = PrepareInvitation();
        string code = TestAssert.IsNotNull(invitation.Code);
        _repository.MarkInvitationDelivered(
            _creator.AccountId, invitation.Id, InvitationTimestampUtc);

        MatchResult<Match> actualResult = _repository.JoinMatch(
            new MatchPlayer(_rival), code, InvitationTimestampUtc);

        Assert.AreEqual(MatchStatus.Unauthorized, actualResult.Status);
    }

    [TestMethod]
    public void JoinMatch_ConfirmedInvitation_AddsInvitedPlayer()
    {
        Match invitation = PrepareInvitation();
        string code = TestAssert.IsNotNull(invitation.Code);
        _repository.MarkInvitationDelivered(
            _creator.AccountId, invitation.Id, InvitationTimestampUtc);

        MatchResult<Match> actualResult = _repository.JoinMatch(
            new MatchPlayer(_invited), code, InvitationTimestampUtc);

        Assert.AreEqual(MatchStatus.Success, actualResult.Status);
        using ReversiGameSystemEntities context = CreateFreshContext();
        long? actualOpponentId = context.MatchParticipant.AsNoTracking()
            .Single(player => player.matchId == invitation.Id && !player.isCreator).accountId;
        Assert.AreEqual(_invited.AccountId, actualOpponentId);
    }

    [TestMethod]
    public void PreparePrivateInvitation_InvalidDuration_RollsBackMatchAndParticipant()
    {
        MatchSettings settings = new MatchSettings
        {
            TurnDurationSeconds = InvalidTurnDurationSeconds
        };
        Action prepareInvitation = () => _repository.PreparePrivateInvitation(
            _creator, _invited.AccountId, settings, InvitationTimestampUtc);

        Assert.Throws<DbUpdateException>(prepareInvitation);

        using ReversiGameSystemEntities context = CreateFreshContext();
        Assert.IsFalse(context.GameMatch.Any());
        Assert.IsFalse(context.MatchParticipant.Any());
    }

    private Match PrepareInvitation()
    {
        MatchInvitationPreparation preparation = TestAssert.IsNotNull(
            _repository.PreparePrivateInvitation(
                _creator, _invited.AccountId, new MatchSettings(), InvitationTimestampUtc).Value);
        return preparation.Match;
    }

    private static AuthenticatedSession CreateSession(string username, string emailAddress)
    {
        long accountId = SeedAccount(username, emailAddress);
        return new AuthenticatedSession("token-" + accountId, accountId, username, emailAddress,
            "en-US", InvitationTimestampUtc.AddHours(1));
    }
}
