using System;
using System.Collections.Generic;
using System.ServiceModel;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.Contracts.Callbacks;
using ReversiGameSystem.Server.Contracts.Faults;
using ReversiGameSystem.Server.Contracts.Matches;
using ReversiGameSystem.Server.ServiceApi;
using ReversiGameSystem.Server.Tests.TestDoubles;
using AppGameplayMatchService =
    ReversiGameSystem.Server.Application.Matches.GameplayMatchApplicationService;
using AppMatchService = ReversiGameSystem.Server.Application.Matches.MatchApplicationService;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application;

[TestClass]
[TestCategory("Unit")]
public sealed class MatchBoundaryTests
{
    private const string StorageFailureMessage = "private storage failure";
    private const string ValidToken = "valid";

    private MatchCallbackSubscriptions<IGameplayMatchServiceCallback>? _gameplaySubscriptions;
    private MatchCallbackSubscriptions<IMatchLobbyServiceCallback>? _lobbySubscriptions;

    [TestCleanup]
    public void DisposeCallbackSubscriptions()
    {
        _gameplaySubscriptions?.Dispose();
        _lobbySubscriptions?.Dispose();
    }

    [TestMethod]
    public void Gameplay_UnauthorizedParticipant_PreservesDeclaredRejection()
    {
        MatchRepositoryStub store = new MatchRepositoryStub();
        GameplayMatchService service = CreateGameplay(store);
        MatchFailure expectedReason = MatchFailure.Unauthorized;

        FaultException<MatchFault> failure = Assert.Throws<FaultException<MatchFault>>(
            () => service.GetMatchInformation(ValidToken, 7));

        Assert.AreEqual(expectedReason, failure.Detail.Reason);
    }

    [TestMethod]
    public void Gameplay_InitialState_PreservesMatchIdentifier()
    {
        MatchRepositoryStub store = new MatchRepositoryStub { AllowRead = true };
        GameplayMatchService service = CreateGameplay(store);
        long expectedMatchId = 7L;

        MatchStateSnapshot matchState = service.GetMatchState(ValidToken, 7);
        long actualMatchId = matchState.MatchId;

        Assert.AreEqual(expectedMatchId, actualMatchId);
    }

    [TestMethod]
    public void Gameplay_InitialState_StartsAtVersionZero()
    {
        MatchRepositoryStub store = new MatchRepositoryStub { AllowRead = true };
        GameplayMatchService service = CreateGameplay(store);
        long expectedVersion = 0L;

        MatchStateSnapshot matchState = service.GetMatchState(ValidToken, 7);
        long actualVersion = matchState.MatchStateVersion;

        Assert.AreEqual(expectedVersion, actualVersion);
    }

    [TestMethod]
    public void Gameplay_InitialState_CreatesCompleteBoard()
    {
        MatchRepositoryStub store = new MatchRepositoryStub { AllowRead = true };
        GameplayMatchService service = CreateGameplay(store);
        int expectedCellCount = 64;

        MatchStateSnapshot matchState = service.GetMatchState(ValidToken, 7);
        int actualCellCount = matchState.Board.Length;

        Assert.AreEqual(expectedCellCount, actualCellCount);
    }

    [TestMethod]
    public void Gameplay_InitialState_StartsWithCreatorTurn()
    {
        MatchRepositoryStub store = new MatchRepositoryStub { AllowRead = true };
        GameplayMatchService service = CreateGameplay(store);
        int? expectedTurnSeat = 1;

        MatchStateSnapshot matchState = service.GetMatchState(ValidToken, 7);
        int? actualTurnSeat = matchState.CurrentTurnSeatNumber;

        Assert.AreEqual(expectedTurnSeat, actualTurnSeat);
    }

