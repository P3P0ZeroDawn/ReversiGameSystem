using System;
using ReversiGameSystem.Server.Application.Verification;

namespace ReversiGameSystem.Server.Tests.TestDoubles;

internal sealed class VerificationCodeRepositoryStub : IVerificationCodeRepository
{
    private PendingVerificationCode? _storedPendingCode;
    internal VerificationStatus VerificationResult { get; set; } = VerificationStatus.Accepted;

    internal StoredVerificationCode? StoredCode { get; set; }

    internal VerificationEvaluationResult? LastEvaluationResult { get; private set; }

    internal Exception? SaveFailure { get; set; }

    internal Exception? VerificationFailure { get; set; }

    internal Action? OnVerificationAttempt { get; set; }

    internal PendingVerificationCode? LastSavedCode { get; private set; }

    internal string? LastVerifiedIdentityKey { get; private set; }

    internal int SaveCallCount { get; private set; }

    internal int VerificationCallCount { get; private set; }

    public void SavePendingCode(PendingVerificationCode pendingCode)
    {
        SaveCallCount++;
        LastSavedCode = pendingCode;
        if (SaveFailure != null)
        {
            throw SaveFailure;
        }
        _storedPendingCode = pendingCode;
    }

    public StoredVerificationCode ReadCode(string identityKey)
    {
        StoredVerificationCode code = StoredCode ?? new StoredVerificationCode();
        if (StoredCode == null && _storedPendingCode != null
            && _storedPendingCode.IdentityKey == identityKey)
        {
            code = new StoredVerificationCode(
                _storedPendingCode.Digest, _storedPendingCode.ExpiresAtUtc, 0, null, null);
        }
        return code;
    }

    public VerificationStatus ProcessVerificationAttempt(
        string identityKey,
        Func<StoredVerificationCode, VerificationEvaluationResult> evaluateAttempt)
    {
        VerificationCallCount++;
        LastVerifiedIdentityKey = identityKey;
        OnVerificationAttempt?.Invoke();
        if (VerificationFailure != null)
        {
            throw VerificationFailure;
        }

        if (StoredCode != null)
        {
            LastEvaluationResult = evaluateAttempt(StoredCode);
            return LastEvaluationResult.Status;
        }

        return VerificationResult;
    }
}
