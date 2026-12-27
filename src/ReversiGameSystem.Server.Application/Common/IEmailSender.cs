using System;

namespace ReversiGameSystem.Server.Application.Common;

public sealed class EmailMessage
{
    public EmailMessage(
        string recipientAddress,
        string subject,
        string body,
        bool isHtml = false,
        DateTime? expiresAtUtc = null,
        string? correlationId = null,
        bool isDeliveryStatusTracked = true)
    {
        if (string.IsNullOrWhiteSpace(recipientAddress))
        {
            throw new ArgumentException(
                "A recipient email address is required.",
                nameof(recipientAddress));
        }

        if (string.IsNullOrWhiteSpace(subject))
        {
            throw new ArgumentException(
                "An email subject is required.",
                nameof(subject));
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            throw new ArgumentException(
                "An email body is required.",
                nameof(body));
        }

        string suppliedCorrelationId = correlationId ?? Guid.NewGuid().ToString("D");
        if (!Guid.TryParse(suppliedCorrelationId, out Guid parsedCorrelationId))
        {
            throw new ArgumentException("A valid correlation identifier is required.",
                nameof(correlationId));
        }
        CorrelationId = parsedCorrelationId.ToString("D");
        RecipientAddress = recipientAddress;
        Subject = subject;
        Body = body;
        IsHtml = isHtml;
        IsDeliveryStatusTracked = isDeliveryStatusTracked;
        ExpiresAtUtc = expiresAtUtc;
    }

    public string RecipientAddress { get; }

    public string Subject { get; }

    public string Body { get; }

    public bool IsHtml { get; }

    public bool IsDeliveryStatusTracked { get; }

    public DateTime? ExpiresAtUtc { get; }

    public string CorrelationId { get; }
}

public interface IEmailSender
{
    public void Send(EmailMessage message);
}
