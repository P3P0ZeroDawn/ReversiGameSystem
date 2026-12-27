using System;

namespace ReversiGameSystem.Server.Application.Common;

public interface IEmailDelivery : IDisposable
{
    public string CorrelationId { get; }

    public void ConfirmDelivery();
}

public interface IEmailDeliveryReservationSource
{
    public IEmailDelivery ReserveDelivery(EmailMessage message);
}
