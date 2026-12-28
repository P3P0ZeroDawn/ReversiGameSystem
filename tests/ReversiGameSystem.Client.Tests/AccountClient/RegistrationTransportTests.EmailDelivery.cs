using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Verification;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests.AccountClient;

public sealed partial class RegistrationTransportTests
{
    private const string EmailCorrelationId = "5fa47762-e210-4694-8d46-342237364209";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task RequestRegistrationCode_IssuedCode_PreservesDeliveryMetadata()
    {
        using RegistrationHost host = new RegistrationHost();
        host.Service.IssuedCode.IsReused = true;
        host.Service.IssuedCode.EmailCorrelationId = EmailCorrelationId;
        Accounts.AccountClient client = host.CreateClient();

        await client.RequestRegistrationCode("remote-player", "player@example.test");
        IssuedVerificationCode actual = client.ReadIssuedCode();

        (DateTime ExpiresAtUtc, bool IsReused, string? EmailCorrelationId) expected =
            (host.Service.IssuedCode.ExpiresAtUtc, true, EmailCorrelationId);
        Assert.AreEqual(expected,
            (actual.ExpiresAtUtc, actual.IsReused, actual.EmailCorrelationId));
    }

    [TestMethod]
    [DataRow(Proxy.EmailDeliveryStatus.Unknown, nameof(EmailDeliveryStatus.Unknown))]
    [DataRow(Proxy.EmailDeliveryStatus.Pending, nameof(EmailDeliveryStatus.Pending))]
    [DataRow(Proxy.EmailDeliveryStatus.Sent, nameof(EmailDeliveryStatus.Sent))]
    [DataRow(Proxy.EmailDeliveryStatus.Failed, nameof(EmailDeliveryStatus.Failed))]
    public async Task GetEmailDeliveryStatus_ServerStatus_PreservesMeaning(
        Proxy.EmailDeliveryStatus remoteStatus, string expected)
    {
        using RegistrationHost host = new RegistrationHost();
        host.Service.DeliveryStatus = remoteStatus;

        EmailDeliveryStatus actual = await host.CreateClient().GetEmailDeliveryStatus(
            EmailCorrelationId, TestContext.CancellationToken);

        Assert.AreEqual(expected, actual.ToString());
    }

    [TestMethod]
    public async Task GetEmailDeliveryStatus_OriginalEmail_UsesItsCorrelationId()
    {
        using RegistrationHost host = new RegistrationHost();

        await host.CreateClient().GetEmailDeliveryStatus(EmailCorrelationId,
            TestContext.CancellationToken);

        Assert.AreEqual(EmailCorrelationId, host.Service.DeliveryCorrelationId);
    }

    [TestMethod]
    public async Task GetEmailDeliveryStatus_CancelledBeforeQuery_DoesNotContactServer()
    {
        using RegistrationHost host = new RegistrationHost();
        using CancellationTokenSource cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
            host.CreateClient().GetEmailDeliveryStatus(EmailCorrelationId, cancellation.Token));
    }

    [TestMethod]
    public async Task GetEmailDeliveryStatus_CancelledDuringQuery_AbortsThePendingCall()
    {
        using RegistrationHost host = new RegistrationHost();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        using CancellationTokenSource cancellation =
            CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        TaskCompletionSource<bool> entered = new TaskCompletionSource<bool>();
        TaskCompletionSource<bool> finished = new TaskCompletionSource<bool>();
        host.Service.BeforeDeliveryReply = DelayReply;
        Task<EmailDeliveryStatus> query = host.CreateClient().GetEmailDeliveryStatus(
            EmailCorrelationId, cancellation.Token);
        try
        {
            await entered.Task;
            cancellation.Cancel();

            await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => query);
        }
        finally
        {
            release.Set();
            await finished.Task;
        }

        void DelayReply()
        {
            const int MaximumWaitSeconds = 5;
            entered.TrySetResult(true);
            try
            {
                release.Wait(TimeSpan.FromSeconds(MaximumWaitSeconds),
                    TestContext.CancellationToken);
            }
            finally
            {
                finished.TrySetResult(true);
            }
        }
    }

    [TestMethod]
    public async Task RequestRegistrationCode_OlderReply_DoesNotReplaceTheNewerCode()
    {
        const string FirstUsername = "first-player";
        const string LatestEmailCorrelationId = "f84055d8-ce72-497d-a45b-1295acb1e913";
        using RegistrationHost host = new RegistrationHost();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        TaskCompletionSource<bool> entered = new TaskCompletionSource<bool>();
        host.Service.BeforeCodeReply = DelayFirstReply;
        Accounts.AccountClient client = host.CreateClient();
        Task<Accounts.AccountStatus> first = client.RequestRegistrationCode(
            FirstUsername, "first@example.test");
        try
        {
            await entered.Task;
            host.Service.IssuedCode.EmailCorrelationId = LatestEmailCorrelationId;
            await client.RequestRegistrationCode("second-player", "second@example.test");
            host.Service.IssuedCode.EmailCorrelationId = EmailCorrelationId;
            release.Set();
            await first;

            Assert.AreEqual(LatestEmailCorrelationId, client.ReadIssuedCode().EmailCorrelationId);
        }
        finally
        {
            release.Set();
            await first;
        }

        void DelayFirstReply(string username)
        {
            const int MaximumWaitSeconds = 5;
            if (username == FirstUsername)
            {
                entered.TrySetResult(true);
                release.Wait(TimeSpan.FromSeconds(MaximumWaitSeconds),
                    TestContext.CancellationToken);
            }
        }
    }
}
