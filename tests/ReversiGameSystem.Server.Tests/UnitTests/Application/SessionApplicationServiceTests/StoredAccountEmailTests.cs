using System;
using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.SessionApplicationServiceTests;

[TestClass]
[TestCategory("Unit")]
public sealed class StoredAccountEmailTests : SessionApplicationServiceTestBase
{
    private const string Username = "PlayerOne";
    private const string Password = "Password1!";
    private const string VerificationCode = "000001";
    private const string MalformedEmail = "private-invalid-address";
    private readonly RecordingLogger<SessionApplicationService> _logger =
        new RecordingLogger<SessionApplicationService>();
    private SessionApplicationService _auditedService = null!;

    [TestInitialize]
    public void SetUpAuditedService()
    {
        _auditedService = new SessionApplicationService(
            Accounts, VerificationService, Sessions, _logger);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow(MalformedEmail)]
    public void RequestLoginCode_InvalidStoredEmail_ReturnsInvalidCredentials(string? email)
    {
        ConfigureStoredEmail(email);
        SessionStatus expectedStatus = SessionStatus.InvalidCredentials;

        SessionResult<DateTime> actualResult = _auditedService.RequestLoginCode(Username, Password);

        Assert.AreEqual(expectedStatus, actualResult.Status);
    }

    [TestMethod]
    public void RequestLoginCode_InvalidStoredEmail_DoesNotSaveVerificationCode()
    {
        ConfigureStoredEmail(MalformedEmail);
        int expectedSaveCount = 0;

        _auditedService.RequestLoginCode(Username, Password);
        int actualSaveCount = VerificationCodes.SaveCallCount;

        Assert.AreEqual(expectedSaveCount, actualSaveCount);
    }

    [TestMethod]
    public void RequestLoginCode_InvalidStoredEmail_DoesNotSendEmail()
    {
        ConfigureStoredEmail(MalformedEmail);
        int expectedSendCount = 0;

        _auditedService.RequestLoginCode(Username, Password);
        int actualSendCount = EmailSender.SendCallCount;

        Assert.AreEqual(expectedSendCount, actualSendCount);
    }

    [TestMethod]
    public void RequestLoginCode_InvalidStoredEmail_LogsSingleDiagnostic()
    {
        ConfigureStoredEmail(MalformedEmail);
        int expectedLogCount = 1;

        _auditedService.RequestLoginCode(Username, Password);
        int actualLogCount = _logger.Entries.Count;

        Assert.AreEqual(expectedLogCount, actualLogCount);
    }

    [TestMethod]
    public void RequestLoginCode_InvalidStoredEmail_LogsAccountAndFieldAsError()
    {
        ConfigureStoredEmail(MalformedEmail);

        _auditedService.RequestLoginCode(Username, Password);
        bool actualLogged = _logger.Entries.Any(entry =>
            entry.Level == LogLevel.Error
            && entry.Message.Contains("stored account data is invalid")
            && entry.Message.Contains("AccountId: 42")
            && entry.Message.Contains("Field: EmailAddress"));

        Assert.IsTrue(actualLogged);
    }

    [TestMethod]
    public void RequestLoginCode_InvalidStoredEmail_OmitsPrivateValues()
    {
        LoginAccount account = ConfigureStoredEmail(MalformedEmail);

        _auditedService.RequestLoginCode(Username, Password);
        bool actualContainsPrivateValues = _logger.Entries.Any(entry =>
            entry.Message.Contains(MalformedEmail)
            || entry.Message.Contains(Password)
            || entry.Message.Contains(account.PasswordHash));

        Assert.IsFalse(actualContainsPrivateValues);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow(MalformedEmail)]
    public void CompleteLogin_InvalidStoredEmail_ReturnsInvalidVerificationCode(string? email)
    {
        ConfigureStoredEmail(email);
        SessionStatus expectedStatus = SessionStatus.InvalidVerificationCode;

        SessionResult<AuthenticatedSession> actualResult =
            _auditedService.CompleteLogin(Username, VerificationCode);

        Assert.AreEqual(expectedStatus, actualResult.Status);
    }

    [TestMethod]
    public void CompleteLogin_InvalidStoredEmail_DoesNotConsumeVerificationCode()
    {
        ConfigureStoredEmail(MalformedEmail);
        int expectedVerificationCount = 0;

        _auditedService.CompleteLogin(Username, VerificationCode);
        int actualVerificationCount = VerificationCodes.VerificationCallCount;

        Assert.AreEqual(expectedVerificationCount, actualVerificationCount);
    }

    [TestMethod]
    public void CompleteLogin_EmailCorruptedDuringVerification_LogsStoredFieldError()
    {
        ConfigureStoredEmail("player@example.com");
        VerificationCodes.OnVerificationAttempt = () => ConfigureStoredEmail(MalformedEmail);

        _auditedService.CompleteLogin(Username, VerificationCode);
        bool actualLogged = _logger.Entries.Any(entry =>
            entry.Level == LogLevel.Error
            && entry.Message.Contains("AccountId: 42")
            && entry.Message.Contains("Field: EmailAddress"));

        Assert.IsTrue(actualLogged);
    }

    [TestMethod]
    public void RequestLoginCode_StoredEmailWithWhitespace_UsesNormalizedRecipient()
    {
        const string expectedRecipient = "player@example.com";
        ConfigureStoredEmail("  player@example.com  ");

        _auditedService.RequestLoginCode(Username, Password);
        string? actualRecipient = EmailSender.LastRecipientAddress;

        Assert.AreEqual(expectedRecipient, actualRecipient);
    }

    private LoginAccount ConfigureStoredEmail(string? email)
    {
        LoginAccount original = CreateLoginAccount();
        LoginAccount account = new LoginAccount(
            original.AccountId, original.Username, email!, original.PasswordHash,
            original.StatusCode, original.PreferredLocaleCode);
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(account);
        return account;
    }
}
