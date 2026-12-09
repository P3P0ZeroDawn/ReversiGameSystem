using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Verification;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.VerificationCodeServiceTests;

[TestClass]
[TestCategory("Unit")]
public sealed class FindActiveCodeTests : VerificationCodeServiceTestBase
{
    [TestMethod]
    public void FindActiveCode_MissingCode_ReturnsAbsentCode()
    {
        StoredVerificationCode code = Service.FindActiveCode(CreateLoginIdentity());

        Assert.IsFalse(code.Exists);
    }

    [TestMethod]
    public void FindActiveCode_ActiveCode_PreservesStoredState()
    {
        VerificationIdentity identity = CreateLoginIdentity();
        Repository.StoredCode = CreateStoredCode(identity);

        StoredVerificationCode code = Service.FindActiveCode(identity);

        Assert.AreSame(Repository.StoredCode, code);
    }

    [TestMethod]
    public void FindActiveCode_UsedCode_ReturnsAbsentCode()
    {
        VerificationIdentity identity = CreateLoginIdentity();
        Repository.StoredCode = CreateStoredCode(identity, usedAtUtc: Clock.UtcNow);

        StoredVerificationCode code = Service.FindActiveCode(identity);

        Assert.IsFalse(code.Exists);
    }

    [TestMethod]
    public void FindActiveCode_InvalidatedCode_ReturnsAbsentCode()
    {
        VerificationIdentity identity = CreateLoginIdentity();
        Repository.StoredCode = CreateStoredCode(identity, invalidatedAtUtc: Clock.UtcNow);

        StoredVerificationCode code = Service.FindActiveCode(identity);

        Assert.IsFalse(code.Exists);
    }

    [TestMethod]
    public void FindActiveCode_ExpiredCode_ReturnsAbsentCode()
    {
        VerificationIdentity identity = CreateLoginIdentity();
        Repository.StoredCode = CreateStoredCode(identity, expiresAtUtc: Clock.UtcNow);

        StoredVerificationCode code = Service.FindActiveCode(identity);

        Assert.IsFalse(code.Exists);
    }

    [TestMethod]
    public void FindActiveCode_ExhaustedAttempts_ReturnsAbsentCode()
    {
        const int maximumFailedAttempts = 5;
        VerificationIdentity identity = CreateLoginIdentity();
        Repository.StoredCode = CreateStoredCode(identity, failedAttempts: maximumFailedAttempts);

        StoredVerificationCode code = Service.FindActiveCode(identity);

        Assert.IsFalse(code.Exists);
    }
}
