using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Verification;
using ReversiGameSystem.Server.Host;
using ReversiGameSystem.Server.Persistence.Mail;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests.Host;

[TestClass]
[TestCategory("Unit")]
public sealed class EmailDeliveryTests
{
    private const string RecipientAddress = "player@example.com";
    private const string Subject = "Verification";
    private const string Body = "Test email";
    private static readonly TimeSpan CompletionTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan UnconfirmedDeliveryTimeout = TimeSpan.FromMilliseconds(100);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void Send_FullQueue_RejectsAdditionalMessage()
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        for (int index = 0; index < EmailDeliveryBuffer.MaximumPendingMessages; index++)
        {
            EnqueueEmail(queue, CreateEmail());
        }
        Action enqueue = () => EnqueueEmail(queue, CreateEmail());

        Assert.Throws<InvalidOperationException>(enqueue);
    }

    [TestMethod]
    public void Delivery_ProviderAcceptsMessage_DoesNotSendAgain()
    {
        EmailSenderStub sender = new EmailSenderStub();

        int actualAttempts = CompleteDelivery(sender);

        Assert.AreEqual(1, actualAttempts);
    }

    [TestMethod]
    public void Delivery_TemporaryFailure_RetriesOnce()
    {
        EmailSenderStub sender = new EmailSenderStub { FailuresRemaining = 1 };

        int actualAttempts = CompleteDelivery(sender);

        Assert.AreEqual(2, actualAttempts);
    }

    [TestMethod]
    public void Delivery_TemporaryFailure_EventuallyReceivesProviderAcceptance()
    {
        EmailSenderStub sender = new EmailSenderStub { FailuresRemaining = 1 };

        CompleteDelivery(sender);
        bool actualWasAccepted = sender.WasAccepted;

        Assert.IsTrue(actualWasAccepted);
    }

    [TestMethod]
    public void Delivery_Retries_PreserveOriginalMessage()
    {
        EmailSenderStub sender = new EmailSenderStub { FailuresRemaining = 1 };

        CompleteDelivery(sender);
        bool actualPreservedMessage = sender.HasPreservedMessage;

        Assert.IsTrue(actualPreservedMessage);
    }

    [TestMethod]
    public void Delivery_RepeatedTemporaryFailure_StopsAfterTwoAttempts()
    {
        EmailSenderStub sender = new EmailSenderStub { FailuresRemaining = int.MaxValue };

        int actualAttempts = CompleteDelivery(sender);

        Assert.AreEqual(2, actualAttempts);
    }

    [TestMethod]
    public void Delivery_PermanentFailure_DoesNotRetry()
    {
        EmailSenderStub sender = new EmailSenderStub
        {
            Failure = new InvalidOperationException("Invalid delivery configuration.")
        };

        int actualAttempts = CompleteDelivery(sender);

        Assert.AreEqual(1, actualAttempts);
    }

    [TestMethod]
    public void Delivery_ExpiredCode_DoesNotContactProvider()
    {
        EmailSenderStub sender = new EmailSenderStub();
        DateTime expiresAtUtc = new UtcClockStub().UtcNow;

        int actualAttempts = CompleteDelivery(sender, expiresAtUtc);

        Assert.AreEqual(0, actualAttempts);
    }

    [TestMethod]
    public void Delivery_ExpiryDuringRetry_DoesNotSendExpiredCode()
    {
        UtcClockStub clock = new UtcClockStub();
        EmailSenderStub sender = new EmailSenderStub { FailuresRemaining = 1, Clock = clock };

        int actualAttempts = CompleteDelivery(sender, clock.UtcNow.AddMinutes(1), clock);

        Assert.AreEqual(1, actualAttempts);
    }

    [TestMethod]
    public void Delivery_ConcurrentRequests_UsesTwoDeliverySlots()
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();
        using BlockingEmailSenderStub sender = new BlockingEmailSenderStub();
        using EmailDeliveryWorker worker = new EmailDeliveryWorker(
            queue, sender, new UtcClockStub(), logger);
        EnqueueEmail(queue, CreateEmail());
        EnqueueEmail(queue, CreateEmail());
        EnqueueEmail(queue, CreateEmail());
        int actualActiveDeliveries;
        try
        {
            if (!sender.BothDeliveriesStarted.Wait(
                CompletionTimeout, TestContext.CancellationToken))
            {
                throw new TimeoutException("The concurrent deliveries did not start.");
            }
            actualActiveDeliveries = sender.ActiveDeliveries;
        }
        finally
        {
            sender.ReleaseDeliveries.Set();
        }

        Assert.AreEqual(2, actualActiveDeliveries);
    }

    [TestMethod]
    public void ReserveDelivery_UnconfirmedEmails_CountTowardCapacity()
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        List<IEmailDelivery> reservations = new List<IEmailDelivery>();
        try
        {
            for (int index = 0; index < EmailDeliveryBuffer.MaximumPendingMessages; index++)
            {
                reservations.Add(queue.ReserveDelivery(CreateEmail()));
            }
            Action reserveAnother = () => queue.ReserveDelivery(CreateEmail());

            Assert.Throws<InvalidOperationException>(reserveAnother);
        }
        finally
        {
            foreach (IEmailDelivery reservation in reservations)
            {
                reservation.Dispose();
            }
        }
    }

    [TestMethod]
    public void ReserveDelivery_DisposedTwice_ReleasesOnlyOneSlot()
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        IEmailDelivery reservation = queue.ReserveDelivery(CreateEmail());
        reservation.Dispose();
        reservation.Dispose();
        for (int index = 0; index < EmailDeliveryBuffer.MaximumPendingMessages; index++)
        {
            EnqueueEmail(queue, CreateEmail());
        }
        Action enqueueAnother = () => EnqueueEmail(queue, CreateEmail());

        Assert.Throws<InvalidOperationException>(enqueueAnother);
    }

    [TestMethod]
    public void ConfirmDelivery_AlreadyConfirmed_RejectsDuplicatePublication()
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        using IEmailDelivery reservation = queue.ReserveDelivery(CreateEmail());
        reservation.ConfirmDelivery();
        Action confirmAgain = reservation.ConfirmDelivery;

        Assert.Throws<InvalidOperationException>(confirmAgain);
    }

    [TestMethod]
    public void ConfirmDelivery_CancelledReservation_RejectsPublication()
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        IEmailDelivery reservation = queue.ReserveDelivery(CreateEmail());
        reservation.Dispose();
        Action confirm = reservation.ConfirmDelivery;

        Assert.Throws<ObjectDisposedException>(confirm);
    }

    [TestMethod]
    public void TakeNextEmail_UnconfirmedReservation_DoesNotExposeEmail()
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        using IEmailDelivery reservation = queue.ReserveDelivery(CreateEmail());
        using CancellationTokenSource deadline = new CancellationTokenSource(
            UnconfirmedDeliveryTimeout);
        Action consume = () => queue.TakeNextEmail(deadline.Token);

        Assert.Throws<OperationCanceledException>(consume);
    }

    [TestMethod]
    public void IssueVerificationCode_RepositoryFailure_ReleasesReservedCapacity()
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        VerificationCodeRepositoryStub repository = new VerificationCodeRepositoryStub
        {
            SaveFailure = new InvalidOperationException("The database is unavailable.")
        };
        VerificationCodeService service = CreateVerificationService(queue, repository);
        try
        {
            service.IssueVerificationCode(VerificationIdentity.ForLogin(42, RecipientAddress));
            throw new AssertFailedException("The database failure did not propagate.");
        }
        catch (InvalidOperationException)
        {
            for (int index = 0; index < EmailDeliveryBuffer.MaximumPendingMessages; index++)
            {
                EnqueueEmail(queue, CreateEmail());
            }
        }
        Action enqueueAnother = () => EnqueueEmail(queue, CreateEmail());

        Assert.Throws<InvalidOperationException>(enqueueAnother);
    }

    [TestMethod]
    public void IssueVerificationCode_FullQueue_DoesNotSaveNewCode()
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        VerificationCodeRepositoryStub repository = new VerificationCodeRepositoryStub();
        VerificationCodeService service = CreateVerificationService(queue, repository);
        for (int index = 0; index < EmailDeliveryBuffer.MaximumPendingMessages; index++)
        {
            EnqueueEmail(queue, CreateEmail());
        }
        int actualSaveCount;
        try
        {
            service.IssueVerificationCode(VerificationIdentity.ForLogin(42, RecipientAddress));
            throw new AssertFailedException("The full queue did not reject the request.");
        }
        catch (InvalidOperationException)
        {
            actualSaveCount = repository.SaveCallCount;
        }

        Assert.AreEqual(0, actualSaveCount);
    }

    [TestMethod]
    public void Dispose_IdleWorker_RecordsSingleShutdown()
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();
        using EmailDeliveryWorker worker = new EmailDeliveryWorker(
            queue, new EmailSenderStub(), new UtcClockStub(), logger);
        int expectedLogCount = 1;

        worker.Dispose();
        int actualLogCount = logger.Messages.Count;

        Assert.AreEqual(expectedLogCount, actualLogCount);
    }

    [TestMethod]
    public void Dispose_IdleWorker_DoesNotRecordCancellationException()
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();
        using EmailDeliveryWorker worker = new EmailDeliveryWorker(
            queue, new EmailSenderStub(), new UtcClockStub(), logger);
        int expectedFailureCount = 0;

        worker.Dispose();
        int actualFailureCount = logger.Exceptions.Count;

        Assert.AreEqual(expectedFailureCount, actualFailureCount);
    }

    [TestMethod]
    public void Dispose_IdleWorker_RecordsInformationSeverity()
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();
        using EmailDeliveryWorker worker = new EmailDeliveryWorker(
            queue, new EmailSenderStub(), new UtcClockStub(), logger);
        LogLevel expectedLevel = LogLevel.Information;

        worker.Dispose();
        LogLevel actualLevel = logger.Levels.ToArray()[0];

        Assert.AreEqual(expectedLevel, actualLevel);
    }

    [TestMethod]
    public void Dispose_CalledTwice_DoesNotRepeatShutdownLog()
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();
        using EmailDeliveryWorker worker = new EmailDeliveryWorker(
            queue, new EmailSenderStub(), new UtcClockStub(), logger);
        worker.Dispose();
        int expectedLogCount = logger.Messages.Count;

        worker.Dispose();
        int actualLogCount = logger.Messages.Count;

        Assert.AreEqual(expectedLogCount, actualLogCount);
    }

    private static VerificationCodeService CreateVerificationService(
        EmailDeliveryBuffer queue, VerificationCodeRepositoryStub repository)
    {
        const int DigestKeyLength = 32;
        TemplatedEmailSender emailSender = new TemplatedEmailSender(
            new HtmlEmailTemplateRenderer(), queue);
        return new VerificationCodeService(new VerificationCodeProtector(
            new byte[DigestKeyLength]), repository, emailSender, new UtcClockStub());
    }

    [TestMethod]
    public void Delivery_ProviderFailure_PassesOriginalExceptionToLogger()
    {
        InvalidOperationException expectedFailure =
            new InvalidOperationException("Provider failure.");
        EmailSenderStub sender = new EmailSenderStub { Failure = expectedFailure };
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();
        using (EmailDeliveryWorker worker = new EmailDeliveryWorker(
            queue, sender, new UtcClockStub(), logger))
        {
            EnqueueEmail(queue, CreateEmail());
            if (!logger.Finished.Wait(CompletionTimeout, TestContext.CancellationToken))
            {
                throw new TimeoutException("The delivery failure was not recorded.");
            }
        }

        Assert.Contains(expectedFailure, logger.Exceptions);
    }

    [TestMethod]
    public void Delivery_RetryLoggerFailure_DoesNotPreventProviderAcceptance()
    {
        EmailSenderStub sender = new EmailSenderStub { FailuresRemaining = 1 };
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        using EmailDeliveryLoggerStub logger =
            new EmailDeliveryLoggerStub { FailNextWarning = true };
        using (EmailDeliveryWorker worker = new EmailDeliveryWorker(
            queue, sender, new UtcClockStub(), logger))
        {
            EnqueueEmail(queue, CreateEmail());
            if (!logger.Finished.Wait(CompletionTimeout, TestContext.CancellationToken))
            {
                throw new TimeoutException("The retry did not complete.");
            }
        }

        Assert.IsTrue(sender.WasAccepted);
    }

    [TestMethod]
    public void Delivery_QueueFailure_RecordsCriticalFailureAtWorkerBoundary()
    {
        EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        queue.Dispose();
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();
        using (EmailDeliveryWorker worker = new EmailDeliveryWorker(
            queue, new EmailSenderStub(), new UtcClockStub(), logger))
        {
            if (!logger.Finished.Wait(CompletionTimeout, TestContext.CancellationToken))
            {
                throw new TimeoutException("The queue failure was not recorded.");
            }
        }

        Assert.Contains(LogLevel.Critical, logger.Levels);
    }

    [TestMethod]
    public void Delivery_ConfirmedMessage_UsesOriginalCorrelationInLogs()
    {
        const string CorrelationId = "fde969a5-dbf8-40ef-9f69-058d598807ab";
        string expectedMessage = "Email accepted by provider. CorrelationId: " + CorrelationId;
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();
        using (EmailDeliveryWorker worker = new EmailDeliveryWorker(
            queue, new EmailSenderStub(), new UtcClockStub(), logger))
        {
            EmailMessage message = new EmailMessage(
                RecipientAddress, Subject, Body, correlationId: CorrelationId);
            EnqueueEmail(queue, message);
            if (!logger.Finished.Wait(CompletionTimeout, TestContext.CancellationToken))
            {
                throw new TimeoutException("The provider acceptance was not recorded.");
            }
        }

        Assert.Contains(expectedMessage, logger.Messages);
    }

    [TestMethod]
    public void Delivery_FatalFailure_RecordsCriticalSeverity()
    {
        EmailSenderStub sender = new EmailSenderStub
        {
            Failure = new OutOfMemoryException("Simulated fatal provider failure.")
        };
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();

        CompleteFatalDelivery(sender, logger);

        Assert.Contains(LogLevel.Critical, logger.Levels);
    }

    [TestMethod]
    public void Delivery_SmtpAuthenticationFailure_RecordsCriticalSeverity()
    {
        EmailSenderStub sender = new EmailSenderStub
        {
            Failure = new AuthenticationException("private-smtp-credential")
        };
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();
        using (EmailDeliveryWorker worker = new EmailDeliveryWorker(
            queue, sender, new UtcClockStub(), logger))
        {
            EnqueueEmail(queue, CreateEmail());
            if (!logger.Finished.Wait(CompletionTimeout, TestContext.CancellationToken))
            {
                throw new TimeoutException("The authentication failure was not recorded.");
            }
        }

        Assert.Contains(LogLevel.Critical, logger.Levels);
    }

    [TestMethod]
    public void Delivery_SmtpRecipientRejected_RecordsErrorSeverity()
    {
        EmailSenderStub sender = new EmailSenderStub
        {
            Failure = new SmtpCommandException(
                SmtpErrorCode.RecipientNotAccepted,
                SmtpStatusCode.MailboxUnavailable,
                "private-recipient")
        };
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();
        using (EmailDeliveryWorker worker = new EmailDeliveryWorker(
            queue, sender, new UtcClockStub(), logger))
        {
            EnqueueEmail(queue, CreateEmail());
            if (!logger.Finished.Wait(CompletionTimeout, TestContext.CancellationToken))
            {
                throw new TimeoutException("The SMTP command failure was not recorded.");
            }
        }

        Assert.Contains(LogLevel.Error, logger.Levels);
    }

    [TestMethod]
    public void Delivery_SmtpProtocolFailureDuringAuthentication_RecordsCriticalSeverity()
    {
        SmtpProtocolException failure = new SmtpProtocolException("private-auth-error");
        FailureContext.SetDiagnosticValueIfWritable(
            failure, FailureContext.SmtpFailureStageKey, SmtpFailureStage.Authenticate);
        EmailSenderStub sender = new EmailSenderStub { Failure = failure };
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();
        using (EmailDeliveryWorker worker = new EmailDeliveryWorker(
            queue, sender, new UtcClockStub(), logger))
        {
            EnqueueEmail(queue, CreateEmail());
            if (!logger.Finished.Wait(CompletionTimeout, TestContext.CancellationToken))
            {
                throw new TimeoutException("The SMTP protocol failure was not recorded.");
            }
        }

        Assert.Contains(LogLevel.Critical, logger.Levels);
    }

    [TestMethod]
    public void Dispose_FaultedWorker_PropagatesOriginalFatalFailure()
    {
        OutOfMemoryException expectedFailure =
            new OutOfMemoryException("Simulated fatal provider failure.");
        EmailSenderStub sender = new EmailSenderStub { Failure = expectedFailure };
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();

        AggregateException actualFailure = CompleteFatalDelivery(sender, logger);

        Assert.AreSame(expectedFailure, actualFailure.InnerException);
    }

    [TestMethod]
    public void Dispose_FaultedWorker_ReleasesCancellationWaitHandle()
    {
        EmailSenderStub sender = new EmailSenderStub
        {
            Failure = new OutOfMemoryException("Simulated fatal provider failure.")
        };
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();
        WaitHandle? shutdownHandle = null;

        CompleteFatalDelivery(sender, logger, CaptureShutdownHandle);
        bool actualHandleClosed = shutdownHandle?.SafeWaitHandle.IsClosed
            ?? throw new InvalidOperationException("The cancellation handle was not captured.");

        Assert.IsTrue(actualHandleClosed);

        void CaptureShutdownHandle(EmailDeliveryWorker worker)
        {
            const string ShutdownSourceFieldName = "_shutdown";
            FieldInfo sourceField = typeof(EmailDeliveryWorker).GetField(
                ShutdownSourceFieldName, BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("The cancellation source was not found.");
            CancellationTokenSource source = sourceField.GetValue(worker) as CancellationTokenSource
                ?? throw new InvalidOperationException("The cancellation source is unavailable.");
            shutdownHandle = source.Token.WaitHandle;
        }
    }

    [TestMethod]
    public void Delivery_ProviderAcceptsMessage_MarksStatusAsSent()
    {
        UtcClockStub clock = new UtcClockStub();
        EmailDeliveryStore store = new EmailDeliveryStore(clock);
        EmailMessage message = CreateEmail(clock.UtcNow.AddMinutes(5));
        EmailDeliveryStatus expectedStatus = EmailDeliveryStatus.Sent;

        CompleteTrackedDelivery(new EmailSenderStub(), message, store, clock);
        EmailDeliveryStatus actualStatus = store.GetStatus(message.CorrelationId);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public void Delivery_RepeatedTemporaryFailure_MarksStatusAsFailed()
    {
        UtcClockStub clock = new UtcClockStub();
        EmailDeliveryStore store = new EmailDeliveryStore(clock);
        EmailMessage message = CreateEmail(clock.UtcNow.AddMinutes(5));
        EmailSenderStub sender = new EmailSenderStub { FailuresRemaining = int.MaxValue };
        EmailDeliveryStatus expectedStatus = EmailDeliveryStatus.Failed;

        CompleteTrackedDelivery(sender, message, store, clock);
        EmailDeliveryStatus actualStatus = store.GetStatus(message.CorrelationId);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public void Delivery_ExpiredCode_MarksStatusAsFailed()
    {
        UtcClockStub clock = new UtcClockStub();
        EmailDeliveryStore store = new EmailDeliveryStore(clock);
        EmailMessage message = CreateEmail(clock.UtcNow);
        EmailDeliveryStatus expectedStatus = EmailDeliveryStatus.Failed;

        CompleteTrackedDelivery(new EmailSenderStub(), message, store, clock);
        EmailDeliveryStatus actualStatus = store.GetStatus(message.CorrelationId);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public void Delivery_UntrackedEmail_DoesNotRecordStatusInStore()
    {
        UtcClockStub clock = new UtcClockStub();
        EmailDeliveryStore store = new EmailDeliveryStore(clock);
        EmailMessage message = new EmailMessage(
            RecipientAddress,
            Subject,
            Body,
            expiresAtUtc: clock.UtcNow.AddMinutes(5),
            isDeliveryStatusTracked: false);
        EmailDeliveryStatus expectedStatus = EmailDeliveryStatus.Unknown;

        CompleteTrackedDelivery(new EmailSenderStub(), message, store, clock);
        EmailDeliveryStatus actualStatus = store.GetStatus(message.CorrelationId);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    private static void CompleteTrackedDelivery(
        EmailSenderStub sender,
        EmailMessage message,
        EmailDeliveryStore store,
        UtcClockStub clock)
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer(store);
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();
        using (EmailDeliveryWorker worker = new EmailDeliveryWorker(
            queue, sender, clock, logger, store))
        {
            EnqueueEmail(queue, message);
            if (!logger.Finished.Wait(CompletionTimeout))
            {
                throw new TimeoutException("The email worker did not finish delivery.");
            }
        }
    }

    private static AggregateException CompleteFatalDelivery(
        EmailSenderStub sender, EmailDeliveryLoggerStub logger,
        Action<EmailDeliveryWorker>? inspectBeforeDispatch = null)
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        using EmailDeliveryWorker worker = new EmailDeliveryWorker(
            queue, sender, new UtcClockStub(), logger);
        inspectBeforeDispatch?.Invoke(worker);
        EnqueueEmail(queue, CreateEmail());
        if (!logger.Finished.Wait(CompletionTimeout))
        {
            throw new TimeoutException("The fatal failure was not recorded.");
        }
        AggregateException actualFailure;
        try
        {
            worker.Dispose();
            throw new AssertFailedException("The fatal failure was not propagated.");
        }
        catch (AggregateException exception)
        {
            actualFailure = exception;
        }
        return actualFailure;
    }

    private static int CompleteDelivery(
        EmailSenderStub sender, DateTime? expiresAtUtc = null, UtcClockStub? clock = null)
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        using EmailDeliveryLoggerStub logger = new EmailDeliveryLoggerStub();
        using (EmailDeliveryWorker worker = new EmailDeliveryWorker(
            queue, sender, clock ?? new UtcClockStub(), logger))
        {
            EnqueueEmail(queue, CreateEmail(expiresAtUtc));
            if (!logger.Finished.Wait(CompletionTimeout))
            {
                throw new TimeoutException("The email worker did not finish delivery.");
            }
        }
        return sender.Attempts;
    }

    private static void EnqueueEmail(EmailDeliveryBuffer queue, EmailMessage message)
    {
        using IEmailDelivery reservation = queue.ReserveDelivery(message);
        reservation.ConfirmDelivery();
    }

    private static EmailMessage CreateEmail(DateTime? expiresAtUtc = null)
    {
        return new EmailMessage(RecipientAddress, Subject, Body, expiresAtUtc: expiresAtUtc);
    }

    private sealed class EmailSenderStub : IEmailSender
    {
        private EmailMessage? _firstMessage;
        internal int Attempts { get; private set; }
        internal bool WasAccepted { get; private set; }
        internal bool HasPreservedMessage { get; private set; } = true;
        internal int FailuresRemaining { get; set; }
        internal Exception? Failure { get; set; }
        internal UtcClockStub? Clock { get; set; }

        public void Send(EmailMessage message)
        {
            Attempts++;
            if (_firstMessage != null && !ReferenceEquals(_firstMessage, message))
            {
                HasPreservedMessage = false;
            }
            _firstMessage = message;
            if (Failure != null)
            {
                throw Failure;
            }
            if (FailuresRemaining > 0)
            {
                FailuresRemaining--;
                if (Clock != null)
                {
                    Clock.UtcNow = Clock.UtcNow.AddMinutes(2);
                }
                throw new TimeoutException("The provider did not reply.");
            }
            WasAccepted = true;
        }
    }

    private sealed class BlockingEmailSenderStub : IEmailSender, IDisposable
    {
        private int _activeDeliveries;
        internal CountdownEvent BothDeliveriesStarted { get; } = new CountdownEvent(2);
        internal ManualResetEventSlim ReleaseDeliveries { get; } = new ManualResetEventSlim();
        internal int ActiveDeliveries
        {
            get
            {
                return Volatile.Read(ref _activeDeliveries);
            }
        }

        public void Send(EmailMessage message)
        {
            int activeDeliveries = Interlocked.Increment(ref _activeDeliveries);
            try
            {
                if (activeDeliveries <= BothDeliveriesStarted.InitialCount
                    && !BothDeliveriesStarted.IsSet)
                {
                    BothDeliveriesStarted.Signal();
                }
                if (!ReleaseDeliveries.Wait(CompletionTimeout))
                {
                    throw new TimeoutException("The test did not release delivery.");
                }
            }
            finally
            {
                Interlocked.Decrement(ref _activeDeliveries);
            }
        }

        public void Dispose()
        {
            BothDeliveriesStarted.Dispose();
            ReleaseDeliveries.Dispose();
        }
    }

    private sealed class EmailDeliveryLoggerStub : ILogger<EmailDeliveryWorker>, IDisposable
    {
        internal ManualResetEventSlim Finished { get; } = new ManualResetEventSlim();
        internal ConcurrentQueue<Exception> Exceptions { get; } = new ConcurrentQueue<Exception>();
        internal ConcurrentQueue<string> Messages { get; } = new ConcurrentQueue<string>();
        internal ConcurrentQueue<LogLevel> Levels { get; } = new ConcurrentQueue<LogLevel>();
        internal bool FailNextWarning { get; set; }

        public IDisposable BeginScope<TState>(TState state) where TState : notnull
        {
            return Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance.BeginScope(state);
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            string text = formatter(state, exception);
            Messages.Enqueue(text);
            Levels.Enqueue(logLevel);
            if (exception != null)
            {
                Exceptions.Enqueue(exception);
            }
            if (logLevel == LogLevel.Warning && FailNextWarning)
            {
                FailNextWarning = false;
                throw new IOException("The diagnostic output is unavailable.");
            }
            if (logLevel >= LogLevel.Error
                || text.StartsWith("Email accepted", StringComparison.Ordinal)
                || text.StartsWith("An expired email", StringComparison.Ordinal))
            {
                Finished.Set();
            }
        }

        public void Dispose()
        {
            Finished.Dispose();
        }
    }
}
