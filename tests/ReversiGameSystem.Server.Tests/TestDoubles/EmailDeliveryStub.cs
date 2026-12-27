using System;
using ReversiGameSystem.Server.Application.Common;

namespace ReversiGameSystem.Server.Tests.TestDoubles;

internal sealed class EmailDeliveryStub : IEmailDelivery
{
    private readonly Action _confirmDelivery;
    private bool _confirmed;
    private bool _disposed;

    internal EmailDeliveryStub(Action confirmDelivery, string? correlationId = null)
    {
        _confirmDelivery = confirmDelivery;
        CorrelationId = correlationId ?? Guid.NewGuid().ToString("D");
    }

    public string CorrelationId { get; }

    public void ConfirmDelivery()
    {
        if (_disposed || _confirmed)
        {
            throw new InvalidOperationException("The test delivery is no longer pending.");
        }
        _confirmDelivery();
        _confirmed = true;
    }

    public void Dispose()
    {
        _disposed = true;
    }
}
