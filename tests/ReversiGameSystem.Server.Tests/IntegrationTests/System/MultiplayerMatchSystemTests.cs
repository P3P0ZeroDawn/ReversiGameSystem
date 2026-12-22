using System.Linq;
using System.ServiceModel;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Contracts.Accounts;
using ReversiGameSystem.Server.Contracts.Callbacks;
using ReversiGameSystem.Server.Contracts.Chat;
using ReversiGameSystem.Server.Contracts.Leaderboards;
using ReversiGameSystem.Server.Contracts.Matches;
using ReversiGameSystem.Server.Contracts.Services;

namespace ReversiGameSystem.Server.Tests.IntegrationTests.SystemTests;

[TestClass]
[DoNotParallelize]
[TestCategory("Integration")]
[TestCategory("System")]
[TestCategory("Database")]
public sealed class MultiplayerMatchSystemTests
{
    private const string PlayerOneUsername = "e2eMatchOne";
    private const string PlayerOneEmail = "match1@example.com";
    private const string PlayerTwoUsername = "e2eMatchTwo";
    private const string PlayerTwoEmail = "match2@example.com";
    private const string SharedPassword = "StrongPassword1!";
    private const string ChatGreeting = "Good luck!";
    private const int CallbackWaitMilliseconds = 5000;

    private static SystemTestHost? s_host;

    [ClassInitialize]
    public static void ClassInitialize(TestContext context)
    {
        s_host = new SystemTestHost();
    }

    [ClassCleanup]
    public static void ClassCleanup()
    {
        s_host?.Dispose();
    }

    [TestInitialize]
    public void TestInitialize()
    {
        s_host?.ResetState();
    }

    [TestMethod]
    public void TwoPlayerMatch_LobbyChatGameplayForfeitAndLeaderboard_CompletesEndToEnd()
    {
        if (s_host == null)
        {
            Assert.Fail("SystemTestHost was not initialized.");
            return;
        }

        AuthenticatedSession playerOne = s_host.RegisterAndLogin(
            PlayerOneUsername,
            PlayerOneEmail,
            SharedPassword);
        AuthenticatedSession playerTwo = s_host.RegisterAndLogin(
            PlayerTwoUsername,
            PlayerTwoEmail,
            SharedPassword);

        RecordingLobbyCallback lobbyOneCallback = new RecordingLobbyCallback();
        RecordingLobbyCallback lobbyTwoCallback = new RecordingLobbyCallback();
        RecordingGameplayCallback gameplayOneCallback = new RecordingGameplayCallback();
        RecordingGameplayCallback gameplayTwoCallback = new RecordingGameplayCallback();
        RecordingChatCallback chatOneCallback = new RecordingChatCallback();
        RecordingChatCallback chatTwoCallback = new RecordingChatCallback();

        using SystemTestHost.ClientChannelScope<IMatchLobbyService> lobbyOne =
            s_host.OpenDuplexChannel<IMatchLobbyService, IMatchLobbyServiceCallback>(
                lobbyOneCallback);
        using SystemTestHost.ClientChannelScope<IMatchLobbyService> lobbyTwo =
            s_host.OpenDuplexChannel<IMatchLobbyService, IMatchLobbyServiceCallback>(
                lobbyTwoCallback);
        using SystemTestHost.ClientChannelScope<IMatchCatalogService> catalogTwo =
            s_host.OpenDuplexChannel<IMatchCatalogService, IMatchCatalogServiceCallback>(
                new RecordingCatalogCallback());
        using SystemTestHost.ClientChannelScope<IGameplayMatchService> gameplayOne =
            s_host.OpenDuplexChannel<IGameplayMatchService, IGameplayMatchServiceCallback>(
                gameplayOneCallback);
        using SystemTestHost.ClientChannelScope<IGameplayMatchService> gameplayTwo =
            s_host.OpenDuplexChannel<IGameplayMatchService, IGameplayMatchServiceCallback>(
                gameplayTwoCallback);
        using SystemTestHost.ClientChannelScope<IMatchChatService> chatOne =
            s_host.OpenDuplexChannel<IMatchChatService, IMatchChatServiceCallback>(
                chatOneCallback);
        using SystemTestHost.ClientChannelScope<IMatchChatService> chatTwo =
            s_host.OpenDuplexChannel<IMatchChatService, IMatchChatServiceCallback>(
                chatTwoCallback);
        using SystemTestHost.ClientChannelScope<ILeaderboardService> leaderboard =
            s_host.OpenChannel<ILeaderboardService>();

        LobbySnapshot createdLobby = lobbyOne.Channel.CreateMatch(
            playerOne.SessionToken,
            new MatchConfiguration
            {
                OpponentKind = OpponentKind.Human,
                TurnDurationSeconds = 30,
                CountsTowardStatistics = false
            });
        AvailableMatch[] availableMatches = catalogTwo.Channel.GetAvailableMatches(
            playerTwo.SessionToken);
        string matchCode = createdLobby.MatchCode ?? string.Empty;
        lobbyTwo.Channel.JoinMatch(playerTwo.SessionToken, matchCode);

        long matchId = createdLobby.MatchId;
        gameplayOne.Channel.OpenMatchChannel(playerOne.SessionToken, matchId);
        gameplayTwo.Channel.OpenMatchChannel(playerTwo.SessionToken, matchId);
        chatOne.Channel.OpenChatChannel(playerOne.SessionToken, matchId);
        chatTwo.Channel.OpenChatChannel(playerTwo.SessionToken, matchId);

        chatOne.Channel.SendChatMessage(playerOne.SessionToken, matchId, ChatGreeting);
        bool chatDelivered = SpinWait.SpinUntil(
            () => chatTwoCallback.LastMessage != null
                && chatTwoCallback.LastMessage.Content == ChatGreeting,
            CallbackWaitMilliseconds);

        MatchStateSnapshot afterMove = gameplayOne.Channel.PlacePiece(
            playerOne.SessionToken,
            new PiecePlacement
            {
                MatchId = matchId,
                Row = 2,
                Column = 3
            });
        bool moveDelivered = SpinWait.SpinUntil(
            () => gameplayTwoCallback.LastState != null
                && gameplayTwoCallback.LastState.MatchStateVersion == afterMove.MatchStateVersion,
            CallbackWaitMilliseconds);

        MatchConclusion conclusion = gameplayTwo.Channel.ForfeitMatch(
            playerTwo.SessionToken,
            matchId);
        LeaderboardEntry[] ranking = leaderboard.Channel.GetLeaderboard(10);

        int expectedAvailableCount = 1;
        long expectedMinVersion = 1L;
        int expectedWinnerSeat = 1;
        int expectedPlayerCount = 2;
        int expectedWinnerWins = 1;
        int expectedLoserWins = 0;
        LeaderboardEntry winnerEntry = ranking.Single(
            entry => entry.Account.AccountId == playerOne.Account.AccountId);
        LeaderboardEntry loserEntry = ranking.Single(
            entry => entry.Account.AccountId == playerTwo.Account.AccountId);

        Assert.HasCount(expectedAvailableCount, availableMatches);
        Assert.IsTrue(chatDelivered);
        Assert.IsTrue(moveDelivered);
        Assert.IsGreaterThanOrEqualTo(expectedMinVersion, afterMove.MatchStateVersion);
        Assert.AreEqual(expectedWinnerSeat, conclusion.WinnerSeatNumber);
        Assert.HasCount(expectedPlayerCount, ranking);
        Assert.AreEqual(expectedWinnerWins, winnerEntry.Wins);
        Assert.AreEqual(expectedLoserWins, loserEntry.Wins);
    }

