using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging.Abstractions;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Verification;
using ReversiGameSystem.Server.Persistence.Mail;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests;

internal sealed class SessionTestContext :
    IUtcClock, IEmailDeliveryReservationSource, ITemplatedEmailSender,
    IVerificationCodeRepository, IAccountRepository
{
    private static readonly string TestPasswordHash = PasswordHasher.Hash("Password1!");
    private readonly TemplatedEmailSender _templatedSender;

    internal SessionTestContext(Func<string>? correlationIdProvider = null)
    {
        EmailDeliveries = new EmailDeliveryStore(this);
        _templatedSender = new TemplatedEmailSender(
            new HtmlEmailTemplateRenderer(), this, correlationIdProvider);
        Protector = new VerificationCodeProtector(new byte[32]);
        Codes = new VerificationCodeService(Protector, this, this, this);
        Sessions = new SessionStore(this, NullLogger<SessionStore>.Instance);
        ApplicationService = new SessionApplicationService(
            this,
            Codes,
            Sessions,
            NullLogger<SessionApplicationService>.Instance,
            new LoginAttemptLimiter(this), EmailDeliveries);
    }

    public DateTime UtcNow { get; set; } = new DateTime(2026, 10, 22, 12, 0, 0, DateTimeKind.Utc);
    internal EmailDeliveryStore EmailDeliveries { get; }
    internal VerificationCodeProtector Protector { get; }
    internal VerificationCodeService Codes { get; }
    internal SessionStore Sessions { get; }
    internal SessionApplicationService ApplicationService { get; }
    internal EmailMessage? Email { get; private set; }
    internal PendingVerificationCode? Pending { get; private set; }
    internal StoredVerificationCode Stored { get; private set; } = new StoredVerificationCode();
    internal bool FailDelivery { get; set; }
    internal bool Inactive { get; set; }
    internal bool Unavailable { get; set; }
    internal VerificationStatus? ConsumeStatus { get; set; }

    public IEmailDelivery ReserveTemplatedEmail(
        string recipientAddress,
        string templateName,
        IReadOnlyDictionary<string, string> templateValues,
        DateTime? expiresAtUtc = null,
        bool isDeliveryStatusTracked = true)
    {
        return _templatedSender.ReserveTemplatedEmail(
            recipientAddress,
            templateName,
            templateValues,
            expiresAtUtc,
            isDeliveryStatusTracked);
    }

    public void SendTemplatedEmail(
        string recipientAddress,
        string templateName,
        IReadOnlyDictionary<string, string> templateValues)
    {
        _templatedSender.SendTemplatedEmail(
            recipientAddress,
            templateName,
            templateValues);
    }

    public IEmailDelivery ReserveDelivery(EmailMessage message)
    {
        if (FailDelivery)
        {
            throw new TimeoutException("Private provider diagnostic.");
        }
        return new EmailDeliveryStub(() => Send(message), message.CorrelationId);
    }

    public void Send(EmailMessage email)
    {
        if (FailDelivery)
        {
            throw new TimeoutException("Private provider diagnostic.");
        }

        Email = email;
        if (email.IsDeliveryStatusTracked)
        {
            EmailDeliveries.MarkPending(email.CorrelationId, email.ExpiresAtUtc);
        }
    }

    public void SavePendingCode(PendingVerificationCode pendingCode)
    {
        Pending = pendingCode;
        Stored = new StoredVerificationCode(
            pendingCode.Digest,
            pendingCode.ExpiresAtUtc,
            0,
            null,
            null);
    }

    public StoredVerificationCode ReadCode(string identityKey)
    {
        StoredVerificationCode code = new StoredVerificationCode();
        if (Pending != null && Pending.IdentityKey == identityKey)
        {
            code = Stored;
        }
        return code;
    }

    public VerificationStatus ProcessVerificationAttempt(
        string identityKey,
        Func<StoredVerificationCode, VerificationEvaluationResult> evaluateAttempt)
    {
        if (ConsumeStatus.HasValue)
        {
            return ConsumeStatus.Value;
        }

        VerificationEvaluationResult result = evaluateAttempt(Stored);
        if (Stored.Exists)
        {
            if (result.MarkUsedAtUtc.HasValue)
            {
                Stored.UsedAtUtc = result.MarkUsedAtUtc;
            }

            if (result.UpdatedFailedAttempts.HasValue)
            {
                Stored = new StoredVerificationCode(
                    Stored.Digest,
                    Stored.ExpiresAtUtc,
                    result.UpdatedFailedAttempts.Value,
                    Stored.UsedAtUtc,
                    result.InvalidatedAtUtc);
            }
        }

        return result.Status;
    }

    public AccountResult<LoginAccount> FindByLogin(string loginIdentifier)
    {
        if (Unavailable)
        {
            throw new InvalidOperationException("Account lookup is unavailable.");
        }

        LoginAccount account = new LoginAccount(
            42,
            "PlayerOne",
            "player@example.com",
            TestPasswordHash,
            Inactive ? "INACTIVE" : "ACTIVE",
            "en-US");
        return new AccountResult<LoginAccount>(account);
    }

    public AccountResult<LoginAccount> FindByEmail(string emailAddress)
    {
        throw new NotSupportedException();
    }

    public AccountResult<LoginAccount> FindById(long accountId)
    {
        throw new NotSupportedException();
    }

    public AccountStatus CheckRegistrationAvailability(string username, string emailAddress)
    {
        throw new NotSupportedException();
    }

    public AccountResult<long> CreateAccount(AccountRegistrationData registration)
    {
        throw new NotSupportedException();
    }

    public AccountStatus UpdatePasswordHash(long accountId, string newPasswordHash)
    {
        throw new NotSupportedException();
    }

    public AccountStatus DeactivateAccount(long accountId)
    {
        throw new NotSupportedException();
    }
}
