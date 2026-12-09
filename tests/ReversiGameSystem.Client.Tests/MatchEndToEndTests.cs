using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.ServiceModel;
using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Features.Gameplay;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Preferences;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class MatchEndToEndTests
{
    private const int TurnDurationSeconds = 40;
    private const string UnsentMessage = "This message must remain available for retry";
    private const string PreviouslyConfirmedMessage = "Confirmed message";
    private static readonly TimeSpan CallbackTimeout = TimeSpan.FromSeconds(10);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task SendChatMessage_WriteFails_PreservesDraft()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();
        GameViewModel model = new GameViewModel(clients.FirstGameplay,
            clients.FirstChat, matchId, false, new SynchronizationContext());
        try
        {
            model.ActivateMatch().GetAwaiter().GetResult();
            model.MessageText = UnsentMessage;
            clients.Host.RejectChatSubmissions = true;

            await Assert.ThrowsExactlyAsync<FaultException<Proxy.ServiceFault>>(
                () => model.SendChatMessage());

            Assert.AreEqual(UnsentMessage, model.MessageText);
        }
        finally
        {
            model.DeactivateMatch().GetAwaiter().GetResult();
        }
    }

    [TestMethod]
    public async Task SendChatMessage_WriteFails_PreservesConfirmedHistory()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();
        GameViewModel model = new GameViewModel(clients.FirstGameplay,
            clients.FirstChat, matchId, false, new SynchronizationContext());
        try
        {
            model.ActivateMatch().GetAwaiter().GetResult();
            RequireSuccess(clients.FirstChat.SendChatMessage(
                matchId, PreviouslyConfirmedMessage, TestContext.CancellationToken)
                .GetAwaiter().GetResult());
            string[] expectedMessages = model.MessageHistory.Select(message => message.Content)
                .ToArray();
            model.MessageText = UnsentMessage;
            clients.Host.RejectChatSubmissions = true;

            await Assert.ThrowsExactlyAsync<FaultException<Proxy.ServiceFault>>(
                () => model.SendChatMessage());
            string[] actualMessages = model.MessageHistory.Select(message => message.Content)
                .ToArray();

            Assert.AreSequenceEqual(expectedMessages, actualMessages);
        }
        finally
        {
            model.DeactivateMatch().GetAwaiter().GetResult();
        }
    }

    [TestMethod]
    public void ChangeLanguage_ConfirmedWrite_PersistsSelectedLocale()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        using Proxy.PlayerPreferencesServiceClient reader = clients.CreatePreferencesProxy();
        PlayerPreferencesClient preferences = new PlayerPreferencesClient(
            NullLogger<PlayerPreferencesClient>.Instance, clients.CreatePreferencesProxy);

        RequireSuccess(preferences.ChangeLanguage(clients.FirstToken, "en-US")
            .GetAwaiter().GetResult());
        Proxy.PlayerPreferences actual = reader.GetPlayerPreferences(clients.FirstToken);

        Assert.AreEqual("en-US", actual.PreferredLocaleCode);
    }

    [TestMethod]
    public void ChangeLanguage_ConfirmedWrite_PreservesOtherPreferences()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        using Proxy.PlayerPreferencesServiceClient reader = clients.CreatePreferencesProxy();
        Proxy.PlayerPreferences before = reader.GetPlayerPreferences(clients.FirstToken);
        PlayerPreferencesClient preferences = new PlayerPreferencesClient(
            NullLogger<PlayerPreferencesClient>.Instance, clients.CreatePreferencesProxy);

        RequireSuccess(preferences.ChangeLanguage(clients.FirstToken, "en-US")
            .GetAwaiter().GetResult());
        Proxy.PlayerPreferences after = reader.GetPlayerPreferences(clients.FirstToken);

        Assert.AreEqual((before.PieceStyleCode, before.TimeZoneId, before.UseCustomBoardBackground),
            (after.PieceStyleCode, after.TimeZoneId, after.UseCustomBoardBackground));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void LoadAvailableMatches_WaitingMatch_OnlyOtherPlayerCanJoin(bool creator)
    {
        using MatchClientsScope clients = new MatchClientsScope();
        LobbySnapshot waiting = clients.CreateMatch();
        string token = creator ? clients.FirstToken : clients.SecondToken;
        using MatchCatalogClient catalog = new MatchCatalogClient(token,
            clients.Host.MatchCatalogEndpoint.Uri.AbsoluteUri,
            NullLogger<MatchCatalogClient>.Instance);

        RequireSuccess(catalog.LoadAvailableMatches(
            TestContext.CancellationToken).GetAwaiter().GetResult());
        bool actualVisible = catalog.ReadAvailableMatches().Any(
            match => match.MatchCode == waiting.MatchCode
                && match.CreatorDisplayName == "ReviewAlpha");

        Assert.AreEqual(!creator, actualVisible);
    }

    [TestMethod]
    public void JoinMatch_AvailableCode_ReturnsCreatedMatch()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        LobbySnapshot waiting = clients.CreateMatch();

        RequireSuccess(clients.SecondLobby.JoinMatch(
            waiting.MatchCode, TestContext.CancellationToken).GetAwaiter().GetResult());

        Assert.AreEqual(waiting.MatchId, clients.SecondLobby.ReadCurrentLobby().MatchId);
    }

    [TestMethod]
    public void JoinMatch_SecondPlayerJoins_PublishesOneStartCallback()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        LobbySnapshot waiting = clients.CreateMatch();
        int started = 0;
        clients.FirstLobby.MatchStarted += _ => Interlocked.Increment(ref started);

        RequireSuccess(clients.SecondLobby.JoinMatch(
            waiting.MatchCode, TestContext.CancellationToken).GetAwaiter().GetResult());
        bool received = SpinWait.SpinUntil(() => Volatile.Read(ref started) > 0, CallbackTimeout);

        Assert.AreEqual((true, 1), (received, Volatile.Read(ref started)));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void LoadMatchState_StartedMatch_ReturnsInitialBoard(bool creator)
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();
        GameplayClient gameplay = creator ? clients.FirstGameplay : clients.SecondGameplay;

        RequireSuccess(gameplay.LoadMatchState(
            matchId, TestContext.CancellationToken).GetAwaiter().GetResult());
        MatchStateSnapshot state = gameplay.ReadMatchState(matchId);

        Assert.AreEqual(ConfirmedMatchState.InProgress, state.State);
        Assert.HasCount(64, state.Board);
        Assert.AreEqual(2, state.BlackPieceCount);
        Assert.AreEqual(2, state.WhitePieceCount);
        Assert.AreEqual(1, state.CurrentTurnSeatNumber);
        Assert.AreEqual(ConfirmedBoardCell.White, state.Board[27]);
        Assert.AreEqual(ConfirmedBoardCell.Black, state.Board[28]);
        Assert.AreEqual(ConfirmedBoardCell.Black, state.Board[35]);
        Assert.AreEqual(ConfirmedBoardCell.White, state.Board[36]);
        Assert.AreEqual(60, state.Board.Count(cell => cell == ConfirmedBoardCell.Empty));
    }

    [TestMethod]
    [DataRow(true, 1)]
    [DataRow(false, 2)]
    public void LoadMatchInformation_Participant_ReturnsAssignedSeat(bool creator, int seat)
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();
        GameplayClient gameplay = creator ? clients.FirstGameplay : clients.SecondGameplay;

        RequireSuccess(gameplay.LoadMatchInformation(
            matchId, TestContext.CancellationToken).GetAwaiter().GetResult());

        Assert.AreEqual(seat, gameplay.ReadMatchInformation(matchId).AssignedSeatNumber);
    }

    [TestMethod]
    [DataRow(1, "ReviewAlpha")]
    [DataRow(2, "ReviewBeta")]
    public void LoadMatchInformation_StartedMatch_ReturnsParticipantName(int seat, string name)
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();

        RequireSuccess(clients.FirstGameplay.LoadMatchInformation(
            matchId, TestContext.CancellationToken)
            .GetAwaiter().GetResult());
        MatchInformation information = clients.FirstGameplay.ReadMatchInformation(matchId);

        Assert.AreEqual(name, information.Participants.Single(
            player => player.SeatNumber == seat).DisplayName);
    }

    [TestMethod]
    public void LoadMatchInformation_StartedMatch_ReturnsConfiguredDuration()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();

        RequireSuccess(clients.FirstGameplay.LoadMatchInformation(
            matchId, TestContext.CancellationToken)
            .GetAwaiter().GetResult());

        Assert.AreEqual(TurnDurationSeconds,
            clients.FirstGameplay.ReadMatchInformation(matchId).TurnDurationSeconds);
    }

    [TestMethod]
    public void OpenMatchChannels_TwoParticipants_PublishesBothConnectedSeats()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();
        clients.OpenGameplayChannels(matchId);

        bool bothConnected = SpinWait.SpinUntil(
            () => clients.FirstGameplay.ReadParticipantConnection(matchId, 1)
                == ParticipantConnectionState.Connected
                && clients.FirstGameplay.ReadParticipantConnection(matchId, 2)
                == ParticipantConnectionState.Connected, CallbackTimeout);

        Assert.IsTrue(bothConnected);
    }

    [TestMethod]
    public void LoadChatHistory_NewMatch_ReturnsEmptyHistory()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();
        clients.OpenChatChannels(matchId);

        RequireSuccess(clients.FirstChat.LoadChatHistory(
            matchId, TestContext.CancellationToken).GetAwaiter().GetResult());

        Assert.IsEmpty(clients.FirstChat.ReadMessages(matchId));
    }

    [TestMethod]
    [DataRow(true, "  Hello from alpha  ", "Hello from alpha", 1)]
    [DataRow(false, "Hello from beta", "Hello from beta", 2)]
    public void SendChatMessage_Participant_PublishesNormalizedMessage(
        bool creator, string content, string expectedContent, int expectedSeat)
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();
        clients.OpenChatChannels(matchId);
        MatchChatClient sender = creator ? clients.FirstChat : clients.SecondChat;
        MatchChatClient receiver = creator ? clients.SecondChat : clients.FirstChat;

        RequireSuccess(sender.SendChatMessage(
            matchId, content, TestContext.CancellationToken).GetAwaiter().GetResult());
        RequireCallback(() => receiver.ReadMessages(matchId).Length == 1);
        ChatMessage actual = receiver.ReadMessages(matchId)[0];

        Assert.AreEqual((expectedContent, expectedSeat), (actual.Content, actual.SenderSeatNumber));
    }

    [TestMethod]
    public void LoadChatHistory_MessageAlreadyReceived_DoesNotDuplicateCallback()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();
        clients.OpenChatChannels(matchId);
        RequireSuccess(clients.FirstChat.SendChatMessage(
            matchId, "Hello from alpha", TestContext.CancellationToken)
            .GetAwaiter().GetResult());
        RequireCallback(() => clients.SecondChat.ReadMessages(matchId).Length == 1);

        RequireSuccess(clients.FirstChat.LoadChatHistory(
            matchId, TestContext.CancellationToken).GetAwaiter().GetResult());
        RequireSuccess(clients.SecondChat.LoadChatHistory(
            matchId, TestContext.CancellationToken).GetAwaiter().GetResult());

        Assert.AreEqual((1, 1), (clients.FirstChat.ReadMessages(matchId).Length,
            clients.SecondChat.ReadMessages(matchId).Length));
    }

    [TestMethod]
    public void LoadChatHistory_BothParticipantsSend_PreservesOrderedMessages()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();
        clients.OpenChatChannels(matchId);
        RequireSuccess(clients.FirstChat.SendChatMessage(
            matchId, "Hello from alpha", TestContext.CancellationToken)
            .GetAwaiter().GetResult());
        RequireCallback(() => clients.SecondChat.ReadMessages(matchId).Length == 1);
        (string, int)[] expectedMessages =
        {
            ("Hello from alpha", 1),
            ("Hello from beta", 2)
        };

        RequireSuccess(clients.SecondChat.SendChatMessage(
            matchId, "Hello from beta", TestContext.CancellationToken)
            .GetAwaiter().GetResult());
        RequireCallback(() => clients.FirstChat.ReadMessages(matchId).Length == 2);
        RequireSuccess(clients.FirstChat.LoadChatHistory(
            matchId, TestContext.CancellationToken).GetAwaiter().GetResult());
        (string, int)[] actualMessages = clients.FirstChat.ReadMessages(matchId)
            .Select(message => (message.Content, message.SenderSeatNumber)).ToArray();

        Assert.AreSequenceEqual(expectedMessages, actualMessages);
    }

    [TestMethod]
    public void SendChatMessage_ProhibitedContent_ReturnsMessageBlocked()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();
        clients.OpenChatChannels(matchId);

        ChatStatus status = clients.FirstChat.SendChatMessage(
            matchId, "blockedword", TestContext.CancellationToken)
            .GetAwaiter().GetResult();

        Assert.AreEqual(ChatStatus.MessageBlocked, status);
    }

    [TestMethod]
    public void SendChatMessage_ProhibitedContent_DoesNotEnterConfirmedHistory()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();
        clients.OpenChatChannels(matchId);
        RequireSuccess(clients.SecondChat.SendChatMessage(
            matchId, "Hello from beta", TestContext.CancellationToken)
            .GetAwaiter().GetResult());

        ChatStatus status = clients.FirstChat.SendChatMessage(
            matchId, "blockedword", TestContext.CancellationToken)
            .GetAwaiter().GetResult();
        if (status != ChatStatus.MessageBlocked)
        {
            throw new InvalidOperationException("The moderation rejection was not received.");
        }
        RequireSuccess(clients.FirstChat.LoadChatHistory(
            matchId, TestContext.CancellationToken).GetAwaiter().GetResult());

        Assert.AreEqual("Hello from beta",
            clients.FirstChat.ReadMessages(matchId).Single().Content);
    }

    [TestMethod]
    public void CloseSession_ConnectedParticipant_PublishesDisconnectedPresence()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();
        clients.OpenGameplayChannels(matchId);
        RequireCallback(() => clients.FirstGameplay.ReadParticipantConnection(matchId, 2)
            == ParticipantConnectionState.Connected);

        clients.Sessions.CloseSession(clients.SecondToken).GetAwaiter().GetResult();
        bool disconnected = SpinWait.SpinUntil(
            () => clients.FirstGameplay.ReadParticipantConnection(matchId, 2)
                == ParticipantConnectionState.Disconnected, CallbackTimeout);

        Assert.IsTrue(disconnected);
    }

    [TestMethod]
    public void CloseSession_ConnectedParticipant_DoesNotEndMatchImmediately()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();
        clients.OpenGameplayChannels(matchId);

        clients.Sessions.CloseSession(clients.SecondToken).GetAwaiter().GetResult();
        RequireCallback(() => clients.FirstGameplay.ReadParticipantConnection(matchId, 2)
            == ParticipantConnectionState.Disconnected);
        RequireSuccess(clients.FirstGameplay.LoadMatchState(
            matchId, TestContext.CancellationToken).GetAwaiter().GetResult());

        Assert.AreEqual(ConfirmedMatchState.InProgress,
            clients.FirstGameplay.ReadMatchState(matchId).State);
    }

    [TestMethod]
    public void LoadMatchInformation_RegisteredOutsider_ReturnsUnauthorized()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        LobbySnapshot waiting = clients.CreateMatch();

        MatchStatus status = clients.SecondGameplay.LoadMatchInformation(
            waiting.MatchId, TestContext.CancellationToken)
            .GetAwaiter().GetResult();

        Assert.AreEqual(MatchStatus.Unauthorized, status);
    }

    [TestMethod]
    public void JoinMatch_CancelledCode_ReturnsMatchCodeUnavailable()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        LobbySnapshot waiting = clients.CreateMatch();
        RequireSuccess(clients.FirstLobby.CancelMatch(
            waiting.MatchId, TestContext.CancellationToken).GetAwaiter().GetResult());

        MatchStatus status = clients.SecondLobby.JoinMatch(
            waiting.MatchCode, TestContext.CancellationToken)
            .GetAwaiter().GetResult();

        Assert.AreEqual(MatchStatus.MatchCodeUnavailable, status);
    }

    [TestMethod]
    public void LoadMatchInformation_GuestOutsider_ReturnsInvalidSession()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();
        string guestToken = clients.OpenGuest();
        using GameplayClient outsider = new GameplayClient(guestToken,
            clients.Host.GameplayMatchEndpoint.Uri.AbsoluteUri,
            NullLogger<GameplayClient>.Instance);

        MatchStatus status = outsider.LoadMatchInformation(
            matchId, TestContext.CancellationToken).GetAwaiter().GetResult();

        Assert.AreEqual(MatchStatus.InvalidSession, status);
    }

    [TestMethod]
    public void OpenChatChannel_GuestOutsider_ReturnsInvalidSession()
    {
        using MatchClientsScope clients = new MatchClientsScope();
        long matchId = clients.StartMatch();
        string guestToken = clients.OpenGuest();
        using MatchChatClient outsider = new MatchChatClient(guestToken,
            clients.Host.MatchChatEndpoint.Uri.AbsoluteUri,
            NullLogger<MatchChatClient>.Instance);

        ChatStatus status = outsider.OpenChatChannel(
            matchId, TestContext.CancellationToken).GetAwaiter().GetResult();

        Assert.AreEqual(ChatStatus.InvalidSession, status);
    }

    private static void RequireSuccess(MatchStatus status)
    {
        if (status != MatchStatus.Success)
        {
            throw new InvalidOperationException("The match test preparation failed: " + status);
        }
    }

    private static void RequireSuccess(ChatStatus status)
    {
        if (status != ChatStatus.Success)
        {
            throw new InvalidOperationException("The chat test preparation failed: " + status);
        }
    }

    private static void RequireSuccess(PreferencesStatus status)
    {
        if (status != PreferencesStatus.Success)
        {
            throw new InvalidOperationException(
                "The preferences test preparation failed: " + status);
        }
    }

    private static void RequireCallback(Func<bool> received)
    {
        if (!SpinWait.SpinUntil(received, CallbackTimeout))
        {
            throw new TimeoutException("The expected test callback was not received.");
        }
    }

    private sealed class MatchClientsScope : IDisposable
    {
        private readonly List<string> _sessionTokens = new List<string>();

        internal MatchClientsScope()
        {
            Host = new InMemoryClientWcfHost();
            Sessions = new SessionClient(NullLogger<SessionClient>.Instance,
                () => new Proxy.SessionServiceClient(
                    InMemoryClientWcfHost.CreateBinding(), Host.SessionEndpoint));
            try
            {
                FirstToken = Authenticate("ReviewAlpha", "000001");
                SecondToken = Authenticate("ReviewBeta", "000002");
                FirstLobby = new MatchLobbyClient(FirstToken,
                    Host.MatchLobbyEndpoint.Uri.AbsoluteUri, NullLogger<MatchLobbyClient>.Instance);
                SecondLobby = new MatchLobbyClient(SecondToken,
                    Host.MatchLobbyEndpoint.Uri.AbsoluteUri, NullLogger<MatchLobbyClient>.Instance);
                FirstGameplay = new GameplayClient(FirstToken,
                    Host.GameplayMatchEndpoint.Uri.AbsoluteUri,
                    NullLogger<GameplayClient>.Instance);
                SecondGameplay = new GameplayClient(SecondToken,
                    Host.GameplayMatchEndpoint.Uri.AbsoluteUri,
                    NullLogger<GameplayClient>.Instance);
                FirstChat = new MatchChatClient(FirstToken,
                    Host.MatchChatEndpoint.Uri.AbsoluteUri, NullLogger<MatchChatClient>.Instance);
                SecondChat = new MatchChatClient(SecondToken,
                    Host.MatchChatEndpoint.Uri.AbsoluteUri, NullLogger<MatchChatClient>.Instance);
            }
            catch
            {
                Host.Dispose();
                throw;
            }
        }

        internal InMemoryClientWcfHost Host { get; }
        internal SessionClient Sessions { get; }
        internal string FirstToken { get; }
        internal string SecondToken { get; }
        internal MatchLobbyClient FirstLobby { get; }
        internal MatchLobbyClient SecondLobby { get; }
        internal GameplayClient FirstGameplay { get; }
        internal GameplayClient SecondGameplay { get; }
        internal MatchChatClient FirstChat { get; }
        internal MatchChatClient SecondChat { get; }

        internal LobbySnapshot CreateMatch()
        {
            RequireSuccess(FirstLobby.CreateMatch(TurnDurationSeconds).GetAwaiter().GetResult());
            return FirstLobby.ReadCurrentLobby();
        }

        internal long StartMatch()
        {
            LobbySnapshot waiting = CreateMatch();
            RequireSuccess(SecondLobby.JoinMatch(waiting.MatchCode).GetAwaiter().GetResult());
            return waiting.MatchId;
        }

        internal void OpenGameplayChannels(long matchId)
        {
            RequireSuccess(FirstGameplay.LoadMatchState(matchId).GetAwaiter().GetResult());
            RequireSuccess(SecondGameplay.LoadMatchState(matchId).GetAwaiter().GetResult());
        }

        internal void OpenChatChannels(long matchId)
        {
            RequireSuccess(FirstChat.OpenChatChannel(matchId).GetAwaiter().GetResult());
            RequireSuccess(SecondChat.OpenChatChannel(matchId).GetAwaiter().GetResult());
        }

        internal string OpenGuest()
        {
            SessionStatus status = Sessions.OpenGuestSession("Outsider")
                .GetAwaiter().GetResult();
            if (status != SessionStatus.Success)
            {
                throw new InvalidOperationException("The guest test session could not be opened.");
            }
            string token = Sessions.ReadGuestSession().SessionToken;
            _sessionTokens.Add(token);
            return token;
        }

        internal Proxy.PlayerPreferencesServiceClient CreatePreferencesProxy()
        {
            return new Proxy.PlayerPreferencesServiceClient(
                InMemoryClientWcfHost.CreateBinding(), Host.PlayerPreferencesEndpoint);
        }

        private string Authenticate(string login, string verificationCode)
        {
            SessionStatus status = Sessions.CompleteLogin(login, verificationCode)
                .GetAwaiter().GetResult();
            if (status != SessionStatus.Success)
            {
                throw new InvalidOperationException("The test account could not authenticate.");
            }
            string token = Sessions.ReadAuthenticatedSession().SessionToken;
            _sessionTokens.Add(token);
            return token;
        }

        public void Dispose()
        {
            try
            {
                SecondChat.Dispose();
                FirstChat.Dispose();
                SecondGameplay.Dispose();
                FirstGameplay.Dispose();
                SecondLobby.Dispose();
                FirstLobby.Dispose();
                foreach (string token in _sessionTokens)
                {
                    Sessions.CloseSession(token).GetAwaiter().GetResult();
                }
            }
            finally
            {
                Host.Dispose();
            }
        }
    }

}
