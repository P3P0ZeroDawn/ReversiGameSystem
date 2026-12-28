using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using ReversiGameSystem.Server.Application.Common;

namespace ReversiGameSystem.Server.Application.Verification;

public sealed class VerificationCodeService
{
    private const int VerificationCodeLength = 6;
    private const int MaximumFailedAttempts = 5;
    private const int RandomSampleByteLength = 4;
    private const uint VerificationCodeRange = 1000000;
    private const uint UnbiasedRandomLimit =
        uint.MaxValue - (uint.MaxValue % VerificationCodeRange);
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);
    private readonly object _syncRoot = new object();
    private readonly Dictionary<string, (string CorrelationId, DateTime ExpiresAtUtc)>
        _activeEmailReferences =
            new Dictionary<string, (string CorrelationId, DateTime ExpiresAtUtc)>(
                StringComparer.Ordinal);
    private readonly VerificationCodeProtector _protector;
    private readonly IVerificationCodeRepository _repository;
    private readonly ITemplatedEmailSender _emailSender;
    private readonly IUtcClock _clock;

    public VerificationCodeService(
        VerificationCodeProtector protector,
        IVerificationCodeRepository repository,
        ITemplatedEmailSender emailSender,
        IUtcClock clock)
    {
        _protector = protector ?? throw new ArgumentNullException(nameof(protector));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _emailSender = emailSender ?? throw new ArgumentNullException(nameof(emailSender));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public DateTime CalculatePlausibleExpirationUtc()
    {
        DateTime expirationUtc = _clock.UtcNow.Add(CodeLifetime);
        return expirationUtc;
    }

    public StoredVerificationCode FindActiveCode(VerificationIdentity identity)
    {
        if (identity == null)
        {
            throw new ArgumentNullException(nameof(identity));
        }

        StoredVerificationCode code = _repository.ReadCode(identity.Key);
        if (code.Exists && (code.ExpiresAtUtc <= _clock.UtcNow
            || code.UsedAtUtc.HasValue || code.InvalidatedAtUtc.HasValue
            || code.FailedAttempts >= MaximumFailedAttempts))
        {
            return new StoredVerificationCode();
        }

        if (code.Exists && identity.Purpose != VerificationPurpose.PasswordReset)
        {
            code.EmailCorrelationId = FindActiveEmailCorrelationId(identity.Key);
        }

        return code;
    }

    public IssuedVerificationCode IssueVerificationCode(VerificationIdentity identity)
    {
        if (identity == null)
        {
            throw new ArgumentNullException(nameof(identity));
        }

        string verificationCode = GenerateSixDigitCode();
        DateTime createdAtUtc = _clock.UtcNow;
        DateTime expiresAtUtc = createdAtUtc.Add(CodeLifetime);
        bool isDeliveryStatusTracked = identity.Purpose != VerificationPurpose.PasswordReset;
        PendingVerificationCode pendingCode = new PendingVerificationCode
        {
            IdentityKey = identity.Key,
            RecipientAddress = identity.RecipientAddress,
            Purpose = identity.Purpose,
            CreatedAtUtc = createdAtUtc,
            Digest = _protector.ComputeCodeDigest(identity.Key, verificationCode),
            ExpiresAtUtc = expiresAtUtc
        };

        using IEmailDelivery delivery = ReserveVerificationEmail(
            identity, verificationCode, expiresAtUtc);
        _repository.SavePendingCode(pendingCode);
        delivery.ConfirmDelivery();
        string? emailCorrelationId = null;
        if (isDeliveryStatusTracked)
        {
            emailCorrelationId = delivery.CorrelationId;
            RecordActiveEmailReference(identity.Key, emailCorrelationId, expiresAtUtc);
        }

        return new IssuedVerificationCode(expiresAtUtc, isReused: false, emailCorrelationId);
    }

    public VerificationStatus VerifyCode(VerificationIdentity identity, string submittedCode)
    {
        if (identity == null)
        {
            throw new ArgumentNullException(nameof(identity));
        }

        string normalizedCandidateCode = submittedCode ?? string.Empty;
        if (normalizedCandidateCode.Length > VerificationCodeLength)
        {
            normalizedCandidateCode = string.Empty;
        }

        byte[] candidateDigest = _protector.ComputeCodeDigest(
            identity.Key, normalizedCandidateCode);
        DateTime evaluationTimeUtc = _clock.UtcNow;
        VerificationStatus status = _repository.ProcessVerificationAttempt(
            identity.Key,
            storedCode => EvaluateAttempt(storedCode, candidateDigest, evaluationTimeUtc));
        return status;
    }

    private IEmailDelivery ReserveVerificationEmail(
        VerificationIdentity identity,
        string verificationCode,
        DateTime expiresAtUtc)
    {
        bool isDeliveryStatusTracked = identity.Purpose != VerificationPurpose.PasswordReset;
        string templateName = GetTemplateName(identity.Purpose);
        Dictionary<string, string> templateValues =
            new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Locale", identity.PreferredLocaleCode },
            { "VerificationCode", verificationCode },
            { "ExpiresAtUtc", expiresAtUtc.ToString("O", CultureInfo.InvariantCulture) },
            { "TimeZoneId", identity.TimeZoneId ?? string.Empty },
            { "CodeLifetimeMinutes", CodeLifetime.TotalMinutes.ToString(
                CultureInfo.InvariantCulture) }
        };

        return _emailSender.ReserveTemplatedEmail(
            identity.RecipientAddress,
            templateName,
            templateValues,
            expiresAtUtc,
            isDeliveryStatusTracked);
    }

    private void RecordActiveEmailReference(
        string identityKey,
        string correlationId,
        DateTime expiresAtUtc)
    {
        DateTime utcNow = _clock.UtcNow;
        lock (_syncRoot)
        {
            RemoveExpiredEmailReferences(utcNow);
            _activeEmailReferences[identityKey] = (correlationId, expiresAtUtc);
        }
    }

    private string? FindActiveEmailCorrelationId(string identityKey)
    {
        DateTime utcNow = _clock.UtcNow;
        string? correlationId = null;
        lock (_syncRoot)
        {
            RemoveExpiredEmailReferences(utcNow);
            if (_activeEmailReferences.TryGetValue(
                identityKey,
                out (string CorrelationId, DateTime ExpiresAtUtc) entry))
            {
                correlationId = entry.CorrelationId;
            }
        }

        return correlationId;
    }

    private void RemoveExpiredEmailReferences(DateTime utcNow)
    {
        List<string> expiredKeys = new List<string>();
        foreach (KeyValuePair<string, (string CorrelationId, DateTime ExpiresAtUtc)> item
            in _activeEmailReferences)
        {
            if (item.Value.ExpiresAtUtc <= utcNow)
            {
                expiredKeys.Add(item.Key);
            }
        }

        for (int index = 0; index < expiredKeys.Count; index++)
        {
            _activeEmailReferences.Remove(expiredKeys[index]);
        }
    }

    private static VerificationEvaluationResult EvaluateAttempt(
        StoredVerificationCode storedCode,
        byte[] candidateDigest,
        DateTime evaluationTimeUtc)
    {
        if (!storedCode.Exists || storedCode.UsedAtUtc.HasValue)
        {
            return new VerificationEvaluationResult(VerificationStatus.Invalid);
        }

        if (storedCode.FailedAttempts >= MaximumFailedAttempts)
        {
            return new VerificationEvaluationResult(VerificationStatus.AttemptsExhausted);
        }

        if (storedCode.InvalidatedAtUtc.HasValue)
        {
            return new VerificationEvaluationResult(VerificationStatus.Invalid);
        }

        if (storedCode.ExpiresAtUtc <= evaluationTimeUtc)
        {
            return new VerificationEvaluationResult(VerificationStatus.Expired);
        }

        if (AreDigestsEqual(storedCode.Digest, candidateDigest))
        {
            VerificationEvaluationResult acceptedResult =
                new VerificationEvaluationResult(evaluationTimeUtc);
            return acceptedResult;
        }

        int updatedFailedAttempts = storedCode.FailedAttempts + 1;
        DateTime? invalidatedAtUtc = updatedFailedAttempts >= MaximumFailedAttempts
            ? evaluationTimeUtc
            : (DateTime?)null;
        VerificationEvaluationResult failedResult = new VerificationEvaluationResult(
            updatedFailedAttempts,
            invalidatedAtUtc);
        return failedResult;
    }

    private static bool AreDigestsEqual(byte[] storedDigest, byte[] candidateDigest)
    {
        if (storedDigest.Length != candidateDigest.Length)
        {
            return false;
        }

        int difference = 0;
        for (int index = 0; index < storedDigest.Length; index++)
        {
            difference |= storedDigest[index] ^ candidateDigest[index];
        }

        bool isMatch = difference == 0;
        return isMatch;
    }

    private static string GetTemplateName(VerificationPurpose purpose)
    {
        string templateName = purpose switch
        {
            VerificationPurpose.Login => EmailTemplateNames.VerificationLogin,
            VerificationPurpose.Registration => EmailTemplateNames.VerificationRegistration,
            VerificationPurpose.PasswordReset => EmailTemplateNames.VerificationPasswordReset,
            _ => throw new ArgumentOutOfRangeException(
                nameof(purpose), "Unsupported verification purpose.")
        };
        return templateName;
    }

    private static string GenerateSixDigitCode()
    {
        byte[] bytes = new byte[RandomSampleByteLength];
        using (RandomNumberGenerator random = RandomNumberGenerator.Create())
        {
            uint value;
            do
            {
                random.GetBytes(bytes);
                value = BitConverter.ToUInt32(bytes, 0);
            }
            while (value >= UnbiasedRandomLimit);

            string formattedCode = (value % VerificationCodeRange).ToString(
                "D" + VerificationCodeLength.ToString(CultureInfo.InvariantCulture),
                CultureInfo.InvariantCulture);
            return formattedCode;
        }
    }
}
