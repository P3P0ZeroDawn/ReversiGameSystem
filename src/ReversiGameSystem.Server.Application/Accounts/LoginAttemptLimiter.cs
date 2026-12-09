using System;
using System.Collections.Generic;
using System.Globalization;
using ReversiGameSystem.Server.Application.Common;

namespace ReversiGameSystem.Server.Application.Accounts;

public sealed class LoginAttemptLimiter
{
    private const int MaximumAttempts = 5;
    private const int MaximumCodeIssuances = 1;
    private const int MaximumTrackedIdentities = 1024;
    private const string AccountIdentityPrefix = "Account:";
    private const string LoginIdentityPrefix = "Identifier:";
    private const string InvalidIdentity = "InvalidIdentifier";
    private static readonly TimeSpan AttemptWindow = TimeSpan.FromMinutes(1);
    private readonly object _attemptsLock = new object();
    private readonly Dictionary<string, LoginAttemptWindow> _codeRequests =
        new Dictionary<string, LoginAttemptWindow>(StringComparer.Ordinal);
    private readonly Dictionary<string, LoginAttemptWindow> _codeVerifications =
        new Dictionary<string, LoginAttemptWindow>(StringComparer.Ordinal);
    private readonly Dictionary<string, LoginAttemptWindow> _codeIssuances =
        new Dictionary<string, LoginAttemptWindow>(StringComparer.Ordinal);
    private readonly IUtcClock _clock;

    public LoginAttemptLimiter(IUtcClock clock)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public bool RecordCodeRequest(LoginAccount? account, string loginIdentifier)
    {
        string identity = GetAttemptIdentity(account, loginIdentifier);
        lock (_attemptsLock)
        {
            DateTime nowUtc = _clock.UtcNow;
            if (IsVerificationBlocked(identity, nowUtc))
            {
                return false;
            }
            return RecordAttempt(_codeRequests, identity, nowUtc, MaximumAttempts);
        }
    }

    public bool RecordCodeVerification(LoginAccount? account, string loginIdentifier)
    {
        string identity = GetAttemptIdentity(account, loginIdentifier);
        lock (_attemptsLock)
        {
            return RecordAttempt(_codeVerifications, identity, _clock.UtcNow, MaximumAttempts);
        }
    }

    public bool RecordCodeIssuance(LoginAccount account)
    {
        if (account == null)
        {
            throw new ArgumentNullException(nameof(account));
        }
        string identity = GetAttemptIdentity(account, string.Empty);
        lock (_attemptsLock)
        {
            DateTime nowUtc = _clock.UtcNow;
            if (IsVerificationBlocked(identity, nowUtc))
            {
                return false;
            }
            return RecordAttempt(_codeIssuances, identity, nowUtc, MaximumCodeIssuances);
        }
    }

    private bool IsVerificationBlocked(string identity, DateTime nowUtc)
    {
        bool isBlocked = _codeVerifications.ContainsKey(identity)
            && _codeVerifications[identity].ExpiresAtUtc > nowUtc
            && _codeVerifications[identity].AttemptCount >= MaximumAttempts;
        return isBlocked;
    }

    private static bool RecordAttempt(
        Dictionary<string, LoginAttemptWindow> attempts, string identity,
        DateTime nowUtc, int maximumAttempts)
    {
        if (attempts.ContainsKey(identity) && attempts[identity].ExpiresAtUtc <= nowUtc)
        {
            attempts.Remove(identity);
        }
        if (!attempts.ContainsKey(identity))
        {
            if (attempts.Count >= MaximumTrackedIdentities)
            {
                RemoveExpiredWindows(attempts, nowUtc);
            }
            if (attempts.Count >= MaximumTrackedIdentities)
            {
                return false;
            }
            attempts.Add(identity, new LoginAttemptWindow(nowUtc.Add(AttemptWindow)));
        }

        LoginAttemptWindow window = attempts[identity];
        bool isAllowed = window.AttemptCount < maximumAttempts;
        if (isAllowed)
        {
            window.AttemptCount++;
        }
        return isAllowed;
    }

    private static string GetAttemptIdentity(LoginAccount? account, string loginIdentifier)
    {
        if (account != null && account.AccountId > 0)
        {
            return AccountIdentityPrefix + account.AccountId.ToString(CultureInfo.InvariantCulture);
        }

        string identifier = loginIdentifier?.Trim() ?? string.Empty;
        string identity = InvalidIdentity;
        if (identifier.Length > 0
            && identifier.Length <= SessionApplicationService.MaximumLoginIdentifierLength)
        {
            identity = LoginIdentityPrefix + identifier.ToUpperInvariant();
        }
        return identity;
    }

    private static void RemoveExpiredWindows(
        Dictionary<string, LoginAttemptWindow> attempts, DateTime nowUtc)
    {
        List<string> expiredIdentities = new List<string>();
        foreach (KeyValuePair<string, LoginAttemptWindow> entry in attempts)
        {
            if (entry.Value.ExpiresAtUtc <= nowUtc)
            {
                expiredIdentities.Add(entry.Key);
            }
        }
        foreach (string identity in expiredIdentities)
        {
            attempts.Remove(identity);
        }
    }

    private sealed class LoginAttemptWindow
    {
        internal LoginAttemptWindow(DateTime expiresAtUtc)
        {
            ExpiresAtUtc = expiresAtUtc;
        }

        internal DateTime ExpiresAtUtc { get; }
        internal int AttemptCount { get; set; }
    }
}
