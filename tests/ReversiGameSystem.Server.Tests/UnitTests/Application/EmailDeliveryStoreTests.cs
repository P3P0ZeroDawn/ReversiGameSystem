using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application;

[TestClass]
[TestCategory("Unit")]
public sealed class EmailDeliveryStoreTests
{
    private const string SampleCorrelationId = "fde969a5-dbf8-40ef-9f69-058d598807ab";

    [TestMethod]
    public void GetStatus_UnknownIdentifier_ReturnsUnknown()
    {
        EmailDeliveryStore store = new EmailDeliveryStore(new UtcClockStub());
        EmailDeliveryStatus expectedStatus = EmailDeliveryStatus.Unknown;

        EmailDeliveryStatus actualStatus = store.GetStatus(SampleCorrelationId);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public void MarkPending_ValidCorrelationId_ReturnsPending()
    {
        UtcClockStub clock = new UtcClockStub();
        EmailDeliveryStore store = new EmailDeliveryStore(clock);
        EmailDeliveryStatus expectedStatus = EmailDeliveryStatus.Pending;

        store.MarkPending(SampleCorrelationId, clock.UtcNow.AddMinutes(5));
        EmailDeliveryStatus actualStatus = store.GetStatus(SampleCorrelationId);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public void MarkSent_PendingRecord_UpdatesStatusToSent()
    {
        UtcClockStub clock = new UtcClockStub();
        EmailDeliveryStore store = new EmailDeliveryStore(clock);
        store.MarkPending(SampleCorrelationId, clock.UtcNow.AddMinutes(5));
        EmailDeliveryStatus expectedStatus = EmailDeliveryStatus.Sent;

        store.MarkSent(SampleCorrelationId);
        EmailDeliveryStatus actualStatus = store.GetStatus(SampleCorrelationId);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public void MarkFailed_PendingRecord_UpdatesStatusToFailed()
    {
        UtcClockStub clock = new UtcClockStub();
        EmailDeliveryStore store = new EmailDeliveryStore(clock);
        store.MarkPending(SampleCorrelationId, clock.UtcNow.AddMinutes(5));
        EmailDeliveryStatus expectedStatus = EmailDeliveryStatus.Failed;

        store.MarkFailed(SampleCorrelationId);
        EmailDeliveryStatus actualStatus = store.GetStatus(SampleCorrelationId);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public void GetStatus_ExpiredPendingRecord_ReturnsUnknown()
    {
        UtcClockStub clock = new UtcClockStub();
        EmailDeliveryStore store = new EmailDeliveryStore(clock);
        store.MarkPending(SampleCorrelationId, clock.UtcNow.AddMinutes(1));
        EmailDeliveryStatus expectedStatus = EmailDeliveryStatus.Unknown;

        clock.UtcNow = clock.UtcNow.AddMinutes(2);
        EmailDeliveryStatus actualStatus = store.GetStatus(SampleCorrelationId);

        Assert.AreEqual(expectedStatus, actualStatus);
    }
}
