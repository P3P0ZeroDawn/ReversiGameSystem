using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Verification;
using ReversiGameSystem.Server.Domain.Accounts;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.SessionApplicationServiceTests;

[TestClass]
[TestCategory("Unit")]
public sealed class StoredAccountDataTests : SessionApplicationServiceTestBase
{
    private const long AccountId = 42;
    private const string EmailAddress = "player@example.com";
    private const string Username = "PlayerOne";
    private const string Password = "Password1!";
    private const string VerificationCode = "000001";
    private const string MalformedUsername = "private-invalid-name";
    private const string MalformedEmail = "private-invalid-address";
    private readonly RecordingLogger<SessionApplicationService> _logger =
        new RecordingLogger<SessionApplicationService>();
    private SessionApplicationService _auditedService = null!;

    [TestInitialize]
    public void SetUpAuditedService()
    {
        _auditedService = new SessionApplicationService(
            Accounts, VerificationService, Sessions, _logger,
            new LoginAttemptLimiter(Clock), EmailDeliveries);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow(MalformedEmail)]
    public void RequestLoginCode_InvalidStoredEmail_ReturnsInvalidCredentials(string? email)
    {
        ConfigureStoredAccount(emailAddress: email);
        SessionStatus expectedStatus = SessionStatus.InvalidCredentials;

        SessionResult<IssuedVerificationCode> actualResult =
            _auditedService.RequestLoginCode(Username, Password);

        Assert.AreEqual(expectedStatus, actualResult.Status);
    }

    [TestMethod]
    public void RequestLoginCode_InvalidStoredEmail_DoesNotSaveVerificationCode()
    {
        ConfigureStoredAccount(emailAddress: MalformedEmail);
        int expectedSaveCount = 0;

        _auditedService.RequestLoginCode(Username, Password);
        int actualSaveCount = VerificationCodes.SaveCallCount;

        Assert.AreEqual(expectedSaveCount, actualSaveCount);
    }

    [TestMethod]
    public void RequestLoginCode_InvalidStoredEmail_DoesNotSendEmail()
    {
        ConfigureStoredAccount(emailAddress: MalformedEmail);
        int expectedSendCount = 0;

        _auditedService.RequestLoginCode(Username, Password);
        int actualSendCount = EmailSender.SendCallCount;

        Assert.AreEqual(expectedSendCount, actualSendCount);
    }

    [TestMethod]
    public void RequestLoginCode_InvalidStoredEmail_LogsSingleDiagnostic()
    {
        ConfigureStoredAccount(emailAddress: MalformedEmail);
        int expectedLogCount = 1;

        _auditedService.RequestLoginCode(Username, Password);
        int actualLogCount = _logger.Entries.Count;

        Assert.AreEqual(expectedLogCount, actualLogCount);
    }

    [TestMethod]
    public void RequestLoginCode_InvalidStoredEmail_LogsAccountAndFieldAsError()
    {
        ConfigureStoredAccount(emailAddress: MalformedEmail);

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
        LoginAccount account = ConfigureStoredAccount(emailAddress: MalformedEmail);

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
        ConfigureStoredAccount(emailAddress: email);
        SessionStatus expectedStatus = SessionStatus.InvalidVerificationCode;

        SessionResult<AuthenticatedSession> actualResult =
            _auditedService.CompleteLogin(Username, VerificationCode);

        Assert.AreEqual(expectedStatus, actualResult.Status);
    }

    [TestMethod]
    public void CompleteLogin_InvalidStoredEmail_DoesNotConsumeVerificationCode()
    {
        ConfigureStoredAccount(emailAddress: MalformedEmail);
        int expectedVerificationCount = 0;

        _auditedService.CompleteLogin(Username, VerificationCode);
        int actualVerificationCount = VerificationCodes.VerificationCallCount;

        Assert.AreEqual(expectedVerificationCount, actualVerificationCount);
    }

    [TestMethod]
    public void CompleteLogin_EmailCorruptedDuringVerification_LogsStoredFieldError()
    {
        ConfigureStoredAccount();
        VerificationCodes.OnVerificationAttempt =
            () => ConfigureStoredAccount(emailAddress: MalformedEmail);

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
        const string ExpectedRecipient = "player@example.com";
        ConfigureStoredAccount(emailAddress: "  player@example.com  ");

        _auditedService.RequestLoginCode(Username, Password);
        string? actualRecipient = EmailSender.LastRecipientAddress;

        Assert.AreEqual(ExpectedRecipient, actualRecipient);
    }

    [TestMethod]
    [DataRow(0L)]
    [DataRow(-1L)]
    public void RequestLoginCode_InvalidStoredAccountId_ReturnsInvalidCredentials(long accountId)
    {
        ConfigureStoredAccount(accountId: accountId);
        SessionStatus expectedStatus = SessionStatus.InvalidCredentials;

        SessionResult<IssuedVerificationCode> actualResult =
            _auditedService.RequestLoginCode(Username, Password);

        Assert.AreEqual(expectedStatus, actualResult.Status);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("a")]
    [DataRow(MalformedUsername)]
    public void RequestLoginCode_InvalidStoredUsername_ReturnsInvalidCredentials(string? username)
    {
        ConfigureStoredAccount(username: username);
        SessionStatus expectedStatus = SessionStatus.InvalidCredentials;

        SessionResult<IssuedVerificationCode> actualResult =
            _auditedService.RequestLoginCode(EmailAddress, Password);

        Assert.AreEqual(expectedStatus, actualResult.Status);
    }

