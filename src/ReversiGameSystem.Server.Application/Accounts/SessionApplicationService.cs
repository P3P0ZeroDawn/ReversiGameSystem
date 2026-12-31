using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Verification;
using ReversiGameSystem.Server.Domain.Accounts;

namespace ReversiGameSystem.Server.Application.Accounts;

public sealed class SessionApplicationService
{
    private const string ActiveStatusCode = "ACTIVE";
    private const string GuestNamePrefix = "Guest-";
    internal const int MaximumLoginIdentifierLength = 254;
    private const int SessionTokenByteLength = 32;

    private readonly IAccountRepository _accounts;
    private readonly VerificationCodeService _verificationCodes;
    private readonly SessionStore _sessions;
    private readonly ILogger<SessionApplicationService> _logger;
    private readonly LoginAttemptLimiter _loginAttempts;
    private readonly EmailDeliveryStore _emailDeliveries;

    public SessionApplicationService(
        IAccountRepository accounts,
        VerificationCodeService verificationCodes,
        SessionStore sessions,
        ILogger<SessionApplicationService> logger,
        LoginAttemptLimiter loginAttempts,
        EmailDeliveryStore emailDeliveries)
    {
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _verificationCodes = verificationCodes
            ?? throw new ArgumentNullException(nameof(verificationCodes));
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _loginAttempts = loginAttempts ?? throw new ArgumentNullException(nameof(loginAttempts));
        _emailDeliveries = emailDeliveries
            ?? throw new ArgumentNullException(nameof(emailDeliveries));
    }

    public SessionResult<IssuedVerificationCode> RequestLoginCode(
        string loginIdentifier,
        string password)
    {
        SessionResult<LoginAccount> accountResult = ValidateCredentials(
            loginIdentifier,
            password);
        if (accountResult.Status != SessionStatus.Success || accountResult.Value == null)
        {
            return new SessionResult<IssuedVerificationCode>(accountResult.Status);
        }

        LoginAccount account = accountResult.Value;
        VerificationIdentity identity = VerificationIdentity.ForLogin(
            account.AccountId, account.EmailAddress,
            ResolveStoredLocale(account), account.TimeZoneId);
        StoredVerificationCode activeCode = _verificationCodes.FindActiveCode(identity);
        if (CanReuseLoginCode(activeCode))
        {
            _logger.LogInformation(
                "Reusing active login verification code for account {AccountId}; "
                    + "no new email was queued.",
                account.AccountId);
            IssuedVerificationCode reusedCode = new IssuedVerificationCode(
                activeCode.ExpiresAtUtc,
                isReused: true,
                activeCode.EmailCorrelationId);
            return new SessionResult<IssuedVerificationCode>(reusedCode);
        }
        if (!_loginAttempts.RecordCodeIssuance(account))
        {
            activeCode = _verificationCodes.FindActiveCode(identity);
            if (CanReuseLoginCode(activeCode))
            {
                IssuedVerificationCode reusedCode = new IssuedVerificationCode(
                    activeCode.ExpiresAtUtc,
                    isReused: true,
                    activeCode.EmailCorrelationId);
                return new SessionResult<IssuedVerificationCode>(reusedCode);
            }
            _logger.LogWarning(
                "Login code issuance rate limit exceeded for account {AccountId}. "
                    + "No verification code was replaced or email queued; wait up to one minute.",
                account.AccountId);
            return new SessionResult<IssuedVerificationCode>(SessionStatus.RateLimitExceeded);
        }
        if (activeCode.Exists)
        {
            _logger.LogInformation(
                "Login verification code replacement requested for account {AccountId}. "
                    + "PreviousEmailStatus: {PreviousEmailStatus}. "
                    + "PreviousEmailCorrelationId: {PreviousEmailCorrelationId}.",
                account.AccountId,
                GetLoginEmailStatus(activeCode),
                activeCode.EmailCorrelationId);
        }
        IssuedVerificationCode issuedCode = _verificationCodes.IssueVerificationCode(identity);
        _logger.LogInformation(
            "Login verification code issued for account {AccountId}. "
                + "EmailCorrelationId: {EmailCorrelationId}.",
            account.AccountId,
            issuedCode.EmailCorrelationId);
        return new SessionResult<IssuedVerificationCode>(issuedCode);
    }

