using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Matches;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.MatchApplicationService;

[TestClass]
[TestCategory("Unit")]
public sealed class LobbySessionProtectionTests : MatchApplicationServiceTestBase
{
    private const long AccountId = 10;
    private const long MatchId = 70;
    private const long JoiningAccountId = 20;
    private const int HostSeatNumber = 1;
    private const string GuestToken = "lobby-guest";
    private const int MissedHeartbeatSeconds = 16;
    private static readonly TimeSpan BeyondSessionLifetime = TimeSpan.FromHours(2);

    [TestMethod]
    public void CreateMatch_ConnectedHost_RemainsValidBeyondOriginalExpiration()
    {
        string token = CreateProtectedLobby(false);
        Clock.UtcNow = Clock.UtcNow.Add(BeyondSessionLifetime);
        Sessions.RecordSessionHeartbeat(token);

        SessionStatus actualStatus = Sessions.FindAuthenticated(token).Status;

        Assert.AreEqual(SessionStatus.Success, actualStatus);
    }

    [TestMethod]
    public void CreateMatch_ConnectedGuest_RemainsValidBeyondOriginalExpiration()
    {
        string token = CreateProtectedLobby(true);
        Clock.UtcNow = Clock.UtcNow.Add(BeyondSessionLifetime);
        Sessions.RecordSessionHeartbeat(token);

        bool actualActive = Sessions.IsGuestActive(token);

        Assert.IsTrue(actualActive);
    }

    [TestMethod]
    public void CancelMatch_ProtectedHost_ReceivesNewHour()
    {
        string token = CreateProtectedLobby(false);
        Clock.UtcNow = Clock.UtcNow.Add(BeyondSessionLifetime);
        Sessions.RecordSessionHeartbeat(token);
        DateTime expectedExpiration = Clock.UtcNow.AddHours(1);

        Service.CancelMatch(token, MatchId);

        Assert.AreEqual(expectedExpiration, Sessions.FindAuthenticated(token).Value!.ExpiresAtUtc);
    }

    [TestMethod]
    public void CancelMatch_ReleasedProtection_ExpiresAfterRenewedHour()
    {
        string token = CreateProtectedLobby(false);
        Service.CancelMatch(token, MatchId);
        Clock.UtcNow = Clock.UtcNow.Add(BeyondSessionLifetime);

        SessionStatus actualStatus = Sessions.FindAuthenticated(token).Status;

        Assert.AreEqual(SessionStatus.InvalidSession, actualStatus);
    }

    [TestMethod]
    public void ConnectivityLost_ProtectedLobby_DoesNotPreventCleanup()
    {
        string token = CreateProtectedLobby(false);
        Clock.UtcNow = Clock.UtcNow.AddSeconds(MissedHeartbeatSeconds);
        Sessions.SessionConnectivityChanged += (sessionToken, accountId, connected) =>
        {
            if (!connected)
            {
                Service.CancelWaitingForSession(sessionToken);
            }
        };

        Sessions.ProcessConnectivityAndExpirations();

        Assert.AreEqual(1, Matches.CancelMatchCalls);
    }

    [TestMethod]
    public void RevokeSession_ProtectedLobby_RemainsEffective()
    {
        string token = CreateProtectedLobby(false);

        Sessions.RevokeSession(token);

        Assert.AreEqual(SessionStatus.InvalidSession, Sessions.FindAuthenticated(token).Status);
    }

    [TestMethod]
    public void StartSystemMatch_ProtectedLobby_TransfersToGameplayProtection()
    {
        string token = CreateProtectedLobby(false);
        Clock.UtcNow = Clock.UtcNow.Add(BeyondSessionLifetime);
        Sessions.RecordSessionHeartbeat(token);
        Matches.StartSystemMatchResult = new MatchResult<Match>(new Match
        {
            Id = MatchId,
            State = "InProgress"
        });
        Service.MatchStarted += match => Sessions.ProtectMatchSessions(match.Id,
            new[] { AccountId });

        Service.StartSystemMatch(token, MatchId);
        Clock.UtcNow = Clock.UtcNow.Add(BeyondSessionLifetime);

        Assert.AreEqual(SessionStatus.Success, Sessions.FindAuthenticated(token).Status);
    }

    [TestMethod]
    public void JoinMatch_ProtectedHost_TransfersToGameplayProtection()
    {
        string hostToken = CreateProtectedLobby(false);
        Clock.UtcNow = Clock.UtcNow.Add(BeyondSessionLifetime);
        Sessions.RecordSessionHeartbeat(hostToken);
        string joiningToken = AddAuthenticatedSession(JoiningAccountId, "JoiningPlayer");
        Matches.JoinMatchResult = new MatchResult<Match>(new Match
        {
            Id = MatchId,
            State = "InProgress"
        });
        Service.MatchStarted += match => Sessions.ProtectMatchSessions(match.Id,
            new[] { AccountId });

        Service.JoinMatch(joiningToken, "ABC234");
        Clock.UtcNow = Clock.UtcNow.Add(BeyondSessionLifetime);

        Assert.AreEqual(SessionStatus.Success, Sessions.FindAuthenticated(hostToken).Status);
    }

    [TestMethod]
    public void CreateMatch_OtherSession_IsNotProtectedByLobby()
    {
        CreateProtectedLobby(false);
        string otherToken = AddAuthenticatedSession(AccountId, "PlayerTen");
        Clock.UtcNow = Clock.UtcNow.Add(BeyondSessionLifetime);

        SessionStatus actualStatus = Sessions.FindAuthenticated(otherToken).Status;

        Assert.AreEqual(SessionStatus.InvalidSession, actualStatus);
    }

    [TestMethod]
    public void CancelMatch_RejectedCancellation_KeepsLobbyProtected()
    {
        string token = CreateProtectedLobby(false);
        Matches.CancelMatchStatus = MatchStatus.Unauthorized;

        Service.CancelMatch(token, MatchId);
        Clock.UtcNow = Clock.UtcNow.Add(BeyondSessionLifetime);

        Assert.AreEqual(SessionStatus.Success, Sessions.FindAuthenticated(token).Status);
    }

    [TestMethod]
    public void CancelWaitingForSession_ActiveLobby_RemovesLobbyProtection()
    {
        string token = CreateProtectedLobby(false);
        Service.CancelWaitingForSession(token);
        Clock.UtcNow = Clock.UtcNow.Add(BeyondSessionLifetime);

        SessionStatus actualStatus = Sessions.FindAuthenticated(token).Status;

        Assert.AreEqual(SessionStatus.InvalidSession, actualStatus);
    }

    private string CreateProtectedLobby(bool guest)
    {
        string token = guest ? AddGuestSession(GuestToken)
            : AddAuthenticatedSession(AccountId, "PlayerTen");
        Match lobby = new Match { Id = MatchId, State = "Waiting" };
        if (guest)
        {
            lobby.Participants = new[]
            {
                new MatchParticipant
                {
                    IsGuest = true,
                    DisplayName = "Guest",
                    SeatNumber = HostSeatNumber
                }
            };
        }
        Matches.CreateMatchResult = new MatchResult<Match>(lobby);
        Service.CreateMatch(token, new MatchSettings());
        return token;
    }
}
