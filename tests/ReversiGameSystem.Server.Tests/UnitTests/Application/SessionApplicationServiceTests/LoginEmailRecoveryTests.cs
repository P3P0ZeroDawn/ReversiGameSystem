using System;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Verification;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.SessionApplicationServiceTests;

[TestClass]
[TestCategory("Unit")]
public sealed class LoginEmailRecoveryTests : SessionApplicationServiceTestBase
{
    private const string Username = "PlayerOne";
    private const string Password = "Password1!";
    private const int ExpectedReplacementEmailCount = 2;

    [TestInitialize]
    public void SetUpLoginAccount()
    {
        Accounts.FindByLoginResult = new AccountResult<LoginAccount>(CreateLoginAccount());
    }

    [TestMethod]
    [DataRow(EmailDeliveryStatus.Pending)]
    [DataRow(EmailDeliveryStatus.Sent)]
    public void RequestLoginCode_TrackedEmail_ReusesOriginalReference(EmailDeliveryStatus status)
    {
        IssuedVerificationCode original = Service.RequestLoginCode(Username, Password).Value!;
        if (status == EmailDeliveryStatus.Sent)
        {
            EmailDeliveries.MarkSent(original.EmailCorrelationId!);
        }
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);

        IssuedVerificationCode resumed = Service.RequestLoginCode(Username, Password).Value!;

