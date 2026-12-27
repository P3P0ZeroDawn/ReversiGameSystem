using System;
using System.Collections.Generic;
using ReversiGameSystem.Server.Application.Common;

namespace ReversiGameSystem.Server.Persistence.Mail;

public sealed class TemplatedEmailSender : ITemplatedEmailSender
{
    private readonly HtmlEmailTemplateRenderer _templateRenderer;
    private readonly IEmailDeliveryReservationSource _deliveryReservations;
    private readonly Func<string>? _correlationIdProvider;

    public TemplatedEmailSender(
        HtmlEmailTemplateRenderer templateRenderer,
        IEmailDeliveryReservationSource deliveryReservations,
        Func<string>? correlationIdProvider = null)
    {
        _templateRenderer = templateRenderer
            ?? throw new ArgumentNullException(nameof(templateRenderer));
        _deliveryReservations = deliveryReservations
            ?? throw new ArgumentNullException(nameof(deliveryReservations));
        _correlationIdProvider = correlationIdProvider;
    }

    public void SendTemplatedEmail(
        string recipientAddress,
        string templateName,
        IReadOnlyDictionary<string, string> templateValues)
    {
        using IEmailDelivery delivery = ReserveTemplatedEmail(
            recipientAddress, templateName, templateValues);
        delivery.ConfirmDelivery();
    }

    public IEmailDelivery ReserveTemplatedEmail(
        string recipientAddress,
        string templateName,
        IReadOnlyDictionary<string, string> templateValues,
        DateTime? expiresAtUtc = null,
        bool isDeliveryStatusTracked = true)
    {
        RenderedEmailTemplate rendered = _templateRenderer.Render(templateName, templateValues);
        EmailMessage emailMessage = new EmailMessage(
            recipientAddress,
            rendered.Subject,
            rendered.HtmlBody,
            isHtml: true,
            expiresAtUtc: expiresAtUtc,
            correlationId: _correlationIdProvider?.Invoke(),
            isDeliveryStatusTracked: isDeliveryStatusTracked);
        return _deliveryReservations.ReserveDelivery(emailMessage);
    }
}