    private bool CanReuseLoginCode(StoredVerificationCode code)
    {
        return code.Exists
            && GetLoginEmailStatus(code) is EmailDeliveryStatus.Pending or EmailDeliveryStatus.Sent;
    }

    private EmailDeliveryStatus GetLoginEmailStatus(StoredVerificationCode code)
    {
        return string.IsNullOrWhiteSpace(code.EmailCorrelationId)
            ? EmailDeliveryStatus.Unknown
            : _emailDeliveries.GetStatus(code.EmailCorrelationId!);
    }

    public SessionResult<AuthenticatedSession> CompleteLogin(
        string loginIdentifier,
        string verificationCode)
    {
        SessionResult<LoginAccount> initialResult = ResolveAccount(
            loginIdentifier,
            SessionStatus.InvalidVerificationCode);
        if (!_loginAttempts.RecordCodeVerification(initialResult.Value, loginIdentifier))
        {
            _logger.LogWarning("Login completion rate limit exceeded; retry after the current "
                + "one-minute window. No verification code was checked.");
            return new SessionResult<AuthenticatedSession>(SessionStatus.RateLimitExceeded);
        }
        if (initialResult.Status != SessionStatus.Success || initialResult.Value == null)
        {
            _logger.LogWarning(
                "Login completion rejected: {Reason}.",
                initialResult.Status);
            return new SessionResult<AuthenticatedSession>(initialResult.Status);
        }

        LoginAccount initialAccount = initialResult.Value;
        if (!ValidateStoredAccount(initialAccount))
        {
            return new SessionResult<AuthenticatedSession>(SessionStatus.InvalidVerificationCode);
        }

        VerificationIdentity initialIdentity = VerificationIdentity.ForLogin(
            initialAccount.AccountId,
            initialAccount.EmailAddress);
        VerificationStatus verification = _verificationCodes.VerifyCode(
            initialIdentity,
            verificationCode);
        if (verification != VerificationStatus.Accepted)
        {
            SessionStatus failureStatus =
                verification is VerificationStatus.Expired or VerificationStatus.AttemptsExhausted
                    ? SessionStatus.ExpiredVerificationCode
                    : SessionStatus.InvalidVerificationCode;
            _logger.LogWarning(
                "Login completion rejected for account {AccountId}: {Reason}. "
                    + "VerificationStatus: {VerificationStatus}.",
                initialAccount.AccountId,
                failureStatus,
                verification);
            return new SessionResult<AuthenticatedSession>(failureStatus);
        }

        return CreateSessionAfterVerification(loginIdentifier, initialIdentity);
    }

    public SessionResult<GuestSession> OpenGuestSession(string displayName)
    {
        string normalizedName = displayName?.Trim() ?? string.Empty;
        if (UsernamePolicy.Validate(normalizedName) != UsernameValidationStatus.Success)
        {
            _logger.LogWarning(
                "Guest session rejected for {GuestDisplayName}: {Reason}.",
                LogSanitizer.SanitizeText(displayName),
                SessionStatus.InvalidGuestName);
            return new SessionResult<GuestSession>(SessionStatus.InvalidGuestName);
        }

        GuestSession guestSession = new GuestSession(
            CreateToken(),
            GuestNamePrefix + normalizedName,
            _sessions.CalculateExpirationUtc());
        if (!_sessions.TryReserveGuest(guestSession))
        {
            _logger.LogWarning(
                "Guest session rejected for {GuestDisplayName}: {Reason}.",
                LogSanitizer.SanitizeText(guestSession.DisplayName),
                SessionStatus.GuestNameUnavailable);
            return new SessionResult<GuestSession>(SessionStatus.GuestNameUnavailable);
        }

        _logger.LogInformation(
            "Guest session opened for {GuestDisplayName}; initial expiration at {ExpiresAtUtc:O}.",
            LogSanitizer.SanitizeText(guestSession.DisplayName),
            guestSession.ExpiresAtUtc);
        return new SessionResult<GuestSession>(guestSession);
    }

