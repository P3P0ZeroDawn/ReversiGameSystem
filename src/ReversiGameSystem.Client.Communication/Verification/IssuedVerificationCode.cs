using System;

namespace ReversiGameSystem.Verification;

internal sealed class IssuedVerificationCode
{
    internal IssuedVerificationCode(DateTime expiresAtUtc, bool isReused,
        string? emailCorrelationId)
    {
        ExpiresAtUtc = expiresAtUtc;
        IsReused = isReused;
        EmailCorrelationId = emailCorrelationId;
    }

    internal DateTime ExpiresAtUtc { get; }
    internal bool IsReused { get; }
    internal string? EmailCorrelationId { get; }
}
