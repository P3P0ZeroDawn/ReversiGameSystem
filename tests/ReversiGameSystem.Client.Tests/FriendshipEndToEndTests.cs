using System;
using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Friendships;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class FriendshipEndToEndTests
{
    [TestMethod]
    public void Presence_RealAccounts_ReceivesLoginAndSessionClosureCallbacks()
    {
        using InMemoryClientWcfHost host = new InMemoryClientWcfHost();
        SessionClient firstSession = CreateSessionClient(host);
        SessionClient secondSession = CreateSessionClient(host);
        using FriendshipClient first = CreateFriendshipClient(host);
        using FriendshipClient second = CreateFriendshipClient(host);
        AuthenticatedAccountSession? alpha = null;
        AuthenticatedAccountSession? beta = null;
        try
        {
            alpha = Authenticate(firstSession, "ReviewAlpha", "000001");
            beta = Authenticate(secondSession, "ReviewBeta", "000002");
            first.LoadFriends(alpha.SessionToken).GetAwaiter().GetResult();
            AssertSingleFriend(first.ReadFriends(), "ReviewBeta", false);

            second.LoadFriends(beta.SessionToken).GetAwaiter().GetResult();
            FriendSummary[] betaFriends = second.ReadFriends();

            AssertSingleFriend(betaFriends, "ReviewAlpha", true);
            WaitForPresence(first, true);
            Assert.IsTrue(first.IsConnected);
            Assert.IsTrue(second.IsConnected);
            CloseSession_ActiveFriend_PublishesOffline(first, secondSession, beta.SessionToken);
            InvalidToken_RealBoundary_RejectsSession(host);
        }
        finally
        {
            first.Close();
            second.Close();
            try
            {
                if (beta != null)
                {
                    secondSession.CloseSession(beta.SessionToken).GetAwaiter().GetResult();
                }
            }
            finally
            {
                if (alpha != null)
                {
                    firstSession.CloseSession(alpha.SessionToken).GetAwaiter().GetResult();
                }
            }
        }
    }

    private static void CloseSession_ActiveFriend_PublishesOffline(FriendshipClient observer,
        SessionClient session, string token)
    {
        AssertSingleFriend(observer.ReadFriends(), "ReviewBeta", true);

        session.CloseSession(token).GetAwaiter().GetResult();

        WaitForPresence(observer, false);
        Assert.IsTrue(observer.IsConnected);
    }

    private static void InvalidToken_RealBoundary_RejectsSession(InMemoryClientWcfHost host)
    {
        using FriendshipClient invalid = CreateFriendshipClient(host);

        FriendshipStatus result = invalid.LoadFriends("synthetic-invalid-session")
            .GetAwaiter().GetResult();

        Assert.AreEqual(FriendshipStatus.InvalidSession, result);
        Assert.IsFalse(invalid.IsConnected);
    }

    private static void WaitForPresence(FriendshipClient observer, bool online)
    {
        // Read the local snapshot only: success requires a delivered duplex notification.
        Assert.IsTrue(SpinWait.SpinUntil(() =>
        {
            FriendSummary[] friends = observer.ReadFriends();
            return friends.Length == 1 && friends[0].Username == "ReviewBeta"
                && friends[0].IsOnline == online;
        }, TimeSpan.FromSeconds(10)));
        AssertSingleFriend(observer.ReadFriends(), "ReviewBeta", online);
    }

    private static void AssertSingleFriend(FriendSummary[] friends, string username, bool online)
    {
        Assert.AreEqual(1, friends.Length);
        Assert.AreEqual(username, friends[0].Username);
        Assert.IsTrue(friends[0].AccountId > 0);
        Assert.AreEqual(online, friends[0].IsOnline);
    }

    private static SessionClient CreateSessionClient(InMemoryClientWcfHost host)
    {
        return new SessionClient(
            NullLogger<SessionClient>.Instance,
            () => new Proxy.SessionServiceClient(
                InMemoryClientWcfHost.CreateBinding(),
                host.SessionEndpoint));
    }

    private static FriendshipClient CreateFriendshipClient(InMemoryClientWcfHost host)
    {
        return new FriendshipClient(
            NullLogger<FriendshipClient>.Instance,
            context => new Proxy.FriendshipServiceClient(
                context,
                InMemoryClientWcfHost.CreateBinding(),
                host.FriendshipEndpoint));
    }

    private static AuthenticatedAccountSession Authenticate(
        SessionClient sessions,
        string login,
        string verificationCode)
    {
        SessionStatus status = sessions.CompleteLogin(
            login,
            verificationCode).GetAwaiter().GetResult();
        Assert.AreEqual(SessionStatus.Success, status);
        return sessions.ReadAuthenticatedSession();
    }

}
