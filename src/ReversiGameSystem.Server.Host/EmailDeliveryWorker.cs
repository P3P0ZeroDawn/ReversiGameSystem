using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Persistence.Mail;
using ReversiGameSystem.Server.ServiceApi;

namespace ReversiGameSystem.Server.Host;

internal sealed class EmailDeliveryWorker : IDisposable
{
    private const int MaximumConcurrentDeliveries = 2;
    private const int MaximumDeliveryAttempts = 2;
    private const int FirstTemporaryStatusCode = 400;
    private const int FirstPermanentStatusCode = 500;
    private const int AuthenticationMechanismWeakStatusCode = 534;
    private const int AuthenticationCredentialsInvalidStatusCode = 535;
    private const int MaximumExceptionInspectionDepth = 8;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);
    private readonly EmailDeliveryBuffer _emailBuffer;
    private readonly IEmailSender _sender;
    private readonly IUtcClock _clock;
    private readonly ILogger<EmailDeliveryWorker> _logger;
    private readonly EmailDeliveryStore? _emailDeliveryStore;
    private readonly CancellationTokenSource _shutdown = new CancellationTokenSource();
    private readonly Task[] _workers = new Task[MaximumConcurrentDeliveries];
    private int _disposed;

    internal EmailDeliveryWorker(
        EmailDeliveryBuffer emailBuffer,
        IEmailSender sender,
        IUtcClock clock,
        ILogger<EmailDeliveryWorker> logger,
        EmailDeliveryStore? emailDeliveryStore = null)
    {
        _emailBuffer = emailBuffer ?? throw new ArgumentNullException(nameof(emailBuffer));
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _emailDeliveryStore = emailDeliveryStore;
        for (int index = 0; index < _workers.Length; index++)
        {
            _workers[index] = Task.Factory.StartNew(
                ConsumePendingEmails, CancellationToken.None,
                TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }
        try
        {
            _shutdown.Cancel();
            Task.WaitAll(_workers, CancellationToken.None);
            RecordWorkerShutdown();
        }
        finally
        {
            _shutdown.Dispose();
        }
    }

    private void ConsumePendingEmails()
    {
        while (!_shutdown.IsCancellationRequested)
        {
            string correlationId = Guid.NewGuid().ToString("D");
            EmailMessage? currentMessage = null;
            bool hasPendingEmail = false;
            try
            {
                currentMessage = _emailBuffer.TakeNextEmail(_shutdown.Token);
                hasPendingEmail = true;
                correlationId = currentMessage.CorrelationId;
                DeliverEmail(currentMessage, correlationId);
            }
            catch (OperationCanceledException) when (_shutdown.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                if (ServiceErrorBehavior.IsFatalException(exception))
                {
                    _shutdown.Cancel();
                    RecordDeliveryFailure(exception, correlationId, LogLevel.Critical);
                    throw;
                }
                RecordTrackedOutcome(currentMessage, wasSent: false);
                LogLevel level = hasPendingEmail && !IsCriticalProviderFailure(exception)
                    ? LogLevel.Error
                    : LogLevel.Critical;
                RecordDeliveryFailure(exception, correlationId, level);
                if (!hasPendingEmail)
                {
                    break;
                }
            }
        }
    }

    private void RecordWorkerShutdown()
    {
        try
        {
            _logger.LogInformation("The email delivery worker stopped.");
        }
        catch (Exception loggingFailure)
        {
            if (ServiceErrorBehavior.IsFatalException(loggingFailure))
            {
                _shutdown.Cancel();
                throw;
            }
            FailureDiagnostics.WriteLoggerFallback(
                "The email worker shutdown logger failed.", null, loggingFailure);
        }
    }

    private void DeliverEmail(EmailMessage message, string correlationId)
    {
        for (int attempt = 1; attempt <= MaximumDeliveryAttempts; attempt++)
        {
            _shutdown.Token.ThrowIfCancellationRequested();
            if (message.ExpiresAtUtc.HasValue && message.ExpiresAtUtc.Value <= _clock.UtcNow)
            {
                RecordTrackedOutcome(message, wasSent: false);
                _logger.LogWarning("An expired email was discarded. CorrelationId: {CorrelationId}",
                    correlationId);
                return;
            }
            Exception? retryFailure = null;
            try
            {
                _sender.Send(message);
            }
            catch (Exception exception) when (
                attempt < MaximumDeliveryAttempts && IsTemporaryDeliveryFailure(exception))
            {
                retryFailure = exception;
            }
            if (retryFailure == null)
            {
                RecordTrackedOutcome(message, wasSent: true);
                _logger.LogInformation("Email accepted by provider. CorrelationId: {CorrelationId}",
                    correlationId);
                return;
            }
            RecordDeliveryFailure(retryFailure, correlationId, LogLevel.Warning);
            TimeSpan delay = TimeSpan.FromTicks(RetryDelay.Ticks * attempt);
            if (_shutdown.Token.WaitHandle.WaitOne(delay))
            {
                _shutdown.Token.ThrowIfCancellationRequested();
            }
        }
    }

    private static bool IsTemporaryDeliveryFailure(Exception exception)
    {
        if (IsAuthenticationStage(exception))
        {
            return false;
        }

        bool isTemporary;
        if (exception is SmtpCommandException commandFailure)
        {
            int statusCode = (int)commandFailure.StatusCode;
            isTemporary = statusCode >= FirstTemporaryStatusCode
                && statusCode < FirstPermanentStatusCode;
        }
        else
        {
            isTemporary = exception is IOException || exception is SocketException
                || exception is TimeoutException || exception is OperationCanceledException
                || exception is SmtpProtocolException;
        }
        return isTemporary;
    }

    private static bool IsCriticalProviderFailure(Exception exception)
    {
        Exception? current = exception;
        for (int depth = 0; current != null && depth < MaximumExceptionInspectionDepth; depth++)
        {
            if (IsCriticalProviderLeaf(current))
            {
                return true;
            }

            current = current.InnerException;
        }

        return false;
    }

    private static bool IsCriticalProviderLeaf(Exception exception)
    {
        if (IsAuthenticationStage(exception)
            || exception is MailKit.Security.AuthenticationException
            || exception is System.Security.Authentication.AuthenticationException
            || exception is SslHandshakeException)
        {
            return true;
        }

        if (exception is SmtpCommandException commandFailure)
        {
            int statusCode = (int)commandFailure.StatusCode;
            return commandFailure.StatusCode == SmtpStatusCode.AuthenticationRequired
                || statusCode == AuthenticationMechanismWeakStatusCode
                || statusCode == AuthenticationCredentialsInvalidStatusCode;
        }

        return false;
    }

    private static bool IsAuthenticationStage(Exception exception)
    {
        return exception.Data[FailureContext.SmtpFailureStageKey] is SmtpFailureStage stage
            && stage == SmtpFailureStage.Authenticate;
    }

    private void RecordTrackedOutcome(EmailMessage? message, bool wasSent)
    {
        if (message == null || !message.IsDeliveryStatusTracked || _emailDeliveryStore == null)
        {
            return;
        }

        if (wasSent)
        {
            _emailDeliveryStore.MarkSent(message.CorrelationId);
            return;
        }

        _emailDeliveryStore.MarkFailed(message.CorrelationId);
    }

    private void RecordDeliveryFailure(
        Exception exception, string correlationId, LogLevel level)
    {
        try
        {
            _logger.Log(level, exception,
                "The email delivery operation failed. CorrelationId: {CorrelationId}",
                correlationId);
        }
        catch (Exception loggingFailure)
        {
            if (ServiceErrorBehavior.IsFatalException(loggingFailure))
            {
                _shutdown.Cancel();
                throw;
            }
            FailureDiagnostics.WriteLoggerFallback(
                "The email delivery logger failed. CorrelationId: " + correlationId,
                exception, loggingFailure);
        }
    }
}
