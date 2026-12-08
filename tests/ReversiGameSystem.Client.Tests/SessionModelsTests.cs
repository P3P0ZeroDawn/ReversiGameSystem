using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class SessionModelsTests
{
    [TestMethod]
    public void StartAuthenticated_ConfirmedSession_PreservesAccountIdentity()
    {
        AuthenticatedAccountSession confirmed = CreateSession();
        ClientSession session = new ClientSession();

        session.StartAuthenticated(confirmed);

        Assert.AreEqual(confirmed.SessionToken, session.SessionToken);
        Assert.AreEqual(confirmed.AccountId, session.AccountId);
        Assert.AreEqual(confirmed.Username, session.Username);
        Assert.AreEqual(confirmed.EmailAddress, session.Email);
        Assert.IsFalse(session.IsGuest);
    }

    [TestMethod]
    public void Clear_AuthenticatedSession_DiscardsIdentity()
    {
        ClientSession session = new ClientSession();
        session.StartAuthenticated(CreateSession());

        session.Clear();

        Assert.IsNull(session.SessionToken);
        Assert.IsNull(session.AccountId);
        Assert.IsNull(session.Username);
        Assert.IsNull(session.Email);
    }

    [TestMethod]
    public void StartGuest_PreviousAccount_DoesNotRetainAccountIdentity()
    {
        ClientSession session = new ClientSession();
        session.StartAuthenticated(CreateSession());
        GuestAccountSession guest = new GuestAccountSession("guest-token", "Guest-Player",
            DateTime.UtcNow.AddMinutes(10));

        session.StartGuest(guest);

        Assert.AreEqual(guest.SessionToken, session.SessionToken);
        Assert.AreEqual(guest.DisplayName, session.GuestName);
        Assert.IsTrue(session.IsGuest);
        Assert.IsNull(session.AccountId);
        Assert.IsNull(session.Email);
    }

    [TestMethod]
    public void SessionMessages_SupportedCultures_AreAvailable()
    {
        foreach (string culture in new[] { "en-US", "es-MX" })
        {
            LocalizationManager.Instance.CultureName = culture;
            foreach (string key in new[]
            {
                "LoginScreen_InvalidCodeTitle", "LoginScreen_InvalidCodeMessage",
                "LoginScreen_ExpiredCodeTitle", "LoginScreen_ExpiredCodeMessage",
                "Session_CloseFailedTitle", "Session_CloseFailedMessage",
                "LoginScreen_VerificationCodeDialogMessage"
            })
            {
                Assert.AreEqual(
                    false,
                    string.IsNullOrWhiteSpace(LocalizationManager.Instance[key]));
            }

            Assert.AreEqual(
                false,
                LocalizationManager.Instance[
                    "LoginScreen_VerificationCodeDialogMessage"].Contains("{0}"));
            Assert.AreEqual("Guest-Player", GuestNameFormatter.Format("Guest-Player"));
        }
    }

    private static AuthenticatedAccountSession CreateSession()
    {
        return new AuthenticatedAccountSession(
            "disposable-session-token",
            42,
            "PlayerOne",
            "player@example.com",
            "en-US",
            DateTime.UtcNow.AddMinutes(10));
    }
}