    public SessionStatus CloseSession(string sessionToken)
    {
        if (string.IsNullOrWhiteSpace(sessionToken))
        {
            _logger.LogWarning(
                "Session close rejected: {Reason}.",
                SessionStatus.MissingSessionToken);
            return SessionStatus.MissingSessionToken;
        }

        _sessions.RevokeSession(sessionToken);
        return SessionStatus.Success;
    }

    public SessionStatus ReportSessionHeartbeat(string sessionToken)
    {
        return _sessions.RecordSessionHeartbeat(sessionToken);
    }

    private SessionResult<LoginAccount> ValidateCredentials(
        string loginIdentifier,
        string password)
    {
        SessionResult<LoginAccount> result = ResolveAccount(
            loginIdentifier,
            SessionStatus.InvalidCredentials);
        if (!_loginAttempts.RecordCodeRequest(result.Value, loginIdentifier))
        {
            _logger.LogWarning("Login code request rate limit exceeded; retry after the current "
                + "one-minute window. No password was checked or email queued.");
            return new SessionResult<LoginAccount>(SessionStatus.RateLimitExceeded);
        }
        if (result.Status != SessionStatus.Success || result.Value == null)
        {
            _logger.LogWarning(
                "Login code request rejected: {Reason}.",
                result.Status);
            return result;
        }

        LoginAccount account = result.Value;
        if (!ValidateStoredAccount(account))
        {
            return new SessionResult<LoginAccount>(SessionStatus.InvalidCredentials);
        }

        string candidate = password ?? string.Empty;
        bool isPasswordValid = candidate.Length > 0
            && PasswordHasher.Verify(
                candidate.Normalize(NormalizationForm.FormC),
                account.PasswordHash);
        if (!isPasswordValid)
        {
            LogPasswordRejection(account);
            return new SessionResult<LoginAccount>(SessionStatus.InvalidCredentials);
        }

        if (!string.Equals(account.StatusCode, ActiveStatusCode, StringComparison.Ordinal))
        {
            _logger.LogWarning(
                "Login code request rejected for account {AccountId}: {Reason}.",
                account.AccountId,
                SessionStatus.InactiveAccount);
            return new SessionResult<LoginAccount>(SessionStatus.InactiveAccount);
        }

        return result;
    }

    private void LogPasswordRejection(LoginAccount account)
    {
        if (!PasswordHasher.IsWellFormed(account.PasswordHash))
        {
            _logger.LogError(
                "Login could not continue because the stored password hash is malformed. "
                    + "AccountId: {AccountId}. Field: PasswordHash.",
                account.AccountId);
        }
        else
        {
            _logger.LogWarning(
                "Login code request rejected for account {AccountId}: {Reason}.",
                account.AccountId,
                SessionStatus.InvalidCredentials);
        }
    }

    private SessionResult<LoginAccount> ResolveAccount(
        string loginIdentifier,
        SessionStatus missingAccountStatus)
    {
        string identifier = loginIdentifier?.Trim() ?? string.Empty;
        if (identifier.Length == 0 || identifier.Length > MaximumLoginIdentifierLength)
        {
            return new SessionResult<LoginAccount>(missingAccountStatus);
        }

        AccountResult<LoginAccount> lookup = _accounts.FindByLogin(identifier);
        if (lookup.Status != AccountStatus.Success || lookup.Value == null)
        {
            return new SessionResult<LoginAccount>(missingAccountStatus);
        }

        return new SessionResult<LoginAccount>(lookup.Value);
    }

