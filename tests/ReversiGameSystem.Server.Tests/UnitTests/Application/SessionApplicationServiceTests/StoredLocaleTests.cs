using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.SessionApplicationServiceTests;

[TestClass]
[TestCategory("Unit")]
public sealed class StoredLocaleTests : SessionApplicationServiceTestBase
{
    private const string LoginIdentifier = "PlayerOne";
    private const string Password = "Password1!";
    private const string VerificationCode = "000001";
    private const string LocaleTemplateKey = "Locale";

    [TestMethod]
    [DataRow(null, "en-US")]
    [DataRow("", "en-US")]
    [DataRow("fr-FR", "en-US")]
    [DataRow("en-US", "en-US")]
    [DataRow("es-MX", "es-MX")]
    public void RequestLoginCode_StoredLocale_UsesEffectiveEmailLocale(
        string? storedLocale, string expectedLocale)
    {
        SetStoredLocale(storedLocale);

        Service.RequestLoginCode(LoginIdentifier, Password);

        Assert.AreEqual(expectedLocale, EmailSender.LastTemplateValues![LocaleTemplateKey]);
    }

    [TestMethod]
    [DataRow(null, "en-US")]
    [DataRow("", "en-US")]
    [DataRow("fr-FR", "en-US")]
    [DataRow("en-US", "en-US")]
    [DataRow("es-MX", "es-MX")]
    public void CompleteLogin_StoredLocale_ReturnsEffectiveSessionLocale(
        string? storedLocale, string expectedLocale)
    {
        SetStoredLocale(storedLocale);

        SessionResult<AuthenticatedSession> session =
            Service.CompleteLogin(LoginIdentifier, VerificationCode);

        Assert.AreEqual(expectedLocale, session.Value!.PreferredLocaleCode);
    }

    private void SetStoredLocale(string? localeCode)
    {
        LoginAccount original = CreateLoginAccount();
        LoginAccount account = new LoginAccount(
            original.AccountId, original.Username, original.EmailAddress, original.PasswordHash,
            original.StatusCode, localeCode!);
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(account);
    }
}