        Assert.AreEqual(original.EmailCorrelationId, resumed.EmailCorrelationId);
    }

    [TestMethod]
    public void RequestLoginCode_FailedEmailWithinIssuanceWindow_ReturnsRateLimitExceeded()
    {
        IssuedVerificationCode original = Service.RequestLoginCode(Username, Password).Value!;
        EmailDeliveries.MarkFailed(original.EmailCorrelationId!);

        SessionResult<IssuedVerificationCode> result = Service.RequestLoginCode(Username, Password);

        Assert.AreEqual(SessionStatus.RateLimitExceeded, result.Status);
    }

    [TestMethod]
    public void RequestLoginCode_FailedEmailWithinIssuanceWindow_PreservesStoredCode()
    {
        IssuedVerificationCode original = Service.RequestLoginCode(Username, Password).Value!;
        PendingVerificationCode originalCode = VerificationCodes.LastSavedCode!;
        EmailDeliveries.MarkFailed(original.EmailCorrelationId!);

        Service.RequestLoginCode(Username, Password);

        Assert.AreSame(originalCode, VerificationCodes.LastSavedCode);
    }

    [TestMethod]
    public void RequestLoginCode_FailedEmailAfterIssuanceWindow_QueuesReplacement()
    {
        IssuedVerificationCode original = Service.RequestLoginCode(Username, Password).Value!;
        EmailDeliveries.MarkFailed(original.EmailCorrelationId!);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);

        Service.RequestLoginCode(Username, Password);

        Assert.AreEqual(ExpectedReplacementEmailCount, EmailSender.SendCallCount);
    }

    [TestMethod]
    public void RequestLoginCode_FailedEmailAfterIssuanceWindow_ReplacesStoredCode()
    {
        IssuedVerificationCode original = Service.RequestLoginCode(Username, Password).Value!;
        PendingVerificationCode originalCode = VerificationCodes.LastSavedCode!;
        EmailDeliveries.MarkFailed(original.EmailCorrelationId!);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);

        Service.RequestLoginCode(Username, Password);

        Assert.AreNotSame(originalCode, VerificationCodes.LastSavedCode);
    }

    [TestMethod]
    public void RequestLoginCode_FailedEmailReplacement_ReturnsNewReference()
    {
        IssuedVerificationCode original = Service.RequestLoginCode(Username, Password).Value!;
        EmailDeliveries.MarkFailed(original.EmailCorrelationId!);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);

        IssuedVerificationCode replacement = Service.RequestLoginCode(Username, Password).Value!;

        Assert.AreNotEqual(original.EmailCorrelationId, replacement.EmailCorrelationId);
    }

    [TestMethod]
    public void RequestLoginCode_FailedEmailReplacement_IsNotReused()
    {
        IssuedVerificationCode original = Service.RequestLoginCode(Username, Password).Value!;
        EmailDeliveries.MarkFailed(original.EmailCorrelationId!);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);

        IssuedVerificationCode replacement = Service.RequestLoginCode(Username, Password).Value!;

        Assert.IsFalse(replacement.IsReused);
    }

    [TestMethod]
    public void RequestLoginCode_UnknownEmailAfterIssuanceWindow_QueuesReplacement()
    {
        Service.RequestLoginCode(Username, Password);
        EmailSender.Deliveries = new EmailDeliveryStore(Clock);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        SessionApplicationService restartedService = new SessionApplicationService(
            Accounts, VerificationService, Sessions,
            NullLogger<SessionApplicationService>.Instance,
            new LoginAttemptLimiter(Clock), EmailSender.Deliveries);

        restartedService.RequestLoginCode(Username, Password);

        Assert.AreEqual(ExpectedReplacementEmailCount, EmailSender.SendCallCount);
    }

    [TestMethod]
    public void RequestLoginCode_MissingReferenceAfterRestart_QueuesReplacement()
    {
        Service.RequestLoginCode(Username, Password);
        VerificationCodeService restartedVerification = new VerificationCodeService(
            new VerificationCodeProtector(new byte[32]), VerificationCodes, EmailSender, Clock);
        SessionApplicationService restartedService = new SessionApplicationService(
            Accounts, restartedVerification, Sessions,
            NullLogger<SessionApplicationService>.Instance,
            new LoginAttemptLimiter(Clock), EmailDeliveries);

        restartedService.RequestLoginCode(Username, Password);

        Assert.AreEqual(ExpectedReplacementEmailCount, EmailSender.SendCallCount);
    }

    [TestMethod]
    public void RequestLoginCode_UnknownEmailWithinIssuanceWindow_ReturnsRateLimitExceeded()
    {
        EmailSender.Deliveries = null;
        Service.RequestLoginCode(Username, Password);

        SessionResult<IssuedVerificationCode> result = Service.RequestLoginCode(Username, Password);

        Assert.AreEqual(SessionStatus.RateLimitExceeded, result.Status);
    }

    [TestMethod]
    public void RequestLoginCode_ReplacementAlsoFails_StillRespectsIssuanceLimit()
    {
        IssuedVerificationCode original = Service.RequestLoginCode(Username, Password).Value!;
        EmailDeliveries.MarkFailed(original.EmailCorrelationId!);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        IssuedVerificationCode replacement = Service.RequestLoginCode(Username, Password).Value!;
        EmailDeliveries.MarkFailed(replacement.EmailCorrelationId!);

        SessionResult<IssuedVerificationCode> result = Service.RequestLoginCode(Username, Password);

        Assert.AreEqual(SessionStatus.RateLimitExceeded, result.Status);
    }

    [TestMethod]
    public void RequestLoginCode_ReplacementReservationFails_PreservesStoredCode()
    {
        IssuedVerificationCode original = Service.RequestLoginCode(Username, Password).Value!;
        EmailDeliveries.MarkFailed(original.EmailCorrelationId!);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        LoginAccount account = CreateLoginAccount();
        VerificationIdentity identity = VerificationIdentity.ForLogin(
            account.AccountId, account.EmailAddress);
        DateTime originalExpiration = VerificationService.FindActiveCode(identity).ExpiresAtUtc;
        EmailSender.Failure = new InvalidOperationException("The email queue is full.");

        bool failureObserved = false;
        try
        {
            Service.RequestLoginCode(Username, Password);
        }
        catch (InvalidOperationException)
        {
            failureObserved = true;
        }

        Assert.AreEqual((FailureObserved: true, ExpiresAtUtc: originalExpiration),
            (FailureObserved: failureObserved,
                ExpiresAtUtc: VerificationService.FindActiveCode(identity).ExpiresAtUtc));
    }

    [TestMethod]
    public void RequestLoginCode_ReplacementSaveFails_DoesNotQueueEmail()
    {
        IssuedVerificationCode original = Service.RequestLoginCode(Username, Password).Value!;
        EmailDeliveries.MarkFailed(original.EmailCorrelationId!);
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        VerificationCodes.SaveFailure = new IOException();
        int originalEmailCount = EmailSender.SendCallCount;

        bool failureObserved = false;
        try
        {
            Service.RequestLoginCode(Username, Password);
        }
        catch (IOException)
        {
            failureObserved = true;
        }

        Assert.AreEqual((FailureObserved: true, EmailCount: originalEmailCount),
            (FailureObserved: failureObserved, EmailCount: EmailSender.SendCallCount));
    }
}
