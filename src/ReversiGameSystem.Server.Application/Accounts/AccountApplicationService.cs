using System;
using System.Text;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Players;
using ReversiGameSystem.Server.Application.Verification;
using ReversiGameSystem.Server.Domain.Accounts;

namespace ReversiGameSystem.Server.Application.Accounts;

public sealed class AccountApplicationService
{
    private const string ActiveStatusCode = "ACTIVE";
    private const int MaximumLocaleCodeLength = 35;

    private readonly IAccountRepository _accounts;
    private readonly IPlayerImageRepository _images;
    private readonly VerificationCodeService _verificationCodes;
    private readonly SessionStore _sessions;
    private readonly ILogger<AccountApplicationService> _logger;

    public AccountApplicationService(
        IAccountRepository accounts,
        IPlayerImageRepository images,
        VerificationCodeService verificationCodes,
        SessionStore sessions,
        ILogger<AccountApplicationService> logger)
    {
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _images = images ?? throw new ArgumentNullException(nameof(images));
        _verificationCodes = verificationCodes
            ?? throw new ArgumentNullException(nameof(verificationCodes));
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public AccountResult<IssuedVerificationCode> RequestRegistrationCode(
        string username,
        string emailAddress)
    {
        string normalizedUsername = username?.Trim() ?? string.Empty;
        if (UsernamePolicy.Validate(normalizedUsername) != UsernameValidationStatus.Success)
        {
            return new AccountResult<IssuedVerificationCode>(AccountStatus.InvalidUsername);
        }

        string normalizedEmail = emailAddress?.Trim() ?? string.Empty;
        if (EmailPolicy.Validate(normalizedEmail) != EmailValidationStatus.Success)
        {
            return new AccountResult<IssuedVerificationCode>(AccountStatus.InvalidEmailAddress);
        }

        AccountStatus availability = _accounts.CheckRegistrationAvailability(
            normalizedUsername,
            normalizedEmail);
        if (availability != AccountStatus.Success)
        {
            _logger.LogWarning(
                "Registration code request rejected for {EmailAddress}: {Reason}. "
                    + "No verification code was issued or email queued.",
                LogSanitizer.MaskEmail(normalizedEmail),
                availability);
            return new AccountResult<IssuedVerificationCode>(availability);
        }

        VerificationIdentity identity = VerificationIdentity.ForRegistration(
            normalizedUsername,
            normalizedEmail);
        IssuedVerificationCode issuedCode = _verificationCodes.IssueVerificationCode(identity);
        AccountResult<IssuedVerificationCode> result =
            new AccountResult<IssuedVerificationCode>(issuedCode);
        return result;
    }

    public AccountResult<AccountSummary> CompleteRegistration(
        NewAccountRegistration? registration)
    {
        if (registration == null)
        {
            return new AccountResult<AccountSummary>(AccountStatus.MissingRegistrationData);
        }

        AccountStatus validationStatus = ValidateRegistrationInput(registration);
        if (validationStatus != AccountStatus.Success)
        {
            return new AccountResult<AccountSummary>(validationStatus);
        }

        string username = registration.Username?.Trim() ?? string.Empty;
        string emailAddress = registration.EmailAddress?.Trim() ?? string.Empty;
        string verificationCode = registration.VerificationCode?.Trim() ?? string.Empty;

        AccountStatus codeStatus = ConsumeVerificationCode(
            VerificationIdentity.ForRegistration(username, emailAddress),
            verificationCode);
        if (codeStatus != AccountStatus.Success)
        {
            _logger.LogWarning(
                "Account registration rejected for {EmailAddress}: {Reason}.",
                LogSanitizer.MaskEmail(emailAddress),
                codeStatus);
            return new AccountResult<AccountSummary>(codeStatus);
        }

        return SaveVerifiedAccount(registration);
    }

    public AccountStatus ChangePassword(
        string sessionToken,
        string currentPassword,
        string newPassword)
    {
        SessionResult<AuthenticatedSession> sessionResult =
            _sessions.FindAuthenticated(sessionToken);
        if (sessionResult.Status != SessionStatus.Success || sessionResult.Value == null)
        {
            AccountStatus sessionFailure =
                sessionResult.Status == SessionStatus.MissingSessionToken
                    ? AccountStatus.MissingSessionToken
                    : AccountStatus.InvalidSession;
            return sessionFailure;
        }

        string candidateNewPassword = newPassword ?? string.Empty;
        if (PasswordPolicy.Validate(candidateNewPassword) != PasswordValidationStatus.Success)
        {
            return AccountStatus.InvalidPassword;
        }

        AuthenticatedSession session = sessionResult.Value;
        AccountResult<LoginAccount> accountResult = _accounts.FindById(session.AccountId);
        if (accountResult.Status != AccountStatus.Success
            || accountResult.Value == null
            || accountResult.Value.StatusCode != ActiveStatusCode)
        {
            return AccountStatus.InactiveAccount;
        }

        LoginAccount account = accountResult.Value;
        if (!VerifyPassword(currentPassword, account.PasswordHash))
        {
            _logger.LogWarning(
                "Password change rejected for account {AccountId}: {Reason}.",
                account.AccountId,
                AccountStatus.IncorrectCurrentPassword);
            return AccountStatus.IncorrectCurrentPassword;
        }

        string newHash = HashPassword(candidateNewPassword);
        AccountStatus updateStatus = _accounts.UpdatePasswordHash(account.AccountId, newHash);
        if (updateStatus == AccountStatus.Success)
        {
            _logger.LogInformation(
                "Password changed for account {AccountId}.",
                account.AccountId);
        }
        else
        {
            _logger.LogWarning(
                "Password change failed for account {AccountId}: {Reason}.",
                account.AccountId,
                updateStatus);
        }

        return updateStatus;
    }

    public AccountResult<DateTime> RequestPasswordResetCode(string emailAddress)
    {
        string normalizedEmail = emailAddress?.Trim() ?? string.Empty;
        if (EmailPolicy.Validate(normalizedEmail) != EmailValidationStatus.Success)
        {
            return new AccountResult<DateTime>(AccountStatus.InvalidEmailAddress);
        }

        AccountResult<LoginAccount> accountResult = _accounts.FindByEmail(normalizedEmail);
        if (accountResult.Status == AccountStatus.Success
            && accountResult.Value != null
            && accountResult.Value.StatusCode == ActiveStatusCode)
        {
            LoginAccount account = accountResult.Value;
            VerificationIdentity identity = VerificationIdentity.ForPasswordReset(
                account.AccountId,
                account.EmailAddress,
                account.PreferredLocaleCode,
                account.TimeZoneId);
            IssuedVerificationCode issuedCode = _verificationCodes.IssueVerificationCode(identity);
            _logger.LogInformation(
                "Password reset code issued for account {AccountId}.",
                account.AccountId);
            return new AccountResult<DateTime>(issuedCode.ExpiresAtUtc);
        }

        _logger.LogInformation(
            "Password reset requested for {EmailAddress} with no active account.",
            LogSanitizer.MaskEmail(normalizedEmail));
        DateTime plausibleExpiryUtc = _verificationCodes.CalculatePlausibleExpirationUtc();
        AccountResult<DateTime> hiddenResult = new AccountResult<DateTime>(plausibleExpiryUtc);
        return hiddenResult;
    }

    public AccountStatus ResetPassword(
        string emailAddress,
        string verificationCode,
        string newPassword)
    {
        string normalizedEmail = emailAddress?.Trim() ?? string.Empty;
        if (EmailPolicy.Validate(normalizedEmail) != EmailValidationStatus.Success)
        {
            return AccountStatus.InvalidEmailAddress;
        }

        string candidateNewPassword = newPassword ?? string.Empty;
        if (PasswordPolicy.Validate(candidateNewPassword) != PasswordValidationStatus.Success)
        {
            return AccountStatus.InvalidPassword;
        }

        AccountResult<LoginAccount> accountResult = _accounts.FindByEmail(normalizedEmail);
        if (accountResult.Status != AccountStatus.Success || accountResult.Value == null)
        {
            _logger.LogWarning(
                "Password reset rejected for {EmailAddress}: {Reason}.",
                LogSanitizer.MaskEmail(normalizedEmail),
                AccountStatus.InvalidVerificationCode);
            return AccountStatus.InvalidVerificationCode;
        }

        LoginAccount account = accountResult.Value;
        if (account.StatusCode != ActiveStatusCode)
        {
            _logger.LogWarning(
                "Password reset rejected for account {AccountId}: {Reason}.",
                account.AccountId,
                AccountStatus.InactiveAccount);
            return AccountStatus.InactiveAccount;
        }

        AccountStatus codeStatus = ConsumeVerificationCode(
            VerificationIdentity.ForPasswordReset(account.AccountId, account.EmailAddress),
            verificationCode?.Trim() ?? string.Empty);
        if (codeStatus != AccountStatus.Success)
        {
            _logger.LogWarning(
                "Password reset rejected for account {AccountId}: {Reason}.",
                account.AccountId,
                codeStatus);
            return codeStatus;
        }

        string newHash = HashPassword(candidateNewPassword);
        AccountStatus updateStatus = _accounts.UpdatePasswordHash(account.AccountId, newHash);
        if (updateStatus == AccountStatus.Success)
        {
            _logger.LogInformation(
                "Password reset completed for account {AccountId}.",
                account.AccountId);
            _sessions.RevokeAccountSessions(account.AccountId);
        }
        else
        {
            _logger.LogWarning(
                "Password reset failed for account {AccountId}: {Reason}.",
                account.AccountId,
                updateStatus);
        }

        return updateStatus;
    }

    public AccountStatus DeactivateAccount(string sessionToken, string currentPassword)
    {
        SessionResult<AuthenticatedSession> sessionResult =
            _sessions.FindAuthenticated(sessionToken);
        if (sessionResult.Status != SessionStatus.Success || sessionResult.Value == null)
        {
            AccountStatus sessionFailure =
                sessionResult.Status == SessionStatus.MissingSessionToken
                    ? AccountStatus.MissingSessionToken
                    : AccountStatus.InvalidSession;
            return sessionFailure;
        }

        AuthenticatedSession session = sessionResult.Value;
        AccountResult<LoginAccount> accountResult = _accounts.FindById(session.AccountId);
        if (accountResult.Status != AccountStatus.Success
            || accountResult.Value == null
            || accountResult.Value.StatusCode != ActiveStatusCode)
        {
            return AccountStatus.InactiveAccount;
        }

        LoginAccount account = accountResult.Value;
        if (!VerifyPassword(currentPassword, account.PasswordHash))
        {
            _logger.LogWarning(
                "Account deactivation rejected for account {AccountId}: {Reason}.",
                account.AccountId,
                AccountStatus.IncorrectCurrentPassword);
            return AccountStatus.IncorrectCurrentPassword;
        }

        AccountStatus deactivationStatus = _accounts.DeactivateAccount(account.AccountId);
        if (deactivationStatus == AccountStatus.Success)
        {
            _logger.LogInformation(
                "Account {AccountId} deactivated.",
                account.AccountId);
            _sessions.RevokeAccountSessions(account.AccountId);
        }
        else
        {
            _logger.LogWarning(
                "Account deactivation rejected for account {AccountId}: {Reason}.",
                account.AccountId,
                deactivationStatus);
        }

        return deactivationStatus;
    }

    private AccountResult<AccountSummary> SaveVerifiedAccount(
        NewAccountRegistration registration)
    {
        string username = registration.Username?.Trim() ?? string.Empty;
        string emailAddress = registration.EmailAddress?.Trim() ?? string.Empty;
        string localeCode = registration.PreferredLocaleCode?.Trim() ?? string.Empty;
        string passwordHash = HashPassword(registration.Password ?? string.Empty);

        string? imageUri = null;
        if (registration.ProfileImage != null)
        {
            ProfileResult<string> imageResult = _images.SaveImage(
                registration.ProfileImage, PlayerImageKind.Profile);
            if (imageResult.Status != ProfileStatus.Success
                || string.IsNullOrWhiteSpace(imageResult.Value))
            {
                return new AccountResult<AccountSummary>(AccountStatus.InvalidImage);
            }

            imageUri = imageResult.Value;
        }

        AccountRegistrationData registrationData = new AccountRegistrationData(
            username,
            emailAddress,
            passwordHash,
            localeCode,
            imageUri);
        AccountResult<long> createResult = _accounts.CreateAccount(registrationData);
        if (createResult.Status != AccountStatus.Success)
        {
            if (imageUri != null)
            {
                _images.DeleteImage(imageUri);
            }

            _logger.LogWarning(
                "Account registration rejected for {EmailAddress}: {Reason}.",
                LogSanitizer.MaskEmail(emailAddress),
                createResult.Status);
            return new AccountResult<AccountSummary>(createResult.Status);
        }

        _logger.LogInformation(
            "Account {AccountId} registered for {EmailAddress}.",
            createResult.Value,
            LogSanitizer.MaskEmail(emailAddress));
        AccountSummary summary = new AccountSummary(createResult.Value, username);
        AccountResult<AccountSummary> result = new AccountResult<AccountSummary>(summary);
        return result;
    }

    private static AccountStatus ValidateRegistrationInput(
        NewAccountRegistration registration)
    {
        string username = registration.Username?.Trim() ?? string.Empty;
        if (UsernamePolicy.Validate(username) != UsernameValidationStatus.Success)
        {
            return AccountStatus.InvalidUsername;
        }

        string emailAddress = registration.EmailAddress?.Trim() ?? string.Empty;
        if (EmailPolicy.Validate(emailAddress) != EmailValidationStatus.Success)
        {
            return AccountStatus.InvalidEmailAddress;
        }

        string password = registration.Password ?? string.Empty;
        if (PasswordPolicy.Validate(password) != PasswordValidationStatus.Success)
        {
            return AccountStatus.InvalidPassword;
        }

        string localeCode = registration.PreferredLocaleCode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(localeCode)
            || localeCode.Length > MaximumLocaleCodeLength)
        {
            return AccountStatus.InvalidLocale;
        }

        if (registration.ProfileImage != null
            && !PlayerImagePolicy.IsSupported(
                registration.ProfileImage.Content,
                registration.ProfileImage.MediaType))
        {
            return AccountStatus.InvalidImage;
        }

        return AccountStatus.Success;
    }

    private AccountStatus ConsumeVerificationCode(
        VerificationIdentity identity,
        string verificationCode)
    {
        VerificationStatus status = _verificationCodes.VerifyCode(identity, verificationCode);
        if (status == VerificationStatus.Accepted)
        {
            return AccountStatus.Success;
        }

        if (status == VerificationStatus.Expired)
        {
            return AccountStatus.ExpiredVerificationCode;
        }

        return AccountStatus.InvalidVerificationCode;
    }

    private static string HashPassword(string password)
    {
        string normalizedPassword = password.Normalize(NormalizationForm.FormC);
        return PasswordHasher.Hash(normalizedPassword);
    }

    private static bool VerifyPassword(string? candidatePassword, string storedHash)
    {
        if (candidatePassword == null || candidatePassword.Length == 0)
        {
            return false;
        }

        string normalizedPassword = candidatePassword.Normalize(NormalizationForm.FormC);
        return PasswordHasher.Verify(normalizedPassword, storedHash);
    }
}
