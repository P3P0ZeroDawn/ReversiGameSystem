using System.Globalization;
using System.Resources;
using System.ServiceModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Game;
using ReversiGameSystem.Matches;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class MatchInvitationClientTests
{
    private static readonly string[] RequiredResourceKeys = new[]
    {
        "InviteMatch_Button",
        "InviteMatch_CheckingEmailMessage",
        "InviteMatch_EmailPendingMessage",
        "InviteMatch_EmailSentMessage",
        "InviteMatch_ReadyMessage",
        "InviteMatch_EmailNoticeTitle",
        "InviteMatch_EmailUnknownMessage",
        "InviteMatch_EmailConnectionMessage",
        "InviteMatch_EmailServerMessage",
        "InviteMatch_NotWaitingMessage",
        "InviteMatch_ServerConnectionFailedMessage",
        "InviteMatch_AccountUnavailableMessage",
        "InviteMatch_FriendshipNotFoundMessage",
        "InviteMatch_InvalidAccountIdMessage",
        "RemoteMatch_InactiveAccount",
        "RemoteMatch_Unauthorized",
        "RemoteMatch_NotWaiting",
        "InviteMatch_DeliveryFailedMessage"
    };

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void RemoteMatchMessages_FriendshipFaultAccountUnavailable_ResolvesExpectedResourceKey()
    {
        FaultException<Proxy.FriendshipFault> fault = new FaultException<Proxy.FriendshipFault>(
            new Proxy.FriendshipFault { Reason = Proxy.FriendshipFailure.AccountUnavailable });

        string key = RemoteMatchMessages.GetMessageResourceKey(
            MatchContractMapper.MapFailure(fault));

        Assert.AreEqual("InviteMatch_AccountUnavailableMessage", key);
    }

    [TestMethod]
    public void RemoteMatchMessages_FriendshipFaultFriendshipNotFound_ResolvesExpectedResourceKey()
    {
        FaultException<Proxy.FriendshipFault> fault = new FaultException<Proxy.FriendshipFault>(
            new Proxy.FriendshipFault { Reason = Proxy.FriendshipFailure.FriendshipNotFound });

        string key = RemoteMatchMessages.GetMessageResourceKey(
            MatchContractMapper.MapFailure(fault));

        Assert.AreEqual("InviteMatch_FriendshipNotFoundMessage", key);
    }

    [TestMethod]
    public void RemoteMatchMessages_FriendshipFaultInvalidAccountId_ResolvesExpectedResourceKey()
    {
        FaultException<Proxy.FriendshipFault> fault = new FaultException<Proxy.FriendshipFault>(
            new Proxy.FriendshipFault { Reason = Proxy.FriendshipFailure.InvalidAccountId });

        string key = RemoteMatchMessages.GetMessageResourceKey(
            MatchContractMapper.MapFailure(fault));

        Assert.AreEqual("InviteMatch_InvalidAccountIdMessage", key);
    }

    [TestMethod]
    public void RemoteMatchMessages_FriendshipFaultInactiveAccount_ResolvesExpectedResourceKey()
    {
        FaultException<Proxy.FriendshipFault> fault = new FaultException<Proxy.FriendshipFault>(
            new Proxy.FriendshipFault { Reason = Proxy.FriendshipFailure.InactiveAccount });

        string key = RemoteMatchMessages.GetMessageResourceKey(
            MatchContractMapper.MapFailure(fault));

        Assert.AreEqual("RemoteMatch_InactiveAccount", key);
    }

    [TestMethod]
    public void RemoteMatchMessages_MatchFaultUnauthorized_ResolvesExpectedResourceKey()
    {
        FaultException<Proxy.MatchFault> fault = new FaultException<Proxy.MatchFault>(
            new Proxy.MatchFault { Reason = Proxy.MatchFailure.Unauthorized });

        string key = RemoteMatchMessages.GetMessageResourceKey(
            MatchContractMapper.MapFailure(fault));

        Assert.AreEqual("RemoteMatch_Unauthorized", key);
    }

    [TestMethod]
    public void RemoteMatchMessages_MatchFaultInactiveAccount_ResolvesExpectedResourceKey()
    {
        FaultException<Proxy.MatchFault> fault = new FaultException<Proxy.MatchFault>(
            new Proxy.MatchFault { Reason = Proxy.MatchFailure.InactiveAccount });

        string key = RemoteMatchMessages.GetMessageResourceKey(
            MatchContractMapper.MapFailure(fault));

        Assert.AreEqual("RemoteMatch_InactiveAccount", key);
    }

    [TestMethod]
    public void RemoteMatchMessages_MatchFaultMatchNotWaiting_ResolvesExpectedResourceKey()
    {
        FaultException<Proxy.MatchFault> fault = new FaultException<Proxy.MatchFault>(
            new Proxy.MatchFault { Reason = Proxy.MatchFailure.MatchNotWaiting });

        string key = RemoteMatchMessages.GetMessageResourceKey(
            MatchContractMapper.MapFailure(fault));

        Assert.AreEqual("RemoteMatch_NotWaiting", key);
    }

    [TestMethod]
    public void RemoteMatchMessages_ServiceUnavailable_ResolvesConnectionFailedKey()
    {
        string resourceKey = RemoteMatchMessages.GetMessageResourceKey(
            MatchStatus.ServiceUnavailable);

        Assert.AreEqual("RemoteMatch_ConnectionFailed", resourceKey);
    }

    [TestMethod]
    public void LocalizationResources_InvitationKeys_ArePresentInAllSupportedCultures()
    {
        ResourceManager resources = new ResourceManager(
            "ReversiGameSystem.Properties.Resources", typeof(ReversiGameSystem.App).Assembly);
        string[] cultures = new[] { "en-US", "es-MX" };

        foreach (string cultureName in cultures)
        {
            CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);
            foreach (string key in RequiredResourceKeys)
            {
                string? localized = resources.GetString(key, culture);
                Assert.IsFalse(string.IsNullOrWhiteSpace(localized));
            }
        }
    }

    [TestMethod]
    [DataRow(10)]
    [DataRow(40)]
    [DataRow(120)]
    public void TurnTimePolicy_ValidRange_AcceptsConfiguredSeconds(int durationSeconds)
    {
        bool actualIsValid = TurnTimePolicy.IsValid(durationSeconds);

        Assert.IsTrue(actualIsValid);
    }

    [TestMethod]
    [DataRow(9)]
    [DataRow(121)]
    [DataRow(-10)]
    public void TurnTimePolicy_OutOfRange_RejectsDuration(int durationSeconds)
    {
        bool actualIsValid = TurnTimePolicy.IsValid(durationSeconds);

        Assert.IsFalse(actualIsValid);
    }

    [TestMethod]
    public void InviteToMatch_UnreachableService_ReturnsServiceUnavailable()
    {
        MatchLobbyClient client = MatchClientsTests.CreateLobby("test-token");
        try
        {
            MatchStatus status = client.InviteToMatch(100, 40, TestContext.CancellationToken)
                .GetAwaiter().GetResult();
            Assert.AreEqual(MatchStatus.ServiceUnavailable, status);
        }
        finally
        {
            client.Dispose();
        }
    }
}

