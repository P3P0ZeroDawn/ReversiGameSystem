using System;
using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Verification;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.SessionApplicationServiceTests;

[TestClass]
[TestCategory("Unit")]
public sealed class SessionAuditLoggingTests : SessionApplicationServiceTestBase
{
    [TestMethod]
    public void RequestLoginCode_FailedEmailReplacement_LogsPreviousFailure()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        RecordingLogger<SessionApplicationService> logger =
            new RecordingLogger<SessionApplicationService>();
        SessionApplicationService auditedService = CreateAuditedService(logger);
        IssuedVerificationCode original = auditedService.RequestLoginCode(
            "PlayerOne", "Password1!").Value!;
        EmailDeliveries.MarkFailed(original.EmailCorrelationId!);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);

        auditedService.RequestLoginCode("PlayerOne", "Password1!");
        string logText = string.Join(Environment.NewLine,
            logger.Entries.Select(entry => entry.Message));

        Assert.Contains("PreviousEmailStatus: Failed", logText);
    }

    [TestMethod]
    public void RequestLoginCode_ReplacementIssued_LogsNewEmailReference()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        RecordingLogger<SessionApplicationService> logger =
            new RecordingLogger<SessionApplicationService>();
        SessionApplicationService auditedService = CreateAuditedService(logger);
        IssuedVerificationCode original = auditedService.RequestLoginCode(
            "PlayerOne", "Password1!").Value!;
        EmailDeliveries.MarkFailed(original.EmailCorrelationId!);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);

        IssuedVerificationCode replacement = auditedService.RequestLoginCode(
            "PlayerOne", "Password1!").Value!;
        string logText = string.Join(Environment.NewLine,
            logger.Entries.Select(entry => entry.Message));

        Assert.Contains("EmailCorrelationId: " + replacement.EmailCorrelationId, logText);
    }

    [TestMethod]
    public void RequestLoginCode_ValidCredentials_LogsInformationWithAccountId()
    {
        const string Password = "SecretPassword1!";
        LoginAccount account = CreateLoginAccount(accountId: 77, password: Password);
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(account);
        RecordingLogger<SessionApplicationService> logger =
            new RecordingLogger<SessionApplicationService>();
        SessionApplicationService auditedService = CreateAuditedService(logger);
        bool expectedLogged = true;

        auditedService.RequestLoginCode(account.EmailAddress, Password);
        bool actualLogged = logger.Entries.Any(entry =>
            entry.Level == LogLevel.Information
            && entry.Message.Contains("77")
            && entry.Message.Contains("Login verification code issued"));

        Assert.AreEqual(expectedLogged, actualLogged);
    }

    [TestMethod]
    public void RequestLoginCode_ValidCredentials_OmitsPasswordAndRawEmailFromLogs()
    {
        const string Password = "SecretPassword1!";
        LoginAccount account = CreateLoginAccount(accountId: 77, password: Password);
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(account);
        RecordingLogger<SessionApplicationService> logger =
            new RecordingLogger<SessionApplicationService>();
        SessionApplicationService auditedService = CreateAuditedService(logger);
        bool expectedContainsSecrets = false;

        auditedService.RequestLoginCode(account.EmailAddress, Password);
        bool actualContainsSecrets = logger.Entries.Any(entry =>
            entry.Message.Contains(Password)
            || entry.Message.Contains(account.EmailAddress));

        Assert.AreEqual(expectedContainsSecrets, actualContainsSecrets);
    }

    [TestMethod]
    public void RequestLoginCode_InvalidCredentials_LogsWarningWithReason()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(AccountStatus.AccountNotFound);
        RecordingLogger<SessionApplicationService> logger =
            new RecordingLogger<SessionApplicationService>();
        SessionApplicationService auditedService = CreateAuditedService(logger);
        bool expectedLogged = true;

        auditedService.RequestLoginCode("unknown.user@example.com", "WrongPass1!");
        bool actualLogged = logger.Entries.Any(entry =>
            entry.Level == LogLevel.Warning
            && entry.Message.Contains("Login code request rejected: InvalidCredentials."));

        Assert.AreEqual(expectedLogged, actualLogged);
    }

    [TestMethod]
    [DataRow("unknown.user@example.com")]
    [DataRow("UnknownPlayer")]
    public void RequestLoginCode_InvalidCredentials_OmitsIdentifierAndPasswordFromLogs(
        string loginIdentifier)
    {
        const string Password = "WrongPass1!";
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(AccountStatus.AccountNotFound);
        RecordingLogger<SessionApplicationService> logger =
            new RecordingLogger<SessionApplicationService>();
        SessionApplicationService auditedService = CreateAuditedService(logger);
        bool expectedContainsSecrets = false;

        auditedService.RequestLoginCode(loginIdentifier, Password);
        bool actualContainsSecrets = logger.Entries.Any(entry =>
            entry.Message.Contains(loginIdentifier)
            || entry.Message.Contains(Password));

        Assert.AreEqual(expectedContainsSecrets, actualContainsSecrets);
    }

    [TestMethod]
    [DataRow("unknown.user@example.com")]
    [DataRow("UnknownPlayer")]
    public void CompleteLogin_UnknownAccount_OmitsIdentifierAndCodeFromLogs(string loginIdentifier)
    {
        const string VerificationCode = "654321";
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(AccountStatus.AccountNotFound);
        RecordingLogger<SessionApplicationService> logger =
            new RecordingLogger<SessionApplicationService>();
        SessionApplicationService auditedService = CreateAuditedService(logger);
        bool expectedContainsSecrets = false;

        auditedService.CompleteLogin(loginIdentifier, VerificationCode);
        bool actualContainsSecrets = logger.Entries.Any(entry =>
            entry.Message.Contains(loginIdentifier)
            || entry.Message.Contains(VerificationCode));

        Assert.AreEqual(expectedContainsSecrets, actualContainsSecrets);
    }

    [TestMethod]
    public void CompleteLogin_ValidCode_LogsInformationWithAccountId()
    {
        LoginAccount account = CreateLoginAccount(accountId: 77);
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(account);
        VerificationCodes.VerificationResult = VerificationStatus.Accepted;
        RecordingLogger<SessionApplicationService> logger =
            new RecordingLogger<SessionApplicationService>();
        SessionApplicationService auditedService = CreateAuditedService(logger);
        bool expectedLogged = true;

        auditedService.CompleteLogin(account.EmailAddress, "654321");
        bool actualLogged = logger.Entries.Any(entry =>
            entry.Level == LogLevel.Information
            && entry.Message.Contains("77")
            && entry.Message.Contains("Authenticated session opened")
            && entry.Message.Contains("initial expiration at"));

        Assert.AreEqual(expectedLogged, actualLogged);
    }

    [TestMethod]
    public void CompleteLogin_ValidCode_OmitsCodeTokenAndEmailFromLogs()
    {
        const string VerificationCode = "654321";
        LoginAccount account = CreateLoginAccount(accountId: 77);
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(account);
        VerificationCodes.VerificationResult = VerificationStatus.Accepted;
        RecordingLogger<SessionApplicationService> logger =
            new RecordingLogger<SessionApplicationService>();
        SessionApplicationService auditedService = CreateAuditedService(logger);
        bool expectedContainsSecrets = false;

        SessionResult<AuthenticatedSession> result = auditedService.CompleteLogin(
            account.EmailAddress,
            VerificationCode);
        string sessionToken = result.Value!.SessionToken;
        bool actualContainsSecrets = logger.Entries.Any(entry =>
            entry.Message.Contains(VerificationCode)
            || entry.Message.Contains(sessionToken)
            || entry.Message.Contains(account.EmailAddress));

        Assert.AreEqual(expectedContainsSecrets, actualContainsSecrets);
    }

    [TestMethod]
    public void CloseSession_AuthenticatedSession_LogsInformationWithAccountId()
    {
        const string SessionToken = "auth-token-77";
        RecordingLogger<SessionStore> storeLogger = new RecordingLogger<SessionStore>();
        SessionStore auditedStore = new SessionStore(Clock, storeLogger);
        auditedStore.TryAddAuthenticated(new AuthenticatedSession(
            SessionToken,
            77,
            "PlayerOne",
            "player@example.com",
            "en-US",
            Clock.UtcNow.AddHours(1)));
        SessionApplicationService auditedService = CreateAuditedService(
            new RecordingLogger<SessionApplicationService>(),
            auditedStore);
        bool expectedLogged = true;

        auditedService.CloseSession(SessionToken);
        bool actualLogged = storeLogger.Entries.Any(entry =>
            entry.Level == LogLevel.Information
            && entry.Message.Contains("77")
            && entry.Message.Contains("Authenticated session closed")
            && !entry.Message.Contains(SessionToken));

        Assert.AreEqual(expectedLogged, actualLogged);
    }

    [TestMethod]
    public void RemoveExpiredSessions_BeforeExpiration_LogsNothing()
    {
        RecordingLogger<SessionStore> storeLogger = new RecordingLogger<SessionStore>();
        SessionStore auditedStore = new SessionStore(
            Clock,
            TimeSpan.FromMinutes(10),
            storeLogger);
        auditedStore.TryReserveGuest(new GuestSession(
            "guest-token-1",
            "Guest-GuestOne",
            Clock.UtcNow.AddMinutes(10)));
        int expectedLogCount = 0;

        auditedStore.RemoveExpiredSessions();
        int actualLogCount = storeLogger.Entries.Count;

        Assert.AreEqual(expectedLogCount, actualLogCount);
    }

    [TestMethod]
    public void RemoveExpiredSessions_AfterExpiration_LogsInformationWithGuestNameWithoutToken()
    {
        const string GuestToken = "guest-token-1";
        RecordingLogger<SessionStore> storeLogger = new RecordingLogger<SessionStore>();
        SessionStore auditedStore = new SessionStore(
            Clock,
            TimeSpan.FromMinutes(10),
            storeLogger);
        auditedStore.TryReserveGuest(new GuestSession(
            GuestToken,
            "Guest-GuestOne",
            Clock.UtcNow.AddMinutes(10)));
        Clock.UtcNow = Clock.UtcNow.AddMinutes(11);
        bool expectedLogged = true;

        auditedStore.RemoveExpiredSessions();
        bool actualLogged = storeLogger.Entries.Any(entry =>
            entry.Level == LogLevel.Information
            && entry.Message.Contains("Guest-GuestOne")
            && !entry.Message.Contains(GuestToken));

        Assert.AreEqual(expectedLogged, actualLogged);
    }

    [TestMethod]
    public void OpenGuestSession_ValidName_LogsInitialExpiration()
    {
        RecordingLogger<SessionApplicationService> logger =
            new RecordingLogger<SessionApplicationService>();
        SessionApplicationService auditedService = CreateAuditedService(logger);

        auditedService.OpenGuestSession("GuestPlayer");
        bool actualLogged = logger.Entries.Any(entry =>
            entry.Level == LogLevel.Information
            && entry.Message.Contains("Guest session opened")
            && entry.Message.Contains("initial expiration at"));

        Assert.IsTrue(actualLogged);
    }

    [TestMethod]
    [DataRow("INVALID_TEST_HASH")]
    [DataRow("PBKDF2-SHA256$100000$invalid-base64!$invalid-base64!")]
    public void RequestLoginCode_MalformedHash_LogsAccountDataError(string malformedHash)
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(new LoginAccount(
            42, "PlayerOne", "player@example.com", malformedHash, "ACTIVE", "en-US"));
        RecordingLogger<SessionApplicationService> logger =
            new RecordingLogger<SessionApplicationService>();
        SessionApplicationService auditedService = CreateAuditedService(logger);

        auditedService.RequestLoginCode("PlayerOne", "Password1!");
        bool actualLogged = logger.Entries.Any(entry => entry.Level == LogLevel.Error
            && entry.Message.Contains("stored password hash is malformed")
            && entry.Message.Contains("AccountId: 42. Field: PasswordHash."));

        Assert.IsTrue(actualLogged);
    }

    [TestMethod]
    public void RequestLoginCode_MalformedHash_OmitsStoredHashAndPassword()
    {
        const string MalformedHash = "PRIVATE_INVALID_HASH";
        const string Password = "Password1!";
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(new LoginAccount(
            42, "PlayerOne", "player@example.com", MalformedHash, "ACTIVE", "en-US"));
        RecordingLogger<SessionApplicationService> logger =
            new RecordingLogger<SessionApplicationService>();
        SessionApplicationService auditedService = CreateAuditedService(logger);

        auditedService.RequestLoginCode("PlayerOne", Password);
        bool actualExposed = logger.Entries.Any(entry => entry.Message.Contains(MalformedHash)
            || entry.Message.Contains(Password) || entry.Message.Contains("player@example.com"));

        Assert.IsFalse(actualExposed);
    }

    [TestMethod]
    public void RequestLoginCode_WrongPassword_LogsCredentialWarning()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        RecordingLogger<SessionApplicationService> logger =
            new RecordingLogger<SessionApplicationService>();
        SessionApplicationService auditedService = CreateAuditedService(logger);

        auditedService.RequestLoginCode("PlayerOne", "WrongPassword1!");
        RecordedLogEntry actualEntry = logger.Entries.Single();

        Assert.AreEqual(LogLevel.Warning, actualEntry.Level);
    }

    private SessionApplicationService CreateAuditedService(
        RecordingLogger<SessionApplicationService> serviceLogger,
        SessionStore? store = null)
    {
        return new SessionApplicationService(
            Accounts,
            VerificationService,
            store ?? Sessions,
            serviceLogger,
            new LoginAttemptLimiter(Clock), EmailDeliveries);
    }
}
