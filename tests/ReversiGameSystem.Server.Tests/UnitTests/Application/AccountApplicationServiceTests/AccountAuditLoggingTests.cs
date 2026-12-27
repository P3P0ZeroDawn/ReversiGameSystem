using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Verification;
using ReversiGameSystem.Server.Tests.TestDoubles;
using AppPlayerProfileService =
    ReversiGameSystem.Server.Application.Players.PlayerProfileApplicationService;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.AccountApplicationServiceTests;

[TestClass]
[TestCategory("Unit")]
public sealed class AccountAuditLoggingTests : AccountApplicationServiceTestBase
{
    [TestMethod]
    [DataRow(AccountStatus.EmailUnavailable)]
    [DataRow(AccountStatus.UsernameUnavailable)]
    public void RequestRegistrationCode_ReservedIdentity_LogsSingleSafeDiagnostic(
        AccountStatus status)
    {
        Accounts.CheckRegistrationAvailabilityResult = status;
        RecordingLogger<AccountApplicationService> logger =
            new RecordingLogger<AccountApplicationService>();
        AccountApplicationService service = CreateAuditedAccountService(logger);
        string expectedMessage = "Registration code request rejected for p***@example.com: "
            + status + ". No verification code was issued or email queued.";

        service.RequestRegistrationCode("PlayerOne", "player@example.com");

        Assert.AreEqual(expectedMessage, logger.Entries.Single().Message);
    }

    [TestMethod]
    [DataRow(AccountStatus.EmailUnavailable)]
    [DataRow(AccountStatus.UsernameUnavailable)]
    public void RequestRegistrationCode_ReservedIdentity_LogsWarning(AccountStatus status)
    {
        Accounts.CheckRegistrationAvailabilityResult = status;
        RecordingLogger<AccountApplicationService> logger =
            new RecordingLogger<AccountApplicationService>();
        AccountApplicationService service = CreateAuditedAccountService(logger);

        service.RequestRegistrationCode("PlayerOne", "player@example.com");

        Assert.AreEqual(LogLevel.Warning, logger.Entries.Single().Level);
    }

    [TestMethod]
    public void CompleteRegistration_ValidCode_LogsInformationWithAccountIdAndMaskedEmail()
    {
        Accounts.CreateAccountResult = new AccountResult<long>(88);
        VerificationCodes.VerificationResult = VerificationStatus.Accepted;
        RecordingLogger<AccountApplicationService> logger =
            new RecordingLogger<AccountApplicationService>();
        AccountApplicationService auditedService = CreateAuditedAccountService(logger);
        NewAccountRegistration registration = new NewAccountRegistration(
            "123456",
            "NewPlayer",
            "new.player@example.com",
            "StrongPassword1!",
            "en-US",
            null);
        bool expectedLogged = true;

        auditedService.CompleteRegistration(registration);
        bool actualLogged = logger.Entries.Any(entry =>
            entry.Level == LogLevel.Information
            && entry.Message.Contains("88")
            && entry.Message.Contains("n***@example.com"));

        Assert.AreEqual(expectedLogged, actualLogged);
    }

    [TestMethod]
    public void CompleteRegistration_ValidCode_OmitsRawEmailPasswordAndCodeFromLogs()
    {
        const string Password = "StrongPassword1!";
        const string Code = "123456";
        const string RawEmail = "new.player@example.com";
        Accounts.CreateAccountResult = new AccountResult<long>(88);
        VerificationCodes.VerificationResult = VerificationStatus.Accepted;
        RecordingLogger<AccountApplicationService> logger =
            new RecordingLogger<AccountApplicationService>();
        AccountApplicationService auditedService = CreateAuditedAccountService(logger);
        NewAccountRegistration registration = new NewAccountRegistration(
            Code,
            "NewPlayer",
            RawEmail,
            Password,
            "en-US",
            null);
        bool expectedContainsSecrets = false;

        auditedService.CompleteRegistration(registration);
        bool actualContainsSecrets = logger.Entries.Any(entry =>
            entry.Message.Contains(RawEmail)
            || entry.Message.Contains(Password)
            || entry.Message.Contains(Code));

        Assert.AreEqual(expectedContainsSecrets, actualContainsSecrets);
    }

    [TestMethod]
    public void ChangePassword_IncorrectCurrentPassword_LogsWarningWithAccountIdAndReason()
    {
        const string Token = "auth-token-99";
        LoginAccount account = CreateLoginAccount(accountId: 99, password: "CurrentPassword1!");
        Accounts.FindByIdResult = new AccountResult<LoginAccount>(account);
        AddAuthenticatedSession(Token, 99, "player@example.com");
        RecordingLogger<AccountApplicationService> logger =
            new RecordingLogger<AccountApplicationService>();
        AccountApplicationService auditedService = CreateAuditedAccountService(logger);
        bool expectedLogged = true;

        auditedService.ChangePassword(Token, "WrongPassword1!", "NewPassword1!");
        bool actualLogged = logger.Entries.Any(entry =>
            entry.Level == LogLevel.Warning
            && entry.Message.Contains("99")
            && entry.Message.Contains("IncorrectCurrentPassword"));

        Assert.AreEqual(expectedLogged, actualLogged);
    }