    [TestMethod]
    [DataRow(3, 3, BoardCellState.White)]
    [DataRow(3, 4, BoardCellState.Black)]
    [DataRow(4, 3, BoardCellState.Black)]
    [DataRow(4, 4, BoardCellState.White)]
    public void Gameplay_InitialState_PlacesCenterPieces(int row, int column,
        BoardCellState expectedColor)
    {
        const int BoardWidth = 8;
        MatchRepositoryStub store = new MatchRepositoryStub { AllowRead = true };
        GameplayMatchService service = CreateGameplay(store);

        MatchStateSnapshot matchState = service.GetMatchState(ValidToken, 7);
        BoardCellState actualColor = matchState.Board[row * BoardWidth + column];

        Assert.AreEqual(expectedColor, actualColor);
    }

    [TestMethod]
    [DataRow(BoardCellState.Black)]
    [DataRow(BoardCellState.White)]
    public void Gameplay_InitialState_StartsWithTwoPiecesPerPlayer(BoardCellState color)
    {
        MatchRepositoryStub store = new MatchRepositoryStub { AllowRead = true };
        GameplayMatchService service = CreateGameplay(store);
        int expectedPieceCount = 2;

        MatchStateSnapshot matchState = service.GetMatchState(ValidToken, 7);
        int actualPieceCount = color == BoardCellState.Black
            ? matchState.BlackPieceCount : matchState.WhitePieceCount;

        Assert.AreEqual(expectedPieceCount, actualPieceCount);
    }

    [TestMethod]
    public void Gameplay_StoreFailure_PropagatesToGlobalHandler()
    {
        MatchRepositoryStub store = new MatchRepositoryStub { FailStorage = true };
        GameplayMatchService service = CreateGameplay(store);

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => service.PlacePiece(ValidToken, new PiecePlacement { MatchId = 7 }));

