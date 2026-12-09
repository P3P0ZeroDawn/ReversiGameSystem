using System;
using System.Collections.Generic;
using System.Globalization;
using System.Resources;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Matches;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class MatchClientsTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void StartCatalog_ServerUnavailable_ReturnsUnavailable()
    {
        string address = "net.pipe://localhost/ReversiOfflineCatalog/"
            + Guid.NewGuid().ToString("N");
        using MatchCatalogClient client = new MatchCatalogClient("test-session", address,
            NullLogger<MatchCatalogClient>.Instance);

        MatchStatus status =
            client.StartCatalog(TestContext.CancellationToken).GetAwaiter().GetResult();

        Assert.AreEqual(MatchStatus.ServiceUnavailable, status);
    }

    [TestMethod]
    public void Callbacks_StaleVersionsAndDuplicateMessages_PreserveConfirmedState()
    {
        using GameplayClient client = CreateGameplay("unused");
        using MatchChatClient chat = CreateChat("unused");
        int stateChanges = 0;
        int messageChanges = 0;
        int presenceChanges = 0;
        client.StateChanged += _ => stateChanges++;
        chat.MessagesChanged += _ => messageChanges++;
        client.ParticipantConnectionChanged += _ => presenceChanges++;
        client.OnMatchStateChanged(new Proxy.MatchStateSnapshot
        {
            MatchId = 7,
            MatchStateVersion = 3,
            Board = Array.Empty<Proxy.BoardCellState>()
        });
        client.OnMatchStateChanged(new Proxy.MatchStateSnapshot
        {
            MatchId = 7,
            MatchStateVersion = 2,
            Board = Array.Empty<Proxy.BoardCellState>()
        });
        client.OnMatchStateChanged(new Proxy.MatchStateSnapshot
        {
            MatchId = 7,
            MatchStateVersion = 3,
            Board = Array.Empty<Proxy.BoardCellState>()
        });
        chat.OnChatMessageReceived(new Proxy.MatchChatEntry
        {
            MatchId = 7,
            MessageNumber = 2,
            Content = "second"
        });
        chat.OnChatMessageReceived(new Proxy.MatchChatEntry
        {
            MatchId = 7,
            MessageNumber = 1,
            Content = "first"
        });
        chat.OnChatMessageReceived(new Proxy.MatchChatEntry
        {
            MatchId = 7,
            MessageNumber = 2,
            Content = "second"
        });
        chat.OnChatMessageReceived(new Proxy.MatchChatEntry
        {
            MatchId = 8,
            MessageNumber = 1,
            Content = "other"
        });
        client.OnParticipantConnectionChanged(7, 1, true);
        client.OnParticipantConnectionChanged(7, 2, false);
        Assert.AreEqual(1, stateChanges);
        Assert.AreEqual(3, messageChanges);
        Assert.AreEqual(2, presenceChanges);
        Assert.IsTrue(client.HasMatchState(7));
        MatchStateSnapshot state = client.ReadMatchState(7);
        Assert.AreEqual(3L, state.Version);
        Assert.HasCount(2, chat.ReadMessages(7));
        Assert.AreEqual("first", chat.ReadMessages(7)[0].Content);
        Assert.HasCount(1, chat.ReadMessages(8));
        Assert.AreEqual(
            ParticipantConnectionState.Connected,
            client.ReadParticipantConnection(7, 1));
        Assert.AreEqual(
            ParticipantConnectionState.Disconnected,
            client.ReadParticipantConnection(7, 2));
        Assert.AreEqual(
            ParticipantConnectionState.Unknown,
            client.ReadParticipantConnection(8, 1));
    }

    [TestMethod]
    public void Faults_SupportedCultures_ResolveLocalizedRecoveryAndRejectionMessages()
    {
        ResourceManager resources = new ResourceManager("ReversiGameSystem.Properties.Resources",
            typeof(ReversiGameSystem.App).Assembly);
        foreach (string culture in new[] { "en-US", "es-MX" })
        {
            foreach (string key in new[]
            {
                "RemoteMatch_MovesUnavailable",
                "RemoteMatch_StateFormat",
                "RemoteMatch_CloseView",
                "RemoteMatch_SessionExpired",
                "RemoteMatch_GuestUnavailable",
                "RemoteMatch_AccessRejected",
                "RemoteMatch_ServerFailure",
                "RemoteMatch_ConnectionFailed",
                "RemoteMatch_NotAvailable",
                "RemoteMatch_Send",
                "Game_PresenceUnknown",
                "Game_PresenceConnected",
                "Game_PresenceDisconnected",
                "Game_LeaveMatchButton",
                "Game_LeaveConfirmationTitle",
                "Game_LeaveConfirmationMessage",
                "Game_ContinueMatchButton",
                "AbandonMatch_ServerConnectionFailedTitle",
                "AbandonMatch_ServerConnectionFailedMessage",
                "MatchHistory_AbandonmentReason",
                "MatchHistory_BackButton",
                "Game_VictoryTitle",
                "Game_VictoryMessage",
                "Game_MatchResultTitle",
                "Game_DrawResultMessage",
                "Game_InactivityResultMessage"
            })
            {
                string? localizedValue = resources.GetString(
                    key,
                    CultureInfo.GetCultureInfo(culture));
                Assert.IsFalse(string.IsNullOrWhiteSpace(localizedValue));
            }
        }
        Assert.AreEqual("JoinMatch_MatchCodeNotAvailableMessage",
            RemoteMatchMessages.GetMessageResourceKey(MatchStatus.MatchCodeUnavailable));
        Assert.AreEqual("RemoteMatch_ConnectionFailed",
            RemoteMatchMessages.GetMessageResourceKey(MatchStatus.ServiceUnavailable));
    }

    [TestMethod]
    public void Callbacks_ConclusionSnapshot_PreservesWinnerAndAbandonmentReason()
    {
        using GameplayClient client = CreateGameplay("unused");
        client.OnMatchStateChanged(new Proxy.MatchStateSnapshot
        {
            MatchId = 15,
            MatchStateVersion = 4,
            State = Proxy.MatchState.Finished,
            Board = Array.Empty<Proxy.BoardCellState>(),
            BlackPieceCount = 12,
            WhitePieceCount = 18,
            CurrentTurnSeatNumber = null,
            Conclusion = new Proxy.MatchConclusion
            {
                MatchId = 15,
                MatchStateVersion = 4,
                Reason = Proxy.MatchEndReason.Abandonment,
                WinnerSeatNumber = 2,
                AbandoningSeatNumber = 1,
                BlackPieceCount = 12,
                WhitePieceCount = 18,
                EndedAtUtc = new DateTime(2026, 11, 13, 14, 30, 0, DateTimeKind.Utc)
            }
        });

        MatchStateSnapshot snapshot = client.ReadMatchState(15);
        Assert.AreEqual(ConfirmedMatchState.Finished, snapshot.State);
        RemoteMatchConclusion conclusion = snapshot.Conclusion
            ?? throw new InvalidOperationException("Expected confirmed match conclusion.");
        Assert.AreEqual(RemoteMatchEndReason.Abandonment, conclusion.Reason);
        Assert.AreEqual(2, conclusion.WinnerSeatNumber);
    }

    [TestMethod]
    public void MatchCatalogClient_StartThenStopCatalog_TransitionsToConnectedThenDisconnected()
    {
        using InMemoryClientWcfHost host = new InMemoryClientWcfHost();
        string token = OpenAuthenticatedToken(host);
        using MatchCatalogClient catalog = new MatchCatalogClient(
            token,
            host.MatchCatalogEndpoint.Uri.ToString(),
            NullLogger<MatchCatalogClient>.Instance);
        List<ChannelConnectionState> states = new List<ChannelConnectionState>();
        catalog.ConnectionStateChanged += states.Add;

        MatchStatus startStatus =
            catalog.StartCatalog(TestContext.CancellationToken).GetAwaiter().GetResult();
        catalog.StopCatalog().GetAwaiter().GetResult();

        Assert.AreEqual(MatchStatus.Success, startStatus);
        Assert.AreSequenceEqual(
            new[] { ChannelConnectionState.Connected, ChannelConnectionState.Disconnected },
                states);
    }

    [TestMethod]
    public void MatchLobbyClient_CreateMatchThenStopLobby_TransitionsToConnectedThenDisconnected()
    {
        using InMemoryClientWcfHost host = new InMemoryClientWcfHost();
        string token = OpenAuthenticatedToken(host);
        using MatchLobbyClient lobby = new MatchLobbyClient(
            token,
            host.MatchLobbyEndpoint.Uri.ToString(),
            NullLogger<MatchLobbyClient>.Instance);
        List<ChannelConnectionState> states = new List<ChannelConnectionState>();
        lobby.ConnectionStateChanged += states.Add;

        MatchStatus createStatus = lobby.CreateMatch(60,
            TestContext.CancellationToken).GetAwaiter().GetResult();
        lobby.StopLobby().GetAwaiter().GetResult();

        Assert.AreEqual(MatchStatus.Success, createStatus);
        Assert.AreSequenceEqual(
            new[] { ChannelConnectionState.Connected, ChannelConnectionState.Disconnected },
                states);
    }

    private static string OpenAuthenticatedToken(InMemoryClientWcfHost host)
    {
        SessionClient sessionClient = new SessionClient(
            NullLogger<SessionClient>.Instance,
            () => new Proxy.SessionServiceClient(
                InMemoryClientWcfHost.CreateBinding(),
                host.SessionEndpoint));
        SessionStatus status = sessionClient
            .CompleteLogin("ReviewAlpha", "000001")
            .GetAwaiter()
            .GetResult();
        Assert.AreEqual(SessionStatus.Success, status);
        return sessionClient.ReadAuthenticatedSession().SessionToken;
    }

    internal static GameplayClient CreateGameplay(string token)
    {
        return new GameplayClient(token,
            "net.tcp://localhost:18096/ReversiReview/GameplayMatch",
            NullLogger<GameplayClient>.Instance);
    }

    internal static MatchLobbyClient CreateLobby(string token)
    {
        return new MatchLobbyClient(token,
            "net.tcp://localhost:18095/ReversiReview/MatchLobby",
            NullLogger<MatchLobbyClient>.Instance);
    }

    internal static MatchChatClient CreateChat(string token)
    {
        return new MatchChatClient(token,
            "net.tcp://localhost:18097/ReversiReview/MatchChat",
            NullLogger<MatchChatClient>.Instance);
    }
}
