using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Verification;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.SessionApplicationServiceTests;

[TestClass]
[TestCategory("Unit")]
public sealed class LoginRateLimitTests : SessionApplicationServiceTestBase
{
    private const int AllowedAttempts = 5;
    private const string Username = "PlayerOne";
    private const string Password = "Password1!";
    private const string Code = "000001";

    [TestMethod]
    public void RequestLoginCode_SixthRequest_ReturnsRateLimitExceeded()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            Service.RequestLoginCode(Username, Password);
        }

        SessionResult<IssuedVerificationCode> result = Service.RequestLoginCode(
            Username, Password);

        Assert.AreEqual(SessionStatus.RateLimitExceeded, result.Status);
    }

    [TestMethod]
    public void RequestLoginCode_RepeatedRequests_QueuesOnlyOneEmail()
    {
        const int expectedEmailCount = 1;
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        for (int attempt = 0; attempt <= AllowedAttempts; attempt++)
        {
            Service.RequestLoginCode(Username, Password);
        }

        Assert.AreEqual(expectedEmailCount, EmailSender.SendCallCount);
    }

    [TestMethod]
    public void RequestLoginCode_SecondRequest_ResumesWithOriginalExpiration()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        SessionResult<IssuedVerificationCode> original = Service.RequestLoginCode(
            Username, Password);

        SessionResult<IssuedVerificationCode> result = Service.RequestLoginCode(
            Username, Password);

        Assert.AreEqual(original.Value!.ExpiresAtUtc, result.Value!.ExpiresAtUtc);
    }

    [TestMethod]
    public void RequestLoginCode_ActiveCodeNearExpiry_PreservesOriginalExpiration()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        SessionResult<IssuedVerificationCode> original = Service.RequestLoginCode(
            Username, Password);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(4);

        SessionResult<IssuedVerificationCode> resumed = Service.RequestLoginCode(
            Username, Password);

        Assert.AreEqual(original.Value!.ExpiresAtUtc, resumed.Value!.ExpiresAtUtc);
    }

    [TestMethod]
    public void RequestLoginCode_ExpiredCode_IssuesReplacement()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        Service.RequestLoginCode(Username, Password);
        PendingVerificationCode? originalCode = VerificationCodes.LastSavedCode;
        Clock.UtcNow = Clock.UtcNow.AddMinutes(5);

        Service.RequestLoginCode(Username, Password);

        Assert.AreNotSame(originalCode, VerificationCodes.LastSavedCode);
    }

    [TestMethod]
    public void RequestLoginCode_ActiveCodeWithWrongPassword_DoesNotResumeLogin()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        Service.RequestLoginCode(Username, Password);

        SessionResult<IssuedVerificationCode> result = Service.RequestLoginCode(
            Username, "WrongPassword1!");

        Assert.AreEqual(SessionStatus.InvalidCredentials, result.Status);
    }

    [TestMethod]
    public void RequestLoginCode_SecondRequest_DoesNotReplaceStoredCode()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        Service.RequestLoginCode(Username, Password);
        PendingVerificationCode? originalCode = VerificationCodes.LastSavedCode;

        Service.RequestLoginCode(Username, Password);

        Assert.AreSame(originalCode, VerificationCodes.LastSavedCode);
    }

    [TestMethod]
    public void RequestLoginCode_IssuanceWindowExpired_StillPreservesActiveCode()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        Service.RequestLoginCode(Username, Password);
        PendingVerificationCode? originalCode = VerificationCodes.LastSavedCode;
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);

        Service.RequestLoginCode(Username, Password);

        Assert.AreSame(originalCode, VerificationCodes.LastSavedCode);
    }

    [TestMethod]
    public void RequestLoginCode_UncertainSave_DoesNotImmediatelyRepeatIssuance()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        VerificationCodes.SaveFailure = new IOException();
        Action requestCode = () => Service.RequestLoginCode(Username, Password);
        Assert.Throws<IOException>(requestCode);
        VerificationCodes.SaveFailure = null;

        SessionResult<IssuedVerificationCode> result = Service.RequestLoginCode(
            Username, Password);

        Assert.AreEqual(SessionStatus.RateLimitExceeded, result.Status);
    }

    [TestMethod]
    public void RequestLoginCode_FailedPassword_DoesNotReserveCodeIssuance()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        Service.RequestLoginCode(Username, "WrongPassword1!");

        SessionResult<IssuedVerificationCode> result = Service.RequestLoginCode(
            Username, Password);

        Assert.AreEqual(SessionStatus.Success, result.Status);
    }

    [TestMethod]
    public void RequestLoginCode_FailedPasswords_LimitAlsoAppliesToCorrectPassword()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            Service.RequestLoginCode(Username, "WrongPassword1!");
        }

        SessionResult<IssuedVerificationCode> result = Service.RequestLoginCode(
            Username, Password);

        Assert.AreEqual(SessionStatus.RateLimitExceeded, result.Status);
    }

    [TestMethod]
    public void RequestLoginCode_AlternatingUsernameAndEmail_UsesSameAccountLimit()
    {
        LoginAccount account = CreateLoginAccount();
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(account);
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            Service.RequestLoginCode(Username, "WrongPassword1!");
        }

        SessionResult<IssuedVerificationCode> result = Service.RequestLoginCode(
            account.EmailAddress, Password);

        Assert.AreEqual(SessionStatus.RateLimitExceeded, result.Status);
    }

    [TestMethod]
    public void RequestLoginCode_UnknownAccount_AlsoReachesRateLimit()
    {
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            Service.RequestLoginCode(Username, Password);
        }

        SessionResult<IssuedVerificationCode> result = Service.RequestLoginCode(
            Username, Password);

        Assert.AreEqual(SessionStatus.RateLimitExceeded, result.Status);
    }

    [TestMethod]
    public void RequestLoginCode_WindowExpired_AllowsNewRequest()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            Service.RequestLoginCode(Username, Password);
        }
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);

        SessionResult<IssuedVerificationCode> result = Service.RequestLoginCode(
            Username, Password);

        Assert.AreEqual(SessionStatus.Success, result.Status);
    }

    [TestMethod]
    public void CompleteLogin_SixthAttempt_DoesNotCheckAnotherCode()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        VerificationCodes.VerificationResult = VerificationStatus.Invalid;
        for (int attempt = 0; attempt <= AllowedAttempts; attempt++)
        {
            Service.CompleteLogin(Username, Code);
        }

        Assert.AreEqual(AllowedAttempts, VerificationCodes.VerificationCallCount);
    }

    [TestMethod]
    public void CompleteLogin_BlockedCodeRequest_DoesNotResetVerificationRateLimit()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        VerificationCodes.VerificationResult = VerificationStatus.Invalid;
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            Service.CompleteLogin(Username, Code);
        }
        Service.RequestLoginCode(Username, Password);

        SessionResult<AuthenticatedSession> result = Service.CompleteLogin(Username, Code);

        Assert.AreEqual(SessionStatus.RateLimitExceeded, result.Status);
    }

    [TestMethod]
    public void RequestLoginCode_VerificationLimitReached_ReturnsRateLimitExceeded()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        VerificationCodes.VerificationResult = VerificationStatus.Invalid;
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            Service.CompleteLogin(Username, Code);
        }

        SessionResult<IssuedVerificationCode> result = Service.RequestLoginCode(
            Username, Password);

        Assert.AreEqual(SessionStatus.RateLimitExceeded, result.Status);
    }

    [TestMethod]
    public void RequestLoginCode_VerificationLimitReached_DoesNotQueueAnotherEmail()
    {
        const int expectedEmailCount = 1;
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        Service.RequestLoginCode(Username, Password);
        VerificationCodes.VerificationResult = VerificationStatus.Invalid;
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            Service.CompleteLogin(Username, Code);
        }

        Service.RequestLoginCode(Username, Password);

        Assert.AreEqual(expectedEmailCount, EmailSender.SendCallCount);
    }

    [TestMethod]
    public void RequestLoginCode_SecondRequest_ReusesOriginalEmailCorrelationId()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        SessionResult<IssuedVerificationCode> original = Service.RequestLoginCode(
            Username, Password);

        SessionResult<IssuedVerificationCode> resumed = Service.RequestLoginCode(
            Username, Password);

        Assert.IsTrue(resumed.Value!.IsReused);
        Assert.AreEqual(original.Value!.EmailCorrelationId, resumed.Value!.EmailCorrelationId);
    }

    [TestMethod]
    public void RequestLoginCode_VerificationLimitReached_DoesNotReplaceStoredCode()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        Service.RequestLoginCode(Username, Password);
        PendingVerificationCode? originalCode = VerificationCodes.LastSavedCode;
        VerificationCodes.VerificationResult = VerificationStatus.Invalid;
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            Service.CompleteLogin(Username, Code);
        }

        Service.RequestLoginCode(Username, Password);

        Assert.AreSame(originalCode, VerificationCodes.LastSavedCode);
    }

    [TestMethod]
    public void CompleteLogin_CodeRequestLimitReached_AllowsVerification()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
        for (int attempt = 0; attempt <= AllowedAttempts; attempt++)
        {
            Service.RequestLoginCode(Username, Password);
        }

        SessionResult<AuthenticatedSession> result = Service.CompleteLogin(Username, Code);

        Assert.AreEqual(SessionStatus.Success, result.Status);
    }
}
