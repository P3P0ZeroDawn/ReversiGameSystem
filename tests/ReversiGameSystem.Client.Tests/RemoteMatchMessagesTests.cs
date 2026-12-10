using System;
using System.Globalization;
using System.Resources;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Matches;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class RemoteMatchMessagesTests
{
    [TestMethod]
    public void MatchStatuses_SupportedCultures_HaveLocalizedMessages()
    {
        foreach (MatchStatus status in Enum.GetValues(typeof(MatchStatus)))
        {
            VerifyResource(RemoteMatchMessages.GetMessageResourceKey(status),
                status == MatchStatus.Success);
        }
    }

    [TestMethod]
    public void ChatStatuses_SupportedCultures_HaveLocalizedMessages()
    {
        foreach (ChatStatus status in Enum.GetValues(typeof(ChatStatus)))
        {
            VerifyResource(RemoteMatchMessages.GetMessageResourceKey(status),
                status == ChatStatus.Success);
        }
    }

    [TestMethod]
    public void GetMessageResourceKey_MatchNotFound_ResolvesSpecificMessage()
    {
        Assert.AreEqual("RemoteMatch_NotFound",
            RemoteMatchMessages.GetMessageResourceKey(MatchStatus.MatchNotFound));
    }

    [TestMethod]
    public void GetMessageResourceKey_UnknownMatchStatus_ThrowsInsteadOfInventingRejection()
    {
        Assert.Throws<ArgumentOutOfRangeException>(GetUnknownMatchMessage);
    }

    [TestMethod]
    public void GetMessageResourceKey_UnknownChatStatus_ThrowsInsteadOfInventingRejection()
    {
        Assert.Throws<ArgumentOutOfRangeException>(GetUnknownChatMessage);
    }

    private static void GetUnknownMatchMessage()
    {
        RemoteMatchMessages.GetMessageResourceKey((MatchStatus)int.MaxValue);
    }

    private static void GetUnknownChatMessage()
    {
        RemoteMatchMessages.GetMessageResourceKey((ChatStatus)int.MaxValue);
    }

    private static void VerifyResource(string resourceKey, bool success)
    {
        if (success)
        {
            Assert.AreEqual(string.Empty, resourceKey);
            return;
        }
        foreach (string cultureName in new[] { "en-US", "es-MX" })
        {
            string? message = new ResourceManager("ReversiGameSystem.Properties.Resources",
                typeof(App).Assembly).GetString(resourceKey,
                CultureInfo.GetCultureInfo(cultureName));
            Assert.IsFalse(string.IsNullOrWhiteSpace(message));
        }
    }
}
