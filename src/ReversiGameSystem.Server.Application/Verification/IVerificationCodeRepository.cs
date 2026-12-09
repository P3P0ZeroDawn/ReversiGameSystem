using System;

namespace ReversiGameSystem.Server.Application.Verification;

public interface IVerificationCodeRepository
{
    public void SavePendingCode(PendingVerificationCode pendingCode);

    public StoredVerificationCode ReadCode(string identityKey);

    public VerificationStatus ProcessVerificationAttempt(
        string identityKey,
        Func<StoredVerificationCode, VerificationEvaluationResult> evaluateAttempt);
}
