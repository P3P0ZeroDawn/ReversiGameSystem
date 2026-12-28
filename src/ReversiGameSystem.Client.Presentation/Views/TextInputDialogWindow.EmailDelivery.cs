using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Verification;

namespace ReversiGameSystem.Views;

internal partial class TextInputDialogWindow
{
    private const int EmailDeliveryIntervalSeconds = 2;
    private const int EmailDeliveryCheckSeconds = 12;
    private CancellationTokenSource? _emailDeliveryCancellation;

    private async Task TrackEmailDelivery()
    {
        IssuedVerificationCode? issued = _options.ReadIssuedCode?.Invoke();
        if (issued == null || !IsVisible)
        {
            return;
        }
        Func<string, CancellationToken, Task<EmailDeliveryStatus>>? readStatus =
            _options.ReadEmailDeliveryStatus;
        if (readStatus == null || !CanTrackEmailDelivery(issued))
        {
            ShowEmailDelivery(issued,
                _options.LastEmailDeliveryStatus ?? EmailDeliveryStatus.Unknown);
            return;
        }
        TimeSpan remaining = GetEmailDeliveryCheckDuration();
        if (remaining <= TimeSpan.Zero)
        {
            ShowEmailDeliveryTimeout(issued);
            return;
        }
        dialogMessageTextBlock.Text = LocalizationManager.Instance[
            "EmailVerification_CheckingMessage"];
        using CancellationTokenSource cancellation = new CancellationTokenSource(remaining);
        _emailDeliveryCancellation = cancellation;
        try
        {
            await ReadEmailDelivery(issued, readStatus, cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            ShowEmailDeliveryTimeout(issued);
        }
        catch (Exception exception) when (RemoteCall.IsConnectionFailure(exception)
            || RemoteCall.IsDeclaredFault(exception))
        {
            ShowEmailTrackingFailure(exception);
        }
        finally
        {
            _emailDeliveryCancellation = null;
        }
    }

    private async Task ReadEmailDelivery(IssuedVerificationCode issued,
        Func<string, CancellationToken, Task<EmailDeliveryStatus>> readStatus,
        CancellationToken cancellationToken)
    {
        string emailCorrelationId = issued.EmailCorrelationId
            ?? throw new InvalidOperationException("The verification email reference is missing.");
        while (IsVisible)
        {
            EmailDeliveryStatus status = await readStatus(
                emailCorrelationId, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            _options.LastEmailDeliveryStatus = status;
            ShowEmailDelivery(issued, status);
            if (status != EmailDeliveryStatus.Pending)
            {
                return;
            }
            await Task.Delay(TimeSpan.FromSeconds(EmailDeliveryIntervalSeconds), cancellationToken);
        }
    }

    private bool CanTrackEmailDelivery(IssuedVerificationCode issued)
    {
        return !string.IsNullOrWhiteSpace(issued.EmailCorrelationId)
            && _options.LastEmailDeliveryStatus is not (EmailDeliveryStatus.Sent
                or EmailDeliveryStatus.Failed or EmailDeliveryStatus.Unknown);
    }

    private void ShowEmailDeliveryTimeout(IssuedVerificationCode issued)
    {
        if (!IsVisible)
        {
            return;
        }
        _options.LastEmailDeliveryStatus = null;
        dialogMessageTextBlock.Text = string.Format(LocalizationManager.Instance[
            "EmailVerification_TrackingTimeoutMessage"],
            LocalDateTimeFormatter.Format(issued.ExpiresAtUtc,
                CultureInfo.GetCultureInfo(LocalizationManager.Instance.CultureName)));
    }

    private TimeSpan GetEmailDeliveryCheckDuration()
    {
        DateTime now = DateTime.UtcNow;
        if (_options.EmailDeliveryCheckUntilUtc == default)
        {
            _options.EmailDeliveryCheckUntilUtc = now.AddSeconds(EmailDeliveryCheckSeconds);
        }
        return _options.EmailDeliveryCheckUntilUtc - now;
    }

    private void ShowEmailDelivery(IssuedVerificationCode issued, EmailDeliveryStatus status)
    {
        string key = status switch
        {
            EmailDeliveryStatus.Pending => issued.IsReused
                ? "EmailVerification_ReusedPendingMessage" : "EmailVerification_PendingMessage",
            EmailDeliveryStatus.Sent => issued.IsReused
                ? "EmailVerification_ReusedSentMessage" : "EmailVerification_SentMessage",
            EmailDeliveryStatus.Failed => "EmailVerification_FailedMessage",
            _ => issued.IsReused ? "EmailVerification_ReusedMessage"
                : "EmailVerification_UnknownMessage"
        };
        dialogMessageTextBlock.Text = string.Format(LocalizationManager.Instance[key],
            LocalDateTimeFormatter.Format(issued.ExpiresAtUtc,
                CultureInfo.GetCultureInfo(LocalizationManager.Instance.CultureName)));
    }

    private void ShowEmailTrackingFailure(Exception exception)
    {
        ClientRuntime.Errors.RecordFailure(exception, "GetEmailDeliveryStatus", LogLevel.Warning);
        if (IsVisible)
        {
            string key = RemoteCall.IsConnectionFailure(exception)
                ? "EmailVerification_TrackingConnectionMessage"
                : "EmailVerification_TrackingUnavailableMessage";
            dialogMessageTextBlock.Text = LocalizationManager.Instance[key];
        }
    }

    private void OnEmailDialogClosed(object? sender, EventArgs arguments)
    {
        _emailDeliveryCancellation?.Cancel();
        _codeRequestReady.TrySetResult(false);
    }
}
