using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application;

[TestClass]
[TestCategory("Unit")]
public sealed class LoginAttemptLimiterTests
{
    private const int AllowedAttempts = 5;
    private const int ConcurrentAttempts = 20;
    private const int MaximumTrackedIdentities = 1024;
    private const string Identifier = "PlayerOne";
    private const long AccountId = 42;
    private readonly UtcClockStub _clock = new UtcClockStub();

    [TestMethod]
    public void Constructor_NullClock_ThrowsArgumentNullException()
    {
        Action createLimiter = () => new LoginAttemptLimiter(null!);

        Assert.Throws<ArgumentNullException>(createLimiter);
    }

    [TestMethod]
    public void RecordCodeIssuance_ConcurrentCalls_AllowsOnlyOne()
    {
        const int expectedIssuances = 1;
        LoginAccount account = CreateAccount();
        LoginAttemptLimiter limiter = new LoginAttemptLimiter(_clock);
        int acceptedIssuances = 0;

        Parallel.For(0, ConcurrentAttempts, attempt =>
        {
            if (limiter.RecordCodeIssuance(account))
            {
                Interlocked.Increment(ref acceptedIssuances);
            }
        });

        Assert.AreEqual(expectedIssuances, acceptedIssuances);
    }

    [TestMethod]
    public void RecordCodeIssuance_RejectedAttempt_DoesNotExtendWindow()
    {
        LoginAttemptLimiter limiter = new LoginAttemptLimiter(_clock);
        LoginAccount account = CreateAccount();
        DateTime issuedAtUtc = _clock.UtcNow;
        limiter.RecordCodeIssuance(account);
        _clock.UtcNow = issuedAtUtc.AddMinutes(1).AddTicks(-1);
        limiter.RecordCodeIssuance(account);
        _clock.UtcNow = issuedAtUtc.AddMinutes(1);

        bool accepted = limiter.RecordCodeIssuance(account);

        Assert.IsTrue(accepted);
    }

    [TestMethod]
    public void RecordCodeRequest_ConcurrentCalls_AllowsOnlyFive()
    {
        LoginAttemptLimiter limiter = new LoginAttemptLimiter(_clock);
        int acceptedAttempts = 0;

        Parallel.For(0, ConcurrentAttempts, attempt =>
        {
            if (limiter.RecordCodeRequest(null, Identifier))
            {
                Interlocked.Increment(ref acceptedAttempts);
            }
        });

        Assert.AreEqual(AllowedAttempts, acceptedAttempts);
    }

    [TestMethod]
    public void RecordCodeRequest_VerificationLimitReached_RejectsConcurrentRequests()
    {
        LoginAttemptLimiter limiter = new LoginAttemptLimiter(_clock);
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            limiter.RecordCodeVerification(null, Identifier);
        }
        int acceptedRequests = 0;
        const int expectedAcceptedRequests = 0;

        Parallel.For(0, ConcurrentAttempts, attempt =>
        {
            if (limiter.RecordCodeRequest(null, Identifier))
            {
                Interlocked.Increment(ref acceptedRequests);
            }
        });

        Assert.AreEqual(expectedAcceptedRequests, acceptedRequests);
    }

    [TestMethod]
    public void RecordCodeRequest_VerificationWindowExpired_AllowsWithoutExtendedWait()
    {
        LoginAttemptLimiter limiter = new LoginAttemptLimiter(_clock);
        DateTime windowStartUtc = _clock.UtcNow;
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            limiter.RecordCodeVerification(null, Identifier);
        }
        _clock.UtcNow = windowStartUtc.AddMinutes(1).AddTicks(-1);
        limiter.RecordCodeRequest(null, Identifier);
        _clock.UtcNow = windowStartUtc.AddMinutes(1);

        bool accepted = limiter.RecordCodeRequest(null, Identifier);

        Assert.IsTrue(accepted);
    }

    [TestMethod]
    public void RecordCodeVerification_ConcurrentCalls_AllowsOnlyFive()
    {
        LoginAttemptLimiter limiter = new LoginAttemptLimiter(_clock);
        int acceptedAttempts = 0;

        Parallel.For(0, ConcurrentAttempts, attempt =>
        {
            if (limiter.RecordCodeVerification(null, Identifier))
            {
                Interlocked.Increment(ref acceptedAttempts);
            }
        });

        Assert.AreEqual(AllowedAttempts, acceptedAttempts);
    }

    [TestMethod]
    public void RecordCodeRequest_UnknownIdentifier_NormalizesCaseAndWhitespace()
    {
        LoginAttemptLimiter limiter = new LoginAttemptLimiter(_clock);
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            limiter.RecordCodeRequest(null, Identifier);
        }

        bool accepted = limiter.RecordCodeRequest(null, " playerone ");

        Assert.IsFalse(accepted);
    }

    [TestMethod]
    public void RecordCodeRequest_RejectedAttempt_DoesNotExtendWindow()
    {
        LoginAttemptLimiter limiter = new LoginAttemptLimiter(_clock);
        DateTime windowStartUtc = _clock.UtcNow;
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            limiter.RecordCodeRequest(null, Identifier);
        }
        _clock.UtcNow = windowStartUtc.AddMinutes(1).AddTicks(-1);
        limiter.RecordCodeRequest(null, Identifier);
        _clock.UtcNow = windowStartUtc.AddMinutes(1);

        bool accepted = limiter.RecordCodeRequest(null, Identifier);

        Assert.IsTrue(accepted);
    }

    [TestMethod]
    public void RecordCodeRequest_LimitReached_DoesNotBlockOtherIdentity()
    {
        LoginAttemptLimiter limiter = new LoginAttemptLimiter(_clock);
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            limiter.RecordCodeRequest(null, Identifier);
        }

        bool accepted = limiter.RecordCodeRequest(null, "AnotherPlayer");

        Assert.IsTrue(accepted);
    }

    [TestMethod]
    public void RecordCodeRequest_IdentityCapacityReached_RejectsNewIdentity()
    {
        LoginAttemptLimiter limiter = new LoginAttemptLimiter(_clock);
        FillIdentityCapacity(limiter);

        bool accepted = limiter.RecordCodeRequest(null, Identifier);

        Assert.IsFalse(accepted);
    }

    [TestMethod]
    public void RecordCodeRequest_IdentityCapacityExpired_ReclaimsSpace()
    {
        LoginAttemptLimiter limiter = new LoginAttemptLimiter(_clock);
        FillIdentityCapacity(limiter);
        _clock.UtcNow = _clock.UtcNow.AddMinutes(1);

        bool accepted = limiter.RecordCodeRequest(null, Identifier);

        Assert.IsTrue(accepted);
    }

    private static LoginAccount CreateAccount()
    {
        return new LoginAccount(
            AccountId, Identifier, "player@example.com", string.Empty, "ACTIVE", "en-US");
    }

    private static void FillIdentityCapacity(LoginAttemptLimiter limiter)
    {
        for (int index = 0; index < MaximumTrackedIdentities; index++)
        {
            string identifier = index.ToString(CultureInfo.InvariantCulture);
            limiter.RecordCodeRequest(null, identifier);
        }
    }
}