    private bool ValidateStoredAccount(LoginAccount account)
    {
        string emailAddress = account.EmailAddress?.Trim() ?? string.Empty;
        string invalidField = string.Empty;
        if (account.AccountId <= 0)
        {
            invalidField = nameof(LoginAccount.AccountId);
        }
        else if (UsernamePolicy.Validate(account.Username ?? string.Empty)
            != UsernameValidationStatus.Success)
        {
            invalidField = nameof(LoginAccount.Username);
        }
        else if (EmailPolicy.Validate(emailAddress) != EmailValidationStatus.Success)
        {
            invalidField = nameof(LoginAccount.EmailAddress);
        }

        bool isValid = invalidField.Length == 0;
        if (!isValid)
        {
            _logger.LogError(
                "Login could not continue because stored account data is invalid. "
                    + "AccountId: {AccountId}. Field: {Field}.",
                account.AccountId,
                invalidField);
        }

        return isValid;
    }

    private SessionResult<AuthenticatedSession> CreateSessionAfterVerification(
        string loginIdentifier,
        VerificationIdentity initialIdentity)
    {
        SessionResult<LoginAccount> currentResult = ResolveAccount(
            loginIdentifier,
            SessionStatus.InvalidVerificationCode);
        if (currentResult.Status != SessionStatus.Success || currentResult.Value == null)
        {
            _logger.LogWarning(
                "Login completion rejected: {Reason}.",
                currentResult.Status);
            return new SessionResult<AuthenticatedSession>(currentResult.Status);
        }

        LoginAccount currentAccount = currentResult.Value;
        if (!ValidateStoredAccount(currentAccount))
        {
            return new SessionResult<AuthenticatedSession>(SessionStatus.InvalidVerificationCode);
        }

        VerificationIdentity currentIdentity = VerificationIdentity.ForLogin(
            currentAccount.AccountId,
            currentAccount.EmailAddress);
        bool sameIdentity = string.Equals(
            initialIdentity.Key,
            currentIdentity.Key,
            StringComparison.Ordinal);
        if (!sameIdentity)
        {
            _logger.LogWarning(
                "Login completion rejected for account {AccountId}: {Reason}.",
                currentAccount.AccountId,
                SessionStatus.InvalidVerificationCode);
            return new SessionResult<AuthenticatedSession>(
                SessionStatus.InvalidVerificationCode);
        }

        if (!string.Equals(currentAccount.StatusCode, ActiveStatusCode, StringComparison.Ordinal))
        {
            _logger.LogWarning(
                "Login completion rejected for account {AccountId}: {Reason}.",
                currentAccount.AccountId,
                SessionStatus.InactiveAccount);
            return new SessionResult<AuthenticatedSession>(
                SessionStatus.InactiveAccount);
        }

        AuthenticatedSession session = StoreNewAuthenticatedSession(currentAccount);
        _logger.LogInformation(
            "Authenticated session opened for account {AccountId}; "
                + "initial expiration at {ExpiresAtUtc:O}.",
            session.AccountId,
            session.ExpiresAtUtc);
        return new SessionResult<AuthenticatedSession>(session);
    }

    private string ResolveStoredLocale(LoginAccount account)
    {
        string localeCode = LocalePolicy.GetEffectiveLocale(account.PreferredLocaleCode);
        if (!LocalePolicy.IsSupported(account.PreferredLocaleCode))
        {
            _logger.LogWarning(
                "The stored login language is unsupported. AccountId: {AccountId}. "
                    + "Field: {Field}. EffectiveLocale: {EffectiveLocale}.",
                account.AccountId,
                nameof(LoginAccount.PreferredLocaleCode),
                localeCode);
        }

        return localeCode;
    }

    private AuthenticatedSession StoreNewAuthenticatedSession(LoginAccount account)
    {
        string localeCode = ResolveStoredLocale(account);
        AuthenticatedSession session;
        do
        {
            session = new AuthenticatedSession(
                CreateToken(),
                account.AccountId,
                account.Username,
                account.EmailAddress,
                localeCode,
                _sessions.CalculateExpirationUtc());
        }
        while (!_sessions.TryAddAuthenticated(session));

        return session;
    }

    private static string CreateToken()
    {
        byte[] tokenBytes = new byte[SessionTokenByteLength];
        using (RandomNumberGenerator random = RandomNumberGenerator.Create())
        {
            random.GetBytes(tokenBytes);
        }

        string token = Convert.ToBase64String(tokenBytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        return token;
    }
}