        Assert.Contains(StorageFailureMessage, failure.Message,
            "The service must preserve the technical failure for ServiceErrorBehavior.");
    }

    [TestMethod]
    public void Lobby_StoreFailure_PropagatesToGlobalHandler()
    {
        MatchRepositoryStub store = new MatchRepositoryStub();
        AppMatchService handler = new AppMatchService(
            CreateValidSessionStore(),
            store,
            new BoundaryClockStub(),
            NullLogger<AppMatchService>.Instance);
        MatchLobbyService service = CreateLobby(handler);

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => service.CreateMatch(
                ValidToken,
                new MatchConfiguration
                {
                    OpponentKind = OpponentKind.Human,
                    TurnDurationSeconds = 30
                }));

        Assert.Contains(StorageFailureMessage, failure.Message,
            "The service must preserve the technical failure for ServiceErrorBehavior.");
    }

    [TestMethod]
    public void InviteToMatch_GuestSession_ReturnsMatchFaultUnauthorized()
    {
        MatchRepositoryStub store = new MatchRepositoryStub();
        BoundaryClockStub clock = new BoundaryClockStub();
        SessionStore sessions = new SessionStore(clock, NullLogger<SessionStore>.Instance);
        GuestSession guest = new GuestSession(
            "guest-token",
            "Guest-GuestBoundary",
            sessions.CalculateExpirationUtc());
        sessions.TryReserveGuest(guest);
        AppMatchService handler = new AppMatchService(
            sessions,
            store,
            clock,
            new BoundaryEmailSenderStub(),
            NullLogger<AppMatchService>.Instance);
        MatchLobbyService service = CreateLobby(handler);
        MatchFailure expectedReason = MatchFailure.Unauthorized;

        FaultException<MatchFault> failure = Assert.Throws<FaultException<MatchFault>>(
            () => service.InviteToMatch(
                guest.SessionToken,
                10,
                new MatchConfiguration { TurnDurationSeconds = 40 }));

        Assert.AreEqual(expectedReason, failure.Detail.Reason);
    }

    [TestMethod]
    public void InviteToMatch_SelfInvitation_ReturnsMatchFaultUnauthorized()
    {
        MatchRepositoryStub store = new MatchRepositoryStub();
        SessionStore sessions = CreateValidSessionStore();
        AppMatchService handler = new AppMatchService(
            sessions,
            store,
            new BoundaryClockStub(),
            new BoundaryEmailSenderStub(),
            NullLogger<AppMatchService>.Instance);
        MatchLobbyService service = CreateLobby(handler);
        MatchFailure expectedReason = MatchFailure.Unauthorized;

        FaultException<MatchFault> failure = Assert.Throws<FaultException<MatchFault>>(
            () => service.InviteToMatch(
                ValidToken,
                1,
                new MatchConfiguration { TurnDurationSeconds = 40 }));

        Assert.AreEqual(expectedReason, failure.Detail.Reason);
    }

    [TestMethod]
    public void InviteToMatch_InvalidFriendId_ReturnsFriendshipFaultInvalidAccountId()
    {
        MatchRepositoryStub store = new MatchRepositoryStub();
        SessionStore sessions = CreateValidSessionStore();
        AppMatchService handler = new AppMatchService(
            sessions,
            store,
            new BoundaryClockStub(),
            new BoundaryEmailSenderStub(),
            NullLogger<AppMatchService>.Instance);
        MatchLobbyService service = CreateLobby(handler);
        FriendshipFailure expectedReason = FriendshipFailure.InvalidAccountId;

        FaultException<FriendshipFault> failure = Assert.Throws<FaultException<FriendshipFault>>(
            () => service.InviteToMatch(
                ValidToken,
                0,
                new MatchConfiguration { TurnDurationSeconds = 40 }));

        Assert.AreEqual(expectedReason, failure.Detail.Reason);
    }

    [TestMethod]
    public void InviteToMatch_AccountUnavailable_ReturnsFriendshipFaultAccountUnavailable()
    {
        MatchRepositoryStub store = new MatchRepositoryStub();
        SessionStore sessions = CreateValidSessionStore();
        AppMatchService handler = new AppMatchService(
            sessions,
            store,
            new BoundaryClockStub(),
            new BoundaryEmailSenderStub(),
            NullLogger<AppMatchService>.Instance);
        MatchLobbyService service = CreateLobby(handler);
        FriendshipFailure expectedReason = FriendshipFailure.AccountUnavailable;

        FaultException<FriendshipFault> failure = Assert.Throws<FaultException<FriendshipFault>>(
            () => service.InviteToMatch(
                ValidToken,
                2,
                new MatchConfiguration { TurnDurationSeconds = 40 }));

        Assert.AreEqual(expectedReason, failure.Detail.Reason);
    }

    [TestMethod]
    public void InviteToMatch_FriendshipNotFound_ReturnsFriendshipFaultFriendshipNotFound()
    {
        MatchRepositoryStub store = new MatchRepositoryStub();
        SessionStore sessions = CreateValidSessionStore();
        AppMatchService handler = new AppMatchService(
            sessions,
            store,
            new BoundaryClockStub(),
            new BoundaryEmailSenderStub(),
            NullLogger<AppMatchService>.Instance);
        MatchLobbyService service = CreateLobby(handler);
        FriendshipFailure expectedReason = FriendshipFailure.FriendshipNotFound;

        FaultException<FriendshipFault> failure = Assert.Throws<FaultException<FriendshipFault>>(
            () => service.InviteToMatch(
                ValidToken,
                3,
                new MatchConfiguration { TurnDurationSeconds = 40 }));

        Assert.AreEqual(expectedReason, failure.Detail.Reason);
    }

    [TestMethod]
    public void InviteToMatch_StoreFailure_PropagatesToGlobalHandler()
    {
        MatchRepositoryStub store = new MatchRepositoryStub();
        SessionStore sessions = CreateValidSessionStore();
        AppMatchService handler = new AppMatchService(
            sessions,
            store,
            new BoundaryClockStub(),
            new BoundaryEmailSenderStub(),
            NullLogger<AppMatchService>.Instance);
        MatchLobbyService service = CreateLobby(handler);

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => service.InviteToMatch(
                ValidToken,
                999,
                new MatchConfiguration { TurnDurationSeconds = 40 }));

        Assert.Contains(StorageFailureMessage, failure.Message,
            "The service must preserve the technical failure for ServiceErrorBehavior.");
    }

    private GameplayMatchService CreateGameplay(MatchRepositoryStub store)
    {
        BoundaryClockStub clock = new BoundaryClockStub();
        SessionStore sessions = CreateValidSessionStore();
        AppGameplayMatchService applicationService =
            new AppGameplayMatchService(
                sessions,
                store,
                clock,
                NullLogger<AppGameplayMatchService>.Instance);
        _gameplaySubscriptions = new MatchCallbackSubscriptions<IGameplayMatchServiceCallback>(
            (_, _) => true,
            NullLogger.Instance);
        return new GameplayMatchService(
            applicationService,
            new GameplayMatchPresence(
                clock,
                applicationService,
                NullLogger<GameplayMatchPresence>.Instance),
            _gameplaySubscriptions,
            NullLogger<GameplayMatchService>.Instance);
    }

    private MatchLobbyService CreateLobby(AppMatchService handler)
    {
        _lobbySubscriptions = new MatchCallbackSubscriptions<IMatchLobbyServiceCallback>(
            (_, _) => true,
            NullLogger.Instance);
        return new MatchLobbyService(handler, _lobbySubscriptions);
    }

    private static SessionStore CreateValidSessionStore()
    {
        SessionStore sessions = new SessionStore(
            new BoundaryClockStub(),
            NullLogger<SessionStore>.Instance);
        sessions.TryAddAuthenticated(new AuthenticatedSession(
            ValidToken,
            1,
            "BoundaryPlayer",
            "test@example.invalid",
            "en-US",
            DateTime.UtcNow.AddDays(1)));
        return sessions;
    }

    private sealed class BoundaryEmailSenderStub : ITemplatedEmailSender
    {
        public IEmailDelivery ReserveTemplatedEmail(
            string recipientAddress,
            string templateName,
            IReadOnlyDictionary<string, string> templateValues,
            DateTime? expiresAtUtc = null,
            bool isDeliveryStatusTracked = true)
        {
            return new EmailDeliveryStub(
                () => SendTemplatedEmail(recipientAddress, templateName, templateValues));
        }

        public void SendTemplatedEmail(
            string recipientAddress,
            string templateName,
            IReadOnlyDictionary<string, string> templateValues)
        {
        }
    }

    private sealed class BoundaryClockStub : IUtcClock
    {
        public DateTime UtcNow
        {
            get { return new DateTime(2026, 10, 30, 12, 0, 0, DateTimeKind.Utc); }
        }
    }

    private sealed class MatchRepositoryStub : IMatchRepository, IGameplayRepository
    {
        internal bool AllowRead { get; set; }

        internal bool FailStorage { get; set; }

        public MatchResult<Match> StartSystemMatch(MatchPlayer player, long matchId, DateTime now)
        {
            throw new NotSupportedException();
        }

        public MatchStatus EvaluateLobbyAccess(long accountId)
        {
            if (AllowRead)
            {
                return MatchStatus.Success;
            }

            throw new InvalidOperationException(StorageFailureMessage);
        }

        public MatchResult<Match> CreateMatch(
            MatchPlayer player,
            MatchSettings settings,
            DateTime now)
        {
            throw new InvalidOperationException(StorageFailureMessage);
        }

        public MatchResult<Match[]> GetObservableMatches(long accountId)
        {
            throw new InvalidOperationException(StorageFailureMessage);
        }

        public MatchResult<Match[]> GetAvailableMatches(MatchPlayer player)
        {
            throw new InvalidOperationException(StorageFailureMessage);
        }

        public MatchResult<Match> JoinMatch(MatchPlayer player, string code, DateTime now)
        {
            throw new NotSupportedException();
        }

        public MatchResult<Match> ChangeTurnDuration(MatchPlayer player, long matchId, int seconds)
        {
            throw new NotSupportedException();
        }

        public MatchStatus CancelMatch(MatchPlayer player, long matchId)
        {
            throw new NotSupportedException();
        }

        public MatchResult<Match> LoadParticipantMatch(MatchPlayer player, long matchId)
        {
            if (FailStorage)
            {
                throw new InvalidOperationException(StorageFailureMessage);
            }

            if (!AllowRead)
            {
                return new MatchResult<Match>(MatchStatus.Unauthorized);
            }

            Match match = new Match
            {
                Id = matchId,
                State = "InProgress",
                TurnDurationSeconds = 40,
                StartedAtUtc = new BoundaryClockStub().UtcNow,
                Participants = new[] { new MatchParticipant { AccountId = 1, SeatNumber = 1 } }
            };
            return new MatchResult<Match>(match);
        }

        public MatchResult<MatchInvitationPreparation> PreparePrivateInvitation(
            AuthenticatedSession player,
            long friendAccountId,
            MatchSettings settings,
            DateTime now)
        {
            if (friendAccountId == 999)
            {
                throw new InvalidOperationException(StorageFailureMessage);
            }

            if (friendAccountId == 2 || friendAccountId == 4)
            {
                return new MatchResult<MatchInvitationPreparation>(
                    MatchStatus.FriendAccountUnavailable);
            }

            if (friendAccountId == 3)
            {
                return new MatchResult<MatchInvitationPreparation>(
                    MatchStatus.FriendshipNotFound);
            }

            if (friendAccountId == 5)
            {
                return new MatchResult<MatchInvitationPreparation>(MatchStatus.InactiveAccount);
            }

            Match match = new Match
            {
                Id = 77,
                Code = "REV123",
                State = "Waiting",
                TurnDurationSeconds = settings.TurnDurationSeconds,
                IsPrivate = true,
                Participants = new[]
                {
                    new MatchParticipant
                    {
                        AccountId = player.AccountId,
                        SeatNumber = 1,
                        DisplayName = player.Username
                    }
                }
            };
            MatchInvitationPreparation preparation = new MatchInvitationPreparation(
                match,
                "friend@example.com");
            return new MatchResult<MatchInvitationPreparation>(preparation);
        }

        public MatchResult<Match> MarkInvitationDelivered(
            long accountId,
            long matchId,
            DateTime now)
        {
            Match match = new Match
            {
                Id = matchId,
                Code = "REV123",
                State = "Waiting",
                TurnDurationSeconds = 40,
                IsPrivate = true,
                Participants = new[]
                {
                    new MatchParticipant
                    {
                        AccountId = accountId,
                        SeatNumber = 1,
                        DisplayName = "BoundaryPlayer"
                    }
                }
            };
            return new MatchResult<Match>(match);
        }


        public MatchResult<Match> LoadMatch(long matchId)
        {
            if (FailStorage)
            {
                throw new InvalidOperationException(StorageFailureMessage);
            }

            if (!AllowRead)
            {
                return new MatchResult<Match>(MatchStatus.Unauthorized);
            }

            Match match = new Match
            {
                Id = matchId,
                State = "InProgress",
                TurnDurationSeconds = 40,
                StartedAtUtc = new BoundaryClockStub().UtcNow,
                Participants = new[] { new MatchParticipant { AccountId = 1, SeatNumber = 1 } }
            };
            return new MatchResult<Match>(match);
        }

        public bool SynchronizeMatch(Match match)
        {
            return true;
        }

        public MatchResult<Match[]> LoadMatchHistory(long accountId)
        {
            throw new NotSupportedException();
        }

        public MatchResult<Match> LoadMatchForObservation(long accountId, long matchId)
        {
            return LoadMatch(matchId);
        }
    }
}
