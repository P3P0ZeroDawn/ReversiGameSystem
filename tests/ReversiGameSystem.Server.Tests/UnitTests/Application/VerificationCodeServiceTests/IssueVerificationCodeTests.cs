using System;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Verification;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.VerificationCodeServiceTests;

[TestClass]
[TestCategory("Unit")]
public sealed class IssueVerificationCodeTests : VerificationCodeServiceTestBase
{
    [TestMethod]
    public void IssueVerificationCode_StoredTimeZone_PassesZoneToEmailRenderer()
    {
        VerificationIdentity identity = VerificationIdentity.ForLogin(
            42, "player@example.com", "es-MX", "Central Standard Time (Mexico)");

        Service.IssueVerificationCode(identity);

        Assert.AreEqual("Central Standard Time (Mexico)",
            EmailSender.LastTemplateValues!["TimeZoneId"]);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("Unknown-Time-Zone")]
    public void IssueVerificationCode_UnavailableTimeZone_PassesValueForEmailFallback(
        string? timeZoneId)
    {
        VerificationIdentity identity = VerificationIdentity.ForLogin(
            42, "player@example.com", "en-US", timeZoneId);

        Service.IssueVerificationCode(identity);

        Assert.AreEqual(timeZoneId ?? string.Empty, EmailSender.LastTemplateValues!["TimeZoneId"]);
    }

    [TestMethod]
    public void IssueVerificationCode_StoredTimeZone_KeepsExpirationUtc()
    {
        VerificationIdentity identity = VerificationIdentity.ForLogin(
            42, "player@example.com", "es-MX", "Central Standard Time (Mexico)");
        DateTime expectedExpirationUtc = Clock.UtcNow.AddMinutes(5);

        IssuedVerificationCode code = Service.IssueVerificationCode(identity);

        Assert.AreEqual(expectedExpirationUtc, code.ExpiresAtUtc);
    }

    [TestMethod]
    public void IssueVerificationCode_NullIdentity_ThrowsArgumentNullException()
    {
        Action action = () => Service.IssueVerificationCode(null!);

        Assert.Throws<ArgumentNullException>(action);
    }

    [TestMethod]
    public void IssueVerificationCode_ValidIdentity_ReturnsFiveMinuteExpiration()
    {
        VerificationIdentity identity = CreateLoginIdentity();
        DateTime expectedExpirationUtc = Clock.UtcNow.AddMinutes(5);

        IssuedVerificationCode actualIssued = Service.IssueVerificationCode(identity);

        Assert.AreEqual(expectedExpirationUtc, actualIssued.ExpiresAtUtc);
    }

    [TestMethod]
    public void IssueVerificationCode_LoginPurpose_SendsLoginTemplate()
    {
        VerificationIdentity identity = VerificationIdentity.ForLogin(42, "player@example.com");
        string expectedTemplateName = EmailTemplateNames.VerificationLogin;

        Service.IssueVerificationCode(identity);

        Assert.AreEqual(expectedTemplateName, EmailSender.LastTemplateName);
    }

    [TestMethod]
    public void IssueVerificationCode_RegistrationPurpose_SendsRegistrationTemplate()
    {
        VerificationIdentity identity = VerificationIdentity.ForRegistration(
            "PlayerOne",
            "player@example.com");
        string expectedTemplateName = EmailTemplateNames.VerificationRegistration;

        Service.IssueVerificationCode(identity);

        Assert.AreEqual(expectedTemplateName, EmailSender.LastTemplateName);
    }

    [TestMethod]
    public void IssueVerificationCode_PasswordResetPurpose_SendsPasswordResetTemplate()
    {
        VerificationIdentity identity = VerificationIdentity.ForPasswordReset(
            42,
            "player@example.com");
        string expectedTemplateName = EmailTemplateNames.VerificationPasswordReset;

        Service.IssueVerificationCode(identity);

        Assert.AreEqual(expectedTemplateName, EmailSender.LastTemplateName);
    }

    [TestMethod]
    public void IssueVerificationCode_ValidIdentity_DeliversSixDigitCodeMatchingSavedDigest()
    {
        VerificationIdentity identity = CreateLoginIdentity();

        Service.IssueVerificationCode(identity);
        string deliveredCode = EmailSender.LastTemplateValues!["VerificationCode"];
        byte[] expectedDigest = Protector.ComputeCodeDigest(identity.Key, deliveredCode);

        bool actualIsSixDigits = Regex.IsMatch(deliveredCode, @"^\d{6}$");
        bool actualDigestMatches = Repository.LastSavedCode!.Digest.SequenceEqual(expectedDigest);

        Assert.IsTrue(actualIsSixDigits);
        Assert.IsTrue(actualDigestMatches);
    }

    [TestMethod]
    public void IssueVerificationCode_SaveFailure_DoesNotRequestEmail()
    {
        VerificationIdentity identity = CreateLoginIdentity();
        Repository.SaveFailure = new InvalidOperationException("The code could not be saved.");
        int actualEmailRequests;
        try
        {
            Service.IssueVerificationCode(identity);
            throw new AssertFailedException("The repository failure was not propagated.");
        }
        catch (InvalidOperationException)
        {
            actualEmailRequests = EmailSender.SendCallCount;
        }

        Assert.AreEqual(0, actualEmailRequests);
    }

    [TestMethod]
    public void IssueVerificationCode_EmailQueueRejects_PropagatesFailure()
    {
        VerificationIdentity identity = CreateLoginIdentity();
        EmailSender.Failure = new TimeoutException("SMTP timeout.");
        Action action = () => Service.IssueVerificationCode(identity);

        Assert.Throws<TimeoutException>(action);
    }

    [TestMethod]
    public void IssueVerificationCode_PasswordResetPurpose_OmitsEmailCorrelationId()
    {
        VerificationIdentity identity = VerificationIdentity.ForPasswordReset(
            42,
            "player@example.com");
        string? expectedCorrelationId = null;

        IssuedVerificationCode actualIssued = Service.IssueVerificationCode(identity);
        string? actualCorrelationId = actualIssued.EmailCorrelationId;

        Assert.AreEqual(expectedCorrelationId, actualCorrelationId);
    }

    [TestMethod]
    public void FindActiveCode_WithoutMemoryReference_ReturnsNullEmailCorrelationId()
    {
        VerificationIdentity identity = CreateLoginIdentity();
        Service.IssueVerificationCode(identity);
        VerificationCodeService restartedService = new VerificationCodeService(
            Protector,
            Repository,
            EmailSender,
            Clock);
        string? expectedCorrelationId = null;

        StoredVerificationCode activeCode = restartedService.FindActiveCode(identity);
        string? actualCorrelationId = activeCode.EmailCorrelationId;

        Assert.AreEqual(expectedCorrelationId, actualCorrelationId);
    }
}
