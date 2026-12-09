using System;
using System.Data.Entity.Infrastructure;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Persistence.Accounts;
using ReversiGameSystem.Server.Persistence.Model;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.IntegrationTests.Repository;

public sealed partial class AccountRepositoryIntegrationTests
{
    private const string FinishedMatchStatusCode = "FINISHED";
    private const string HistoricalMatchCode = "HISTORY001";
    private const string WinningResultCode = "WIN";
    private const string HistoricalChatContent = "Good game!";
    private const string ManualMoveSourceCode = "MANUAL";
    private const string HistoricalEndReasonCode = "NO_LEGAL_MOVES";
    private const string RegisteredParticipantType = "REGISTERED";
    private const string HistoricalPieceColor = "BLACK";
    private const byte HistoricalSeatNumber = 1;
    private const byte HistoricalPieceCount = 40;
    private const byte HistoricalMoveRow = 2;
    private const byte HistoricalMoveColumn = 3;
    private const int FirstHistoryEntryNumber = 1;
    private const short HistoricalTurnDurationSeconds = 30;
    private const string RejectPasswordWriteCommand =
        "CREATE TRIGGER dbo.RejectPasswordWrite ON dbo.Account "
        + "AFTER UPDATE AS BEGIN THROW 51000, 'Rejected test password update.', 1; END";
    private const string RemovePasswordWriteTriggerCommand =
        "DROP TRIGGER dbo.RejectPasswordWrite;";
    private static readonly DateTime HistoricalTimestampUtc =
        new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

    [TestMethod]
    public void UpdatePasswordHash_SaveFails_PreservesPreviousHash()
    {
        AccountRepository repository = new AccountRepository(new UtcClockStub());
        long accountId = SeedAccount(SampleUsername, SampleEmail);
        using ReversiGameSystemEntities setupContext = CreateFreshContext();
        Account account = setupContext.Account
            .Single(candidate => candidate.accountId == accountId);
        account.passwordHash = InitialPasswordHash;
        setupContext.SaveChanges();
        setupContext.Database.ExecuteSqlCommand(RejectPasswordWriteCommand);
        try
        {
            Action updatePassword = () => repository.UpdatePasswordHash(
                accountId, UpdatedPasswordHash);

            Assert.Throws<DbUpdateException>(updatePassword);
            using ReversiGameSystemEntities verificationContext = CreateFreshContext();
            string actualHash = verificationContext.Account
                .Single(candidate => candidate.accountId == accountId).passwordHash;
            Assert.AreEqual(InitialPasswordHash, actualHash);
        }
        finally
        {
            setupContext.Database.ExecuteSqlCommand(RemovePasswordWriteTriggerCommand);
        }
    }

    [TestMethod]
    public void DeactivateAccount_FinishedMatch_PreservesMatchHistory()
    {
        long accountId = SeedAccount(SampleUsername, SampleEmail);
        long matchId = SeedFinishedMatchHistory(accountId);
        AccountRepository repository = new AccountRepository(new UtcClockStub());

        repository.DeactivateAccount(accountId);

        using ReversiGameSystemEntities context = CreateFreshContext();
        GameMatch actualMatch = context.GameMatch.Single(match => match.matchId == matchId);
        string actualAccountStatus = context.Account
            .Single(account => account.accountId == accountId).statusCode;
        object?[] expectedHistory = { DeactivatedStatusCode, HistoricalMatchCode,
            FinishedMatchStatusCode, true,
            HistoricalTimestampUtc, HistoricalTimestampUtc, HistoricalTimestampUtc };
        object?[] actualHistory = { actualAccountStatus, actualMatch.matchCode,
            actualMatch.statusCode,
            actualMatch.countsTowardStatistics, actualMatch.createdAtUtc,
            actualMatch.startedAtUtc, actualMatch.endedAtUtc };
        CollectionAssert.AreEqual(expectedHistory, actualHistory);
    }

    [TestMethod]
    public void DeactivateAccount_FinishedMatch_PreservesParticipantResult()
    {
        long accountId = SeedAccount(SampleUsername, SampleEmail);
        long matchId = SeedFinishedMatchHistory(accountId);
        AccountRepository repository = new AccountRepository(new UtcClockStub());

        repository.DeactivateAccount(accountId);

        using ReversiGameSystemEntities context = CreateFreshContext();
        MatchParticipant actualParticipant = context.MatchParticipant.Single(participant =>
            participant.matchId == matchId && participant.seatNumber == HistoricalSeatNumber);
        object?[] expectedResult =
            { DeactivatedStatusCode, accountId, SampleUsername, WinningResultCode,
                HistoricalPieceCount };
        string actualAccountStatus = context.Account
            .Single(account => account.accountId == accountId).statusCode;
        object?[] actualResult =
            { actualAccountStatus, actualParticipant.accountId,
                actualParticipant.displayNameSnapshot,
            actualParticipant.resultCode, actualParticipant.finalPieceCount };
        CollectionAssert.AreEqual(expectedResult, actualResult);
    }

