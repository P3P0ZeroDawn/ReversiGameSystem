using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.Domain.Matches;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.GameplayMatchApplicationService;

[TestClass]
[TestCategory("Unit")]
public sealed class ParticipantSessionLifetimeTests : GameplayMatchApplicationServiceTestBase
{
    private const long MatchId = 100;
    private const long PlayerAccountId = 10;
    private const long OpponentAccountId = 20;
    private const long ObserverAccountId = 99;

    [TestMethod]
    public void TrackStartedMatch_AfterOriginalSessionDeadline_ParticipantCanReadState()
    {
        string token = AddAuthenticatedSession(PlayerAccountId, "PlayerOne");
        Service.TrackStartedMatch(CreateTwoPlayerMatch(MatchId));
        Clock.UtcNow = Clock.UtcNow.AddHours(1);

        MatchStatus actualStatus = Service.GetMatchState(token, MatchId).Status;

        Assert.AreEqual(MatchStatus.Success, actualStatus);
    }

    [TestMethod]
    public void ObserveMatch_AfterOriginalSessionDeadline_ObserverSessionExpires()
    {
        string token = AddAuthenticatedSession(ObserverAccountId, "Observer");
        Service.TrackStartedMatch(CreateTwoPlayerMatch(MatchId));
        Service.ObserveMatch(token, MatchId);
        Clock.UtcNow = Clock.UtcNow.AddHours(1);

        MatchStatus actualStatus = Service.GetMatchState(token, MatchId).Status;

        Assert.AreEqual(MatchStatus.InvalidSession, actualStatus);
    }

    [TestMethod]
    public void ForfeitMatch_AfterOriginalDeadline_RenewsBothParticipantSessions()
    {
        string token = AddAuthenticatedSession(PlayerAccountId, "PlayerOne");
        string opponentToken = AddAuthenticatedSession(OpponentAccountId, "PlayerTwo");
        Service.TrackStartedMatch(CreateTwoPlayerMatch(MatchId));
        Clock.UtcNow = Clock.UtcNow.AddHours(1).AddMinutes(20);
        DateTime expectedExpiration = Clock.UtcNow.AddHours(1);

        Service.ForfeitMatch(token, MatchId);
        DateTime[] actualExpirations =
        {
            Sessions.FindAuthenticated(token).Value!.ExpiresAtUtc,
            Sessions.FindAuthenticated(opponentToken).Value!.ExpiresAtUtc
        };

        CollectionAssert.AreEqual(
            new[] { expectedExpiration, expectedExpiration }, actualExpirations);
    }

    [TestMethod]
    public void ForfeitDisconnectedParticipant_AfterDeadline_RenewsRemainingPlayerSession()
    {
        string token = AddAuthenticatedSession(PlayerAccountId, "PlayerOne");
        Service.TrackStartedMatch(CreateTwoPlayerMatch(MatchId));
        Clock.UtcNow = Clock.UtcNow.AddHours(1).AddMinutes(20);
        DateTime expectedExpiration = Clock.UtcNow.AddHours(1);

        Service.ForfeitDisconnectedParticipant(MatchId, ReversiEngine.White);
        DateTime actualExpiration = Sessions.FindAuthenticated(token).Value!.ExpiresAtUtc;

        Assert.AreEqual(expectedExpiration, actualExpiration);
    }

    [TestMethod]
    public void ProcessTurnTimeouts_InactivityConclusion_RenewsParticipantSession()
    {
        string token = AddAuthenticatedSession(PlayerAccountId, "PlayerOne");
        Match match = CreateTwoPlayerMatch(MatchId);
        Service.TrackStartedMatch(match);
        const int turnsUntilInactivityLoss = 5;
        DateTime expectedExpiration = Clock.UtcNow;

        for (int turn = 0; turn < turnsUntilInactivityLoss; turn++)
        {
            Clock.UtcNow = Clock.UtcNow.AddSeconds(match.TurnDurationSeconds);
            expectedExpiration = Clock.UtcNow.AddHours(1);
            Service.ProcessTurnTimeouts();
        }

        Assert.AreEqual(expectedExpiration, Sessions.FindAuthenticated(token).Value!.ExpiresAtUtc);
    }

    [TestMethod]
    public void TrackStartedMatch_SystemOpponent_ProtectsHumanSession()
    {
        string token = AddAuthenticatedSession(PlayerAccountId, "PlayerOne");
        Match match = CreateTwoPlayerMatch(MatchId);
        match.Participants[1].IsSystem = true;
        match.Participants[1].AccountId = 0;
        Service.TrackStartedMatch(match);
        Clock.UtcNow = Clock.UtcNow.AddHours(1);

        MatchStatus actualStatus = Service.GetMatchState(token, MatchId).Status;

        Assert.AreEqual(MatchStatus.Success, actualStatus);
    }

    [TestMethod]
    public void PlacePiece_BoardConclusion_RenewsParticipantSession()
    {
        string token = AddAuthenticatedSession(PlayerAccountId, "PlayerOne");
        Match match = CreateTwoPlayerMatch(MatchId);
        Service.TrackStartedMatch(match);
        for (int cell = 0; cell < match.Board.Length; cell++)
        {
            match.Board[cell] = ReversiEngine.Black;
        }

        match.Board[0] = ReversiEngine.Empty;
        match.Board[1] = ReversiEngine.White;
        Clock.UtcNow = Clock.UtcNow.AddHours(1).AddMinutes(20);
        DateTime expectedExpiration = Clock.UtcNow.AddHours(1);
        MatchPlacement placement = new MatchPlacement(MatchId, match.MatchStateVersion, 0, 0);

        Service.PlacePiece(token, placement);
        DateTime actualExpiration = Sessions.FindAuthenticated(token).Value!.ExpiresAtUtc;

        Assert.AreEqual(expectedExpiration, actualExpiration);
    }

    [TestMethod]
    public void TrackStartedMatch_GuestParticipant_ProtectsGuestSession()
    {
        const string guestToken = "guest-player";
        GuestSession guest = new GuestSession(
            guestToken, "GuestPlayer", Sessions.CalculateExpirationUtc());
        guest.RegisterParticipation(MatchId, ReversiEngine.Black);
        Sessions.TryReserveGuest(guest);
        Match match = CreateTwoPlayerMatch(MatchId);
        match.Participants[0].IsGuest = true;
        match.Participants[0].AccountId = 0;
        match.Participants[0].DisplayName = guest.DisplayName;
        Service.TrackStartedMatch(match);
        Clock.UtcNow = Clock.UtcNow.AddHours(1);

        MatchStatus actualStatus = Service.GetMatchState(guestToken, MatchId).Status;

        Assert.AreEqual(MatchStatus.Success, actualStatus);
    }

    [TestMethod]
    public void GetMatchState_NewParticipantSession_ProtectsReplacementSession()
    {
        string originalToken = AddAuthenticatedSession(PlayerAccountId, "PlayerOne");
        Service.TrackStartedMatch(CreateTwoPlayerMatch(MatchId));
        Sessions.RevokeSession(originalToken);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(10);
        string replacementToken = AddAuthenticatedSession(PlayerAccountId, "PlayerOne");
        Service.GetMatchState(replacementToken, MatchId);
        Clock.UtcNow = Clock.UtcNow.AddHours(1);

        MatchStatus actualStatus = Service.GetMatchState(replacementToken, MatchId).Status;

        Assert.AreEqual(MatchStatus.Success, actualStatus);
    }
}
