using System.Globalization;
using System.Resources;
using System.ServiceModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Game;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class MatchInvitationClientTests
{
    private static readonly string[] RequiredResourceKeys = new[]
    {
        "InviteMatch_Button",
        "InviteMatch_DialogTitle",
        "InviteMatch_DialogPrompt",
        "InviteMatch_ErrorTitle",
        "InviteMatch_AccountUnavailableMessage",
        "InviteMatch_FriendshipNotFoundMessage",
        "InviteMatch_InvalidAccountIdMessage",
        "RemoteMatch_InactiveAccount",
        "RemoteMatch_Unauthorized",
        "RemoteMatch_NotWaiting",
        "InviteMatch_DeliveryFailedTitle",
        "InviteMatch_DeliveryFailedMessage"
    };

    [TestMethod]
    public void RunAll()
    {
        RemoteMatchMessages_FriendshipFaultAccountUnavailable_ResolvesExpectedResourceKey();
        RemoteMatchMessages_FriendshipFaultFriendshipNotFound_ResolvesExpectedResourceKey();
        RemoteMatchMessages_FriendshipFaultInvalidAccountId_ResolvesExpectedResourceKey();
        RemoteMatchMessages_FriendshipFaultInactiveAccount_ResolvesExpectedResourceKey();
        RemoteMatchMessages_MatchFaultUnauthorized_ResolvesExpectedResourceKey();
        RemoteMatchMessages_MatchFaultInactiveAccount_ResolvesExpectedResourceKey();
        RemoteMatchMessages_MatchFaultMatchNotWaiting_ResolvesExpectedResourceKey();
        RemoteMatchMessages_ServiceUnavailable_ResolvesConnectionFailedKey();
        LocalizationResources_InvitationKeys_ArePresentInAllSupportedCultures();
        TurnTimePolicy_ValidRange_AcceptsConfiguredSeconds();
        TurnTimePolicy_OutOfRange_RejectsDuration();
        MatchLobbyClient_InviteToMatch_CommunicationException_AbortsWithoutAutoRetry();
    }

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
    public void TurnTimePolicy_ValidRange_AcceptsConfiguredSeconds()
    {
        Assert.IsTrue(TurnTimePolicy.IsValid(10));
        Assert.IsTrue(TurnTimePolicy.IsValid(40));
        Assert.IsTrue(TurnTimePolicy.IsValid(120));
    }

    [TestMethod]
    public void TurnTimePolicy_OutOfRange_RejectsDuration()
    {
        Assert.IsFalse(TurnTimePolicy.IsValid(9));
        Assert.IsFalse(TurnTimePolicy.IsValid(121));
        Assert.IsFalse(TurnTimePolicy.IsValid(-10));
    }

    [TestMethod]
    public void MatchLobbyClient_InviteToMatch_CommunicationException_AbortsWithoutAutoRetry()
    {
        MatchLobbyClient client = MatchClientsTests.CreateLobby("test-token");
        try
        {
            MatchStatus status = client.InviteToMatch(100, 40)
                .GetAwaiter().GetResult();
            Assert.AreEqual(MatchStatus.ServiceUnavailable, status);
        }
        finally
        {
            client.Dispose();
        }
    }
}

