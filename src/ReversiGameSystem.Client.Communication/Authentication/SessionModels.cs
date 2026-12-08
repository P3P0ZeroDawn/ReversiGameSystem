using System;

namespace ReversiGameSystem.Authentication;

internal enum SessionStatus
{
    Success,
    MissingCredentials,
    InvalidCredentials,
    InactiveAccount,
    InvalidVerificationCode,
    ExpiredVerificationCode,
    InvalidGuestName,
    GuestNameUnavailable,
    MissingSessionToken,
    InvalidSession,
    ServiceUnavailable,
    SubmissionInProgress,
    RateLimitExceeded
}

internal sealed class AuthenticatedAccountSession
{
    internal AuthenticatedAccountSession(
        string sessionToken,
        long accountId,
        string username,
        string emailAddress,
        string preferredLocaleCode,
        DateTime expiresAtUtc)
    {
        SessionToken = sessionToken;
        AccountId = accountId;
        Username = username;
        EmailAddress = emailAddress;
        PreferredLocaleCode = preferredLocaleCode;
        ExpiresAtUtc = expiresAtUtc;
    }

    internal string SessionToken { get; }

    internal long AccountId { get; }

    internal string Username { get; }

    internal string EmailAddress { get; }

    internal string PreferredLocaleCode { get; }

    internal DateTime ExpiresAtUtc { get; }
}

internal sealed class GuestAccountSession
{
    internal GuestAccountSession(string sessionToken, string displayName, DateTime expiresAtUtc)
    {
        SessionToken = sessionToken;
        DisplayName = displayName;
        ExpiresAtUtc = expiresAtUtc;
    }

    internal string SessionToken { get; }

    internal string DisplayName { get; }

    internal DateTime ExpiresAtUtc { get; }
}