    [CallbackBehavior(
        ConcurrencyMode = ConcurrencyMode.Multiple,
        UseSynchronizationContext = false)]
    private sealed class RecordingLobbyCallback : IMatchLobbyServiceCallback
    {
        public void OnMatchStarted(MatchStateSnapshot state)
        {
        }

        public void OnLobbyClosed(long matchId)
        {
        }
    }

    private sealed class RecordingCatalogCallback : IMatchCatalogServiceCallback
    {
        public void OnAvailableMatchesChanged()
        {
        }

        public void OnObservableMatchesChanged()
        {
        }
    }

    [CallbackBehavior(
        ConcurrencyMode = ConcurrencyMode.Multiple,
        UseSynchronizationContext = false)]
    private sealed class RecordingGameplayCallback : IGameplayMatchServiceCallback
    {
        private MatchStateSnapshot? _lastState;

        internal MatchStateSnapshot? LastState
        {
            get { return Volatile.Read(ref _lastState); }
        }

        public void OnMatchStateChanged(MatchStateSnapshot state)
        {
            Volatile.Write(ref _lastState, state);
        }

        public void OnParticipantConnectionChanged(long matchId, int seatNumber, bool isConnected)
        {
        }
    }

    [CallbackBehavior(
        ConcurrencyMode = ConcurrencyMode.Multiple,
        UseSynchronizationContext = false)]
    private sealed class RecordingChatCallback : IMatchChatServiceCallback
    {
        private MatchChatEntry? _lastMessage;

        internal MatchChatEntry? LastMessage
        {
            get { return Volatile.Read(ref _lastMessage); }
        }

        public void OnChatMessageReceived(MatchChatEntry message)
        {
            Volatile.Write(ref _lastMessage, message);
        }

        public void OnPlayerMuted(ChatMuteNotification mute)
        {
        }
    }
}
