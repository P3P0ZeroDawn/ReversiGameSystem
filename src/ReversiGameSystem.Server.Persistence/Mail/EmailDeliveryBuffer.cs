using System;
using System.Collections.Concurrent;
using System.Threading;
using ReversiGameSystem.Server.Application.Common;

namespace ReversiGameSystem.Server.Persistence.Mail;

public sealed class EmailDeliveryBuffer : IEmailDeliveryReservationSource, IDisposable
{
    public const int MaximumPendingMessages = 10;
    private readonly object _queueLock = new object();
    private readonly BlockingCollection<EmailMessage> _pendingMessages =
        new BlockingCollection<EmailMessage>(MaximumPendingMessages);
    private readonly EmailDeliveryStore? _emailDeliveryStore;
    private int _availableSlots = MaximumPendingMessages;
    private bool _disposed;

    public EmailDeliveryBuffer(EmailDeliveryStore? emailDeliveryStore = null)
    {
        _emailDeliveryStore = emailDeliveryStore;
    }

    public IEmailDelivery ReserveDelivery(EmailMessage message)
    {
        if (message == null)
        {
            throw new ArgumentNullException(nameof(message));
        }
        lock (_queueLock)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(EmailDeliveryBuffer));
            }
            if (_availableSlots == 0)
            {
                throw new InvalidOperationException("The email delivery queue is full.");
            }
            _availableSlots--;
            return new EmailDeliveryReservation(this, message);
        }
    }

    public EmailMessage TakeNextEmail(CancellationToken cancellation)
    {
        EmailMessage message = _pendingMessages.Take(cancellation);
        lock (_queueLock)
        {
            _availableSlots++;
        }
        return message;
    }

    public void Dispose()
    {
        lock (_queueLock)
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            _pendingMessages.Dispose();
        }
    }

    private sealed class EmailDeliveryReservation : IEmailDelivery
    {
        private readonly EmailDeliveryBuffer _queue;
        private readonly EmailMessage _message;
        private bool _confirmed;
        private bool _disposed;

        internal EmailDeliveryReservation(EmailDeliveryBuffer queue, EmailMessage message)
        {
            _queue = queue;
            _message = message;
        }

        public string CorrelationId
        {
            get
            {
                return _message.CorrelationId;
            }
        }

        public void ConfirmDelivery()
        {
            lock (_queue._queueLock)
            {
                if (_disposed || _queue._disposed)
                {
                    throw new ObjectDisposedException(nameof(EmailDeliveryReservation));
                }
                if (_confirmed)
                {
                    throw new InvalidOperationException(
                        "The email delivery was already confirmed.");
                }
                _queue._pendingMessages.Add(_message);
                if (_message.IsDeliveryStatusTracked)
                {
                    _queue._emailDeliveryStore?.MarkPending(
                        _message.CorrelationId,
                        _message.ExpiresAtUtc);
                }
                _confirmed = true;
            }
        }

        public void Dispose()
        {
            lock (_queue._queueLock)
            {
                if (!_disposed && !_confirmed)
                {
                    _queue._availableSlots++;
                }
                _disposed = true;
            }
        }
    }
}