    [TestMethod]
    public void ChangePassword_IncorrectCurrentPassword_OmitsPasswordsAndTokenFromLogs()
    {
        const string WrongPassword = "WrongPassword1!";
        const string NewPassword = "NewPassword1!";
        const string Token = "auth-token-99";
        LoginAccount account = CreateLoginAccount(accountId: 99, password: "CurrentPassword1!");
        Accounts.FindByIdResult = new AccountResult<LoginAccount>(account);
        AddAuthenticatedSession(Token, 99, "player@example.com");
        RecordingLogger<AccountApplicationService> logger =
            new RecordingLogger<AccountApplicationService>();
        AccountApplicationService auditedService = CreateAuditedAccountService(logger);
        bool expectedContainsSecrets = false;

        auditedService.ChangePassword(Token, WrongPassword, NewPassword);
        bool actualContainsSecrets = logger.Entries.Any(entry =>
            entry.Message.Contains(WrongPassword)
            || entry.Message.Contains(NewPassword)
            || entry.Message.Contains(Token));

        Assert.AreEqual(expectedContainsSecrets, actualContainsSecrets);
    }

    [TestMethod]
    public void RequestPasswordResetCode_ValidEmail_LogsInformationWithoutRawEmail()
    {
        LoginAccount account = CreateLoginAccount(accountId: 55);
        Accounts.FindByEmailResult = new AccountResult<LoginAccount>(account);
        RecordingLogger<AccountApplicationService> logger =
            new RecordingLogger<AccountApplicationService>();
        AccountApplicationService auditedService = CreateAuditedAccountService(logger);
        bool expectedLogged = true;

        auditedService.RequestPasswordResetCode(account.EmailAddress);
        bool actualLogged = logger.Entries.Any(entry =>
            entry.Level == LogLevel.Information
            && entry.Message.Contains("Password reset code issued for account 55")
            && !entry.Message.Contains(account.EmailAddress));

        Assert.AreEqual(expectedLogged, actualLogged);
    }

    [TestMethod]
    public void ResetPassword_ValidCode_LogsInformationWithoutSecrets()
    {
        const string NewPassword = "UpdatedPassword1!";
        const string Code = "654321";
        LoginAccount account = CreateLoginAccount(accountId: 55);
        Accounts.FindByEmailResult = new AccountResult<LoginAccount>(account);
        VerificationCodes.VerificationResult = VerificationStatus.Accepted;
        RecordingLogger<AccountApplicationService> logger =
            new RecordingLogger<AccountApplicationService>();
        AccountApplicationService auditedService = CreateAuditedAccountService(logger);
        bool expectedLogged = true;

        auditedService.ResetPassword(account.EmailAddress, Code, NewPassword);
        bool actualLogged = logger.Entries.Any(entry =>
            entry.Level == LogLevel.Information
            && entry.Message.Contains("Password reset completed for account 55")
            && !entry.Message.Contains(NewPassword)
            && !entry.Message.Contains(Code)
            && !entry.Message.Contains(account.EmailAddress));

        Assert.AreEqual(expectedLogged, actualLogged);
    }

    [TestMethod]
    public void DeactivateAccount_ValidPassword_LogsInformationWithoutPasswordOrToken()
    {
        const string Password = "CurrentPassword1!";
        const string Token = "auth-token-55";
        LoginAccount account = CreateLoginAccount(accountId: 55, password: Password);
        Accounts.FindByIdResult = new AccountResult<LoginAccount>(account);
        AddAuthenticatedSession(Token, 55, account.EmailAddress);
        RecordingLogger<AccountApplicationService> logger =
            new RecordingLogger<AccountApplicationService>();
        AccountApplicationService auditedService = CreateAuditedAccountService(logger);
        bool expectedLogged = true;

        auditedService.DeactivateAccount(Token, Password);
        bool actualLogged = logger.Entries.Any(entry =>
            entry.Level == LogLevel.Information
            && entry.Message.Contains("Account 55 deactivated")
            && !entry.Message.Contains(Password)
            && !entry.Message.Contains(Token));

        Assert.AreEqual(expectedLogged, actualLogged);
    }

    [TestMethod]
    public void ChangeUsername_ValidName_LogsAccountWithoutUsernameOrToken()
    {
        const string Token = "profile-token-1";
        AddAuthenticatedSession(Token, 33, "old@example.com");
        PlayerProfileRepositoryStub profiles = new PlayerProfileRepositoryStub();
        RecordingLogger<AppPlayerProfileService> logger =
            new RecordingLogger<AppPlayerProfileService>();
        AppPlayerProfileService profileService = new AppPlayerProfileService(
            Sessions,
            profiles,
            Images,
            logger);
        bool expectedLogged = true;

        profileService.ChangeUsername(Token, "NewName33");
        bool actualLogged = logger.Entries.Any(entry =>
            entry.Level == LogLevel.Information
            && entry.Message.Contains("33")
            && !entry.Message.Contains("NewName33")
            && !entry.Message.Contains(Token));

        Assert.AreEqual(expectedLogged, actualLogged);
    }

    private AccountApplicationService CreateAuditedAccountService(
        RecordingLogger<AccountApplicationService> logger)
    {
        return new AccountApplicationService(
            Accounts,
            Images,
            VerificationService,
            Sessions,
            logger);
    }

    private void AddAuthenticatedSession(string token, long accountId, string emailAddress)
    {
        Sessions.TryAddAuthenticated(new AuthenticatedSession(
            token,
            accountId,
            "PlayerOne",
            emailAddress,
            "en-US",
            Clock.UtcNow.AddHours(1)));
    }
}
