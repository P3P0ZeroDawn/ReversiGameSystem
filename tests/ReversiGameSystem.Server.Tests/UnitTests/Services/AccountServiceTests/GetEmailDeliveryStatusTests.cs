using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Verification;
using ReversiGameSystem.Server.Contracts.Accounts;
using ReversiGameSystem.Server.ServiceApi;
using ReversiGameSystem.Server.Tests.TestDoubles;
using ApplicationCommon = ReversiGameSystem.Server.Application.Common;

namespace ReversiGameSystem.Server.Tests.UnitTests.Services.AccountServiceTests;

[TestClass]
[TestCategory("Unit")]
public sealed class GetEmailDeliveryStatusTests
{
    private const string SampleCorrelationId = "fde969a5-dbf8-40ef-9f69-058d598807ab";

    [TestMethod]
    public void GetEmailDeliveryStatus_PendingCorrelationId_ReturnsPending()
    {
        UtcClockStub clock = new UtcClockStub();
        ApplicationCommon.EmailDeliveryStore store =
            new ApplicationCommon.EmailDeliveryStore(clock);
        store.MarkPending(SampleCorrelationId, clock.UtcNow.AddMinutes(5));
        AccountService service = CreateService(clock, store);
        EmailDeliveryStatus expectedStatus = EmailDeliveryStatus.Pending;

        EmailDeliveryStatus actualStatus = service.GetEmailDeliveryStatus(SampleCorrelationId);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public void GetEmailDeliveryStatus_FailedCorrelationId_ReturnsFailed()
    {
        UtcClockStub clock = new UtcClockStub();
        ApplicationCommon.EmailDeliveryStore store =
            new ApplicationCommon.EmailDeliveryStore(clock);
        store.MarkFailed(SampleCorrelationId);
        AccountService service = CreateService(clock, store);
        EmailDeliveryStatus expectedStatus = EmailDeliveryStatus.Failed;

        EmailDeliveryStatus actualStatus = service.GetEmailDeliveryStatus(SampleCorrelationId);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public void GetEmailDeliveryStatus_UppercaseCorrelationId_MatchesNormalizedRecord()
    {
        UtcClockStub clock = new UtcClockStub();
        ApplicationCommon.EmailDeliveryStore store =
            new ApplicationCommon.EmailDeliveryStore(clock);
        store.MarkFailed(SampleCorrelationId);
        AccountService service = CreateService(clock, store);
        EmailDeliveryStatus expectedStatus = EmailDeliveryStatus.Failed;

        EmailDeliveryStatus actualStatus =
            service.GetEmailDeliveryStatus(SampleCorrelationId.ToUpperInvariant());

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public void GetEmailDeliveryStatus_InvalidCorrelationId_ReturnsUnknown()
    {
        UtcClockStub clock = new UtcClockStub();
        ApplicationCommon.EmailDeliveryStore store =
            new ApplicationCommon.EmailDeliveryStore(clock);
        AccountService service = CreateService(clock, store);
        EmailDeliveryStatus expectedStatus = EmailDeliveryStatus.Unknown;

        EmailDeliveryStatus actualStatus = service.GetEmailDeliveryStatus("invalid-id");

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    private static AccountService CreateService(
        UtcClockStub clock,
        ApplicationCommon.EmailDeliveryStore store)
    {
        const int DigestKeyLength = 32;
        SessionStore sessions = new SessionStore(clock, NullLogger<SessionStore>.Instance);
        VerificationCodeService verificationCodes = new VerificationCodeService(
            new VerificationCodeProtector(new byte[DigestKeyLength]),
            new VerificationCodeRepositoryStub(),
            new TemplatedEmailSenderStub(),
            clock);
        AccountApplicationService applicationService = new AccountApplicationService(
            new AccountRepositoryStub(),
            new PlayerImageRepositoryStub(),
            verificationCodes,
            sessions,
            NullLogger<AccountApplicationService>.Instance);
        return new AccountService(applicationService, store);
    }
}
