using System;

namespace ReversiGameSystem.Server.Application.Common;

public interface IEmailDelivery : IDisposable
{
    public void ConfirmDelivery();
}

public interface IEmailDeliveryReservationSource
{
    public IEmailDelivery ReserveDelivery(EmailMessage message);
}
