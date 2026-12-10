using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.Application.Players;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.PlayerProfileApplicationService;

[TestClass]
[TestCategory("Unit")]
public sealed class PlayerProfileApplicationServiceChangeUsernameTests
    : PlayerProfileApplicationServiceTestBase
{
    private const long AccountId = 10;
    private const string OriginalUsername = "PlayerTen";
    private const string UpdatedUsername = "UpdatedPlayer";

    [TestMethod]
    [DataRow(OriginalUsername)]
    [DataRow(" playerten ")]
    [DataRow("PLAYERTEN")]
    public void ChangeUsername_UnchangedName_ReturnsInvalidUsername(string username)
    {
        string token = AddAuthenticatedSession(AccountId, OriginalUsername);

        ProfileStatus status = Service.ChangeUsername(token, username);

        Assert.AreEqual(ProfileStatus.InvalidUsername, status);
    }

    [TestMethod]
    public void ChangeUsername_UnchangedName_DoesNotCallRepository()
    {
        const int expectedCalls = 0;
        string token = AddAuthenticatedSession(AccountId, OriginalUsername);

        Service.ChangeUsername(token, OriginalUsername);

        Assert.AreEqual(expectedCalls, Profiles.ChangeUsernameCalls);
    }

    [TestMethod]
    public void ChangeUsername_ValidUsername_NewMatchParticipantUsesUpdatedName()
    {
        string token = AddAuthenticatedSession(AccountId, OriginalUsername);

        Service.ChangeUsername(token, UpdatedUsername);
        AuthenticatedSession session = Sessions.FindAuthenticated(token).Value!;
        MatchPlayer participant = new MatchPlayer(session);

        Assert.AreEqual(UpdatedUsername, participant.DisplayName);
    }

    [TestMethod]
    public void ChangeUsername_ValidUsername_UpdatesAllSessionsOfAccount()
    {
        string firstToken = AddAuthenticatedSession(AccountId, OriginalUsername);
        string secondToken = AddAuthenticatedSession(AccountId, OriginalUsername);
        string[] expectedNames = { UpdatedUsername, UpdatedUsername };

        Service.ChangeUsername(firstToken, UpdatedUsername);
        string[] actualNames =
        {
            Sessions.FindAuthenticated(firstToken).Value!.Username,
            Sessions.FindAuthenticated(secondToken).Value!.Username
        };

        Assert.AreSequenceEqual(expectedNames, actualNames);
    }

    [TestMethod]
    public void ChangeUsername_ValidUsername_PreservesExpirationsOfExistingTokens()
    {
        string firstToken = AddAuthenticatedSession(AccountId, OriginalUsername);
        Clock.UtcNow = Clock.UtcNow.AddSeconds(1);
        string secondToken = AddAuthenticatedSession(AccountId, OriginalUsername);
        DateTime[] expectedExpirations =
        {
            Sessions.FindAuthenticated(firstToken).Value!.ExpiresAtUtc,
            Sessions.FindAuthenticated(secondToken).Value!.ExpiresAtUtc
        };
        Clock.UtcNow = Clock.UtcNow.AddSeconds(1);

        Service.ChangeUsername(firstToken, UpdatedUsername);
        DateTime[] actualExpirations =
        {
            Sessions.FindAuthenticated(firstToken).Value!.ExpiresAtUtc,
            Sessions.FindAuthenticated(secondToken).Value!.ExpiresAtUtc
        };

        Assert.AreSequenceEqual(expectedExpirations, actualExpirations);
    }

    [TestMethod]
    public void ChangeUsername_ValidUsername_DoesNotChangeAnotherAccount()
    {
        const long otherAccountId = 20;
        const string otherUsername = "AnotherPlayer";
        string token = AddAuthenticatedSession(AccountId, OriginalUsername);
        string otherToken = AddAuthenticatedSession(otherAccountId, otherUsername);

        Service.ChangeUsername(token, UpdatedUsername);

        Assert.AreEqual(otherUsername, Sessions.FindAuthenticated(otherToken).Value!.Username);
    }

    [TestMethod]
    [DataRow(ProfileStatus.UsernameUnavailable)]
    [DataRow(ProfileStatus.InactiveAccount)]
    public void ChangeUsername_RepositoryRejects_PreservesSessionName(ProfileStatus rejection)
    {
        string token = AddAuthenticatedSession(AccountId, OriginalUsername);
        Profiles.ChangeUsernameResult = rejection;

        Service.ChangeUsername(token, UpdatedUsername);

        Assert.AreEqual(OriginalUsername, Sessions.FindAuthenticated(token).Value!.Username);
    }

    [TestMethod]
    public void ChangeUsername_RepositoryThrows_PreservesSessionName()
    {
        string token = AddAuthenticatedSession(AccountId, OriginalUsername);
        Profiles.ChangeUsernameFailure = new IOException();
        Action changeName = () => Service.ChangeUsername(token, UpdatedUsername);
        Assert.Throws<IOException>(changeName);

        Assert.AreEqual(OriginalUsername, Sessions.FindAuthenticated(token).Value!.Username);
    }

    [TestMethod]
    public void ChangeUsername_ValidUsername_PreservesPreviouslyCreatedParticipant()
    {
        string token = AddAuthenticatedSession(AccountId, OriginalUsername);
        MatchPlayer participant = new MatchPlayer(Sessions.FindAuthenticated(token).Value!);

        Service.ChangeUsername(token, UpdatedUsername);

        Assert.AreEqual(OriginalUsername, participant.DisplayName);
    }

    [TestMethod]
    public void ChangeUsername_MissingSessionToken_ReturnsMissingSessionTokenWithoutRepositoryCall()
    {
        ProfileStatus expectedStatus = ProfileStatus.MissingSessionToken;
        int expectedCallCount = 0;

        ProfileStatus actualStatus = Service.ChangeUsername(" ", "ValidName");
        int actualCallCount = Profiles.ChangeUsernameCalls;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedCallCount, actualCallCount);
    }

    [TestMethod]
    public void ChangeUsername_InvalidSession_ReturnsInvalidSessionWithoutRepositoryCall()
    {
        ProfileStatus expectedStatus = ProfileStatus.InvalidSession;
        int expectedCallCount = 0;

        ProfileStatus actualStatus = Service.ChangeUsername("invalid-token", "ValidName");
        int actualCallCount = Profiles.ChangeUsernameCalls;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedCallCount, actualCallCount);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("  ")]
    [DataRow("ab")]
    [DataRow("bad name!")]
    public void ChangeUsername_InvalidUsername_ReturnsInvalidUsernameWithoutRepositoryCall(
        string? username)
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        ProfileStatus expectedStatus = ProfileStatus.InvalidUsername;
        int expectedCallCount = 0;

        ProfileStatus actualStatus = Service.ChangeUsername(token, username!);
        int actualCallCount = Profiles.ChangeUsernameCalls;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedCallCount, actualCallCount);
    }

    [TestMethod]
    public void ChangeUsername_ValidUsernameWithWhitespace_TrimsAndDelegatesToRepository()
    {
        long expectedAccountId = 10L;
        string token = AddAuthenticatedSession(expectedAccountId, "PlayerTen");
        string expectedUsername = "NewPlayerName";
        ProfileStatus expectedStatus = ProfileStatus.Success;

        ProfileStatus actualStatus = Service.ChangeUsername(token, "  NewPlayerName  ");
        long actualAccountId = Profiles.LastAccountId;
        string actualUsername = Profiles.LastUsername;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedAccountId, actualAccountId);
        Assert.AreEqual(expectedUsername, actualUsername);
    }

    [TestMethod]
    public void ChangeUsername_RepositoryRejectsUnavailable_ReturnsUsernameUnavailable()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        Profiles.ChangeUsernameResult = ProfileStatus.UsernameUnavailable;
        ProfileStatus expectedStatus = ProfileStatus.UsernameUnavailable;

        ProfileStatus actualStatus = Service.ChangeUsername(token, "TakenName");

        Assert.AreEqual(expectedStatus, actualStatus);
    }
}