    [TestMethod]
    public void DeactivateAccount_FinishedMatch_PreservesMoveHistory()
    {
        long accountId = SeedAccount(SampleUsername, SampleEmail);
        long matchId = SeedFinishedMatchHistory(accountId);
        AccountRepository repository = new AccountRepository(new UtcClockStub());

        repository.DeactivateAccount(accountId);

        using ReversiGameSystemEntities context = CreateFreshContext();
        GameMove actualMove = context.GameMove.Single(move => move.matchId == matchId
            && move.moveNumber == FirstHistoryEntryNumber);
        string actualAccountStatus = context.Account
            .Single(account => account.accountId == accountId).statusCode;
        object[] expectedMove = { DeactivatedStatusCode, HistoricalSeatNumber, HistoricalMoveRow,
            HistoricalMoveColumn, ManualMoveSourceCode, HistoricalTimestampUtc };
        object[] actualHistory = { actualAccountStatus, actualMove.seatNumber, actualMove.rowIndex,
            actualMove.columnIndex, actualMove.moveSourceCode, actualMove.playedAtUtc };
        CollectionAssert.AreEqual(expectedMove, actualHistory);
    }

    [TestMethod]
    public void DeactivateAccount_FinishedMatch_PreservesChatHistory()
    {
        long accountId = SeedAccount(SampleUsername, SampleEmail);
        long matchId = SeedFinishedMatchHistory(accountId);
        AccountRepository repository = new AccountRepository(new UtcClockStub());

        repository.DeactivateAccount(accountId);

        using ReversiGameSystemEntities context = CreateFreshContext();
        ChatMessage actualMessage = context.ChatMessage.Single(message => message.matchId == matchId
            && message.messageNumber == FirstHistoryEntryNumber);
        object[] expectedMessage =
            { DeactivatedStatusCode, HistoricalSeatNumber, HistoricalChatContent,
                HistoricalTimestampUtc };
        string actualAccountStatus = context.Account
            .Single(account => account.accountId == accountId).statusCode;
        object[] actualHistory = { actualAccountStatus, actualMessage.senderSeatNumber,
            actualMessage.content,
            actualMessage.sentAtUtc };
        CollectionAssert.AreEqual(expectedMessage, actualHistory);
    }

    private static long SeedFinishedMatchHistory(long accountId)
    {
        using ReversiGameSystemEntities context = CreateFreshContext();
        GameMatch match = new GameMatch
        {
            matchCode = HistoricalMatchCode,
            statusCode = FinishedMatchStatusCode,
            turnDurationSeconds = HistoricalTurnDurationSeconds,
            countsTowardStatistics = true,
            createdAtUtc = HistoricalTimestampUtc,
            startedAtUtc = HistoricalTimestampUtc,
            endedAtUtc = HistoricalTimestampUtc,
            endReasonCode = HistoricalEndReasonCode
        };
        context.GameMatch.Add(match);
        context.SaveChanges();
        context.MatchParticipant.Add(new MatchParticipant
        {
            matchId = match.matchId,
            seatNumber = HistoricalSeatNumber,
            accountId = accountId,
            participantTypeCode = RegisteredParticipantType,
            displayNameSnapshot = SampleUsername,
            pieceColorCode = HistoricalPieceColor,
            resultCode = WinningResultCode,
            finalPieceCount = HistoricalPieceCount,
            joinedAtUtc = HistoricalTimestampUtc,
            isCreator = true
        });
        context.SaveChanges();
        context.GameMove.Add(new GameMove
        {
            matchId = match.matchId,
            moveNumber = FirstHistoryEntryNumber,
            seatNumber = HistoricalSeatNumber,
            rowIndex = HistoricalMoveRow,
            columnIndex = HistoricalMoveColumn,
            moveSourceCode = ManualMoveSourceCode,
            playedAtUtc = HistoricalTimestampUtc
        });
        context.ChatMessage.Add(new ChatMessage
        {
            matchId = match.matchId,
            messageNumber = FirstHistoryEntryNumber,
            senderSeatNumber = HistoricalSeatNumber,
            content = HistoricalChatContent,
            sentAtUtc = HistoricalTimestampUtc
        });
        context.SaveChanges();
        return match.matchId;
    }
}