    [TestMethod]
    public void RequestLoginCode_StoredUsernameTooLong_ReturnsInvalidCredentials()
    {
        string username = new string('P', UsernamePolicy.MaximumLength + 1);
        ConfigureStoredAccount(username: username);
        SessionStatus expectedStatus = SessionStatus.InvalidCredentials;

        SessionResult<IssuedVerificationCode> actualResult =
            _auditedService.RequestLoginCode(EmailAddress, Password);

        Assert.AreEqual(expectedStatus, actualResult.Status);
    }

    [TestMethod]
    [DataRow(0L, Username)]
    [DataRow(AccountId, MalformedUsername)]
    public void RequestLoginCode_InvalidStoredIdentity_DoesNotSendEmail(
        long accountId, string username)
    {
        ConfigureStoredAccount(accountId, username);
        int expectedSendCount = 0;

        _auditedService.RequestLoginCode(EmailAddress, Password);
        int actualSendCount = EmailSender.SendCallCount;

        Assert.AreEqual(expectedSendCount, actualSendCount);
    }

    [TestMethod]
    [DataRow(0L, Username)]
    [DataRow(AccountId, MalformedUsername)]
    public void RequestLoginCode_InvalidStoredIdentity_DoesNotSaveVerificationCode(
        long accountId, string username)
    {
        ConfigureStoredAccount(accountId, username);
        int expectedSaveCount = 0;

        _auditedService.RequestLoginCode(EmailAddress, Password);
        int actualSaveCount = VerificationCodes.SaveCallCount;

        Assert.AreEqual(expectedSaveCount, actualSaveCount);
    }

    [TestMethod]
    [DataRow(0L, MalformedUsername, nameof(LoginAccount.AccountId))]
    [DataRow(AccountId, MalformedUsername, nameof(LoginAccount.Username))]
    public void RequestLoginCode_InvalidStoredIdentity_LogsFirstInvalidFieldOnce(
        long accountId, string username, string expectedField)
    {
        ConfigureStoredAccount(accountId, username, MalformedEmail);

        _auditedService.RequestLoginCode(EmailAddress, Password);
        string actualDiagnostic = _logger.Entries.Single().Message;

        Assert.Contains("Field: " + expectedField, actualDiagnostic);
    }

    [TestMethod]
    [DataRow(0L, Username)]
    [DataRow(AccountId, MalformedUsername)]
    public void CompleteLogin_InvalidStoredIdentity_ReturnsInvalidVerificationCode(
        long accountId, string username)
    {
        ConfigureStoredAccount(accountId, username);
        SessionStatus expectedStatus = SessionStatus.InvalidVerificationCode;

        SessionResult<AuthenticatedSession> actualResult =
            _auditedService.CompleteLogin(EmailAddress, VerificationCode);

        Assert.AreEqual(expectedStatus, actualResult.Status);
    }

    [TestMethod]
    [DataRow(0L, Username, nameof(LoginAccount.AccountId))]
    [DataRow(AccountId, MalformedUsername, nameof(LoginAccount.Username))]
    public void CompleteLogin_IdentityCorruptedDuringVerification_LogsInvalidField(
        long accountId, string username, string expectedField)
    {
        ConfigureStoredAccount();
        VerificationCodes.OnVerificationAttempt =
            () => ConfigureStoredAccount(accountId, username);

        _auditedService.CompleteLogin(EmailAddress, VerificationCode);
        string actualDiagnostic = _logger.Entries.Single().Message;

        Assert.Contains("Field: " + expectedField, actualDiagnostic);
    }

    [TestMethod]
    public void RequestLoginCode_InvalidStoredUsername_OmitsPrivateValues()
    {
        LoginAccount account = ConfigureStoredAccount(username: MalformedUsername);

        _auditedService.RequestLoginCode(EmailAddress, Password);
        bool actualContainsPrivateValues = _logger.Entries.Any(entry =>
            entry.Message.Contains(MalformedUsername)
            || entry.Message.Contains(EmailAddress)
            || entry.Message.Contains(Password)
            || entry.Message.Contains(account.PasswordHash));

        Assert.IsFalse(actualContainsPrivateValues);
    }

    [TestMethod]
    public void RequestLoginCode_StoredUsernameAtMaximumLength_AcceptsIdentity()
    {
        string username = new string('P', UsernamePolicy.MaximumLength);
        ConfigureStoredAccount(username: username);
        SessionStatus expectedStatus = SessionStatus.Success;

        SessionResult<IssuedVerificationCode> actualResult =
            _auditedService.RequestLoginCode(EmailAddress, Password);

        Assert.AreEqual(expectedStatus, actualResult.Status);
    }

    private LoginAccount ConfigureStoredAccount(
        long accountId = AccountId,
        string? username = Username,
        string? emailAddress = EmailAddress)
    {
        LoginAccount original = CreateLoginAccount();
        LoginAccount account = new LoginAccount(
            accountId, username!, emailAddress!, original.PasswordHash,
            original.StatusCode, original.PreferredLocaleCode);
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(account);
        return account;
    }
}
