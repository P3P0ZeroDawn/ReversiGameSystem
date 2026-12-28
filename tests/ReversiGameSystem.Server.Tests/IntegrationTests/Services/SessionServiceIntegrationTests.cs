using System;
using System.ServiceModel;
using System.ServiceModel.Channels;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Verification;
using ReversiGameSystem.Server.Contracts;
using ReversiGameSystem.Server.Contracts.Common;
using ReversiGameSystem.Server.Contracts.Faults;
using ReversiGameSystem.Server.Contracts.Services;
using ReversiGameSystem.Server.ServiceApi;
using ContractAuthenticatedSession =
    ReversiGameSystem.Server.Contracts.Accounts.AuthenticatedSession;
using ContractGuestSession = ReversiGameSystem.Server.Contracts.Accounts.GuestSession;
using ContractIssuedVerificationCode =
    ReversiGameSystem.Server.Contracts.Accounts.IssuedVerificationCode;

namespace ReversiGameSystem.Server.Tests.IntegrationTests.Services;

[TestClass]
[TestCategory("Integration")]
public sealed class SessionServiceIntegrationTests
{
    private const string DefaultUsername = "PlayerOne";
    private const string DefaultPassword = "Password1!";
    private const string GuestBaseName = "Visitor";
    private const string ExpectedGuestDisplayName = "Guest-Visitor";

    private SessionTestContext _context = null!;
    private WcfChannelScope<ISessionService> _scope = null!;
    private ISessionService _channel = null!;

    [TestInitialize]
    public void Initialize()
    {
        _context = new SessionTestContext(CorrelationContext.GetOrCreate);
        SessionService service = new SessionService(
            _context.ApplicationService,
            NullLogger<SessionService>.Instance);
        _scope = WcfTestHostHelper.OpenChannel<ISessionService>(service, "Session");
        _channel = _scope.Channel;
    }

    [TestCleanup]
    public void Cleanup()
    {
        _scope.Dispose();
    }

    [TestMethod]
    public void RequestLoginCode_LimitReached_ReturnsRateLimitFaultThroughWcf()
    {
        const int AllowedAttempts = 5;
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            _context.ApplicationService.RequestLoginCode(DefaultUsername, "WrongPassword1!");
        }

        Action requestCode = () => _channel.RequestLoginCode(DefaultUsername, DefaultPassword);
        FaultException<SessionFault> failure =
            Assert.Throws<FaultException<SessionFault>>(requestCode);

        Assert.AreEqual(SessionFailure.RateLimitExceeded, failure.Detail.Reason);
    }

    [TestMethod]
    public void RequestLoginCode_SecondRequest_ResumesOriginalCodeThroughWcf()
    {
        ContractIssuedVerificationCode original = _channel.RequestLoginCode(
            DefaultUsername, DefaultPassword);

        ContractIssuedVerificationCode resumed = _channel.RequestLoginCode(
            DefaultUsername, DefaultPassword);

        Assert.AreEqual(original.ExpiresAtUtc, resumed.ExpiresAtUtc);
        Assert.IsTrue(resumed.IsReused);
        Assert.AreEqual(original.EmailCorrelationId, resumed.EmailCorrelationId);
    }

    [TestMethod]
    public void RequestLoginCode_FailedEmailAfterIssuanceWindow_ReturnsReplacementThroughWcf()
    {
        ContractIssuedVerificationCode original = _channel.RequestLoginCode(
            DefaultUsername, DefaultPassword);
        _context.EmailDeliveries.MarkFailed(original.EmailCorrelationId!);
        _context.UtcNow = _context.UtcNow.AddMinutes(1);

        ContractIssuedVerificationCode replacement = _channel.RequestLoginCode(
            DefaultUsername, DefaultPassword);

        Assert.AreNotEqual(original.EmailCorrelationId, replacement.EmailCorrelationId);
    }

    [TestMethod]
    public void RequestLoginCode_FailedEmailWithinIssuanceWindow_ReturnsRateLimitFaultThroughWcf()
    {
        ContractIssuedVerificationCode original = _channel.RequestLoginCode(
            DefaultUsername, DefaultPassword);
        _context.EmailDeliveries.MarkFailed(original.EmailCorrelationId!);

        Action requestCode = () => _channel.RequestLoginCode(DefaultUsername, DefaultPassword);
        FaultException<SessionFault> failure =
            Assert.Throws<FaultException<SessionFault>>(requestCode);

        Assert.AreEqual(SessionFailure.RateLimitExceeded, failure.Detail.Reason);
    }

    [TestMethod]
    public void CompleteLogin_AfterResumingLogin_AcceptsOriginalEmailedCode()
    {
        const long ExpectedAccountId = 42;
        _channel.RequestLoginCode(DefaultUsername, DefaultPassword);
        EmailMessage email = TestAssert.IsNotNull(_context.Email);
        string code = Regex.Match(email.Body, @"(?<!#)\b(\d{6})\b").Groups[1].Value;
        _channel.RequestLoginCode(DefaultUsername, DefaultPassword);

        ContractAuthenticatedSession session = _channel.CompleteLogin(DefaultUsername, code);

        Assert.AreEqual(ExpectedAccountId, session.Account.AccountId);
    }

    [TestMethod]
    public void CompleteLogin_FifthFailureAcrossMinutes_ReturnsExpiredFault()
    {
        const int PreviousFailures = 4;
        PrepareSpacedCodeFailures(PreviousFailures);

        Action completeLogin = () => _channel.CompleteLogin(DefaultUsername, string.Empty);
        FaultException<SessionFault> failure =
            Assert.Throws<FaultException<SessionFault>>(completeLogin);

        Assert.AreEqual(SessionFailure.ExpiredVerificationCode, failure.Detail.Reason);
    }

    [TestMethod]
    public void CompleteLogin_ExhaustedCodeAfterRateWindow_StillReturnsExpiredFault()
    {
        const int FailedAttempts = 5;
        PrepareSpacedCodeFailures(FailedAttempts);
        _context.UtcNow = _context.UtcNow.AddMinutes(1);

        Action completeLogin = () => _channel.CompleteLogin(DefaultUsername, string.Empty);
        FaultException<SessionFault> failure =
            Assert.Throws<FaultException<SessionFault>>(completeLogin);

        Assert.AreEqual(SessionFailure.ExpiredVerificationCode, failure.Detail.Reason);
    }

    [TestMethod]
    public void CompleteLogin_LimitReached_ReturnsRateLimitFaultThroughWcf()
    {
        const int AllowedAttempts = 5;
        _context.ConsumeStatus = VerificationStatus.Invalid;
        for (int attempt = 0; attempt < AllowedAttempts; attempt++)
        {
            _context.ApplicationService.CompleteLogin(DefaultUsername, "000001");
        }

        Action completeLogin = () => _channel.CompleteLogin(DefaultUsername, "000001");
        FaultException<SessionFault> failure =
            Assert.Throws<FaultException<SessionFault>>(completeLogin);

        Assert.AreEqual(SessionFailure.RateLimitExceeded, failure.Detail.Reason);
    }

    [TestMethod]
    public void RequestLoginCode_WcfCorrelation_IsPreservedInEmail()
    {
        const string ExpectedCorrelationId = "512b234b-c915-4ab8-924b-98abb1e5133a";
        using OperationContextScope context = new OperationContextScope(_scope.ContextChannel);
        MessageHeader header = MessageHeader.CreateHeader(
            "CorrelationId", ContractNamespaces.Diagnostics, ExpectedCorrelationId);
        OperationContext.Current.OutgoingMessageHeaders.Add(header);

        _channel.RequestLoginCode(DefaultUsername, DefaultPassword);
        EmailMessage actualEmail = TestAssert.IsNotNull(_context.Email);

        Assert.AreEqual(ExpectedCorrelationId, actualEmail.CorrelationId);
    }

    [TestMethod]
    public void RequestLoginCode_ThroughWcfChannel_ReturnsExpiryWithoutCreatingSession()
    {
        DateTime expectedExpiry = _context.UtcNow.AddMinutes(5);

        ContractIssuedVerificationCode actualIssued = _channel.RequestLoginCode(
            DefaultUsername, DefaultPassword);

        Assert.AreEqual(expectedExpiry, actualIssued.ExpiresAtUtc);
        Assert.IsNotNull(_context.Email);
        Assert.IsNull(_context.Stored.UsedAtUtc);
    }

    [TestMethod]
    public void CompleteLogin_ThroughWcfChannel_CreatesMappedSessionAndRevokesIt()
    {
        long expectedAccountId = 42L;
        string expectedLocale = "en-US";
        SessionStatus expectedActiveStatus = SessionStatus.Success;
        SessionStatus expectedClosedStatus = SessionStatus.InvalidSession;
        _channel.RequestLoginCode(DefaultUsername, DefaultPassword);
        EmailMessage deliveredEmail = TestAssert.IsNotNull(_context.Email);
        string deliveredCode = Regex
            .Match(deliveredEmail.Body, @"(?<!#)\b(\d{6})\b")
            .Groups[1]
            .Value;

        ContractAuthenticatedSession session =
            _channel.CompleteLogin(DefaultUsername, deliveredCode);
        long actualAccountId = session.Account.AccountId;
        string actualLocale = session.PreferredLocaleCode;
        SessionStatus actualActiveStatus =
            _context.Sessions.FindAuthenticated(session.SessionToken).Status;
        _channel.CloseSession(session.SessionToken);
        SessionStatus actualClosedStatus =
            _context.Sessions.FindAuthenticated(session.SessionToken).Status;

        Assert.AreEqual(expectedAccountId, actualAccountId);
        Assert.AreEqual(expectedLocale, actualLocale);
        Assert.AreEqual(expectedActiveStatus, actualActiveStatus);
        Assert.AreEqual(expectedClosedStatus, actualClosedStatus);
    }

    [TestMethod]
    public void RequestLoginCode_InvalidCredentialsThroughWcf_ReturnsTypedSessionFault()
    {
        SessionFailure expectedReason = SessionFailure.InvalidCredentials;
        CommunicationState expectedChannelState = CommunicationState.Opened;
        Action action = () => _channel.RequestLoginCode(DefaultUsername, "wrong");

        FaultException<SessionFault> fault =
            Assert.Throws<FaultException<SessionFault>>(action);
        SessionFailure actualReason = fault.Detail.Reason;
        CommunicationState actualChannelState = _scope.ChannelState;

        Assert.AreEqual(expectedReason, actualReason);
        Assert.AreEqual(expectedChannelState, actualChannelState);
        Assert.IsNull(_context.Email);
    }

    [TestMethod]
    public void RequestLoginCode_DeliveryTimeoutThroughWcf_ReturnsSanitizedServiceFault()
    {
        _context.FailDelivery = true;
        bool expectedContainsSecret = false;
        Action action = () => _channel.RequestLoginCode(DefaultUsername, DefaultPassword);

        FaultException<ServiceFault> fault =
            Assert.Throws<FaultException<ServiceFault>>(action);
        bool actualContainsSecret = fault.ToString().Contains("Private provider diagnostic");

        Assert.AreEqual(expectedContainsSecret, actualContainsSecret);
        Assert.IsNull(_context.Pending);
    }

    [TestMethod]
    public void CompleteLogin_ExpiredCodeThroughWcf_ReturnsTypedExpiryFault()
    {
        _context.ConsumeStatus = VerificationStatus.Expired;
        SessionFailure expectedReason = SessionFailure.ExpiredVerificationCode;
        CommunicationState expectedChannelState = CommunicationState.Opened;
        Action action = () => _channel.CompleteLogin(DefaultUsername, "000012");

        FaultException<SessionFault> fault =
            Assert.Throws<FaultException<SessionFault>>(action);
        SessionFailure actualReason = fault.Detail.Reason;
        CommunicationState actualChannelState = _scope.ChannelState;

        Assert.AreEqual(expectedReason, actualReason);
        Assert.AreEqual(expectedChannelState, actualChannelState);
    }

    [TestMethod]
    public void OpenGuestSession_ThroughWcfChannel_ReservesAndReleasesName()
    {
        SessionFailure expectedDuplicateReason = SessionFailure.GuestNameUnavailable;
        bool expectedActiveAfterOpen = true;
        bool expectedActiveAfterClose = false;

        ContractGuestSession guest = _channel.OpenGuestSession(GuestBaseName);
        string actualDisplayName = guest.DisplayName;
        bool actualActiveAfterOpen = _context.Sessions.IsGuestActive(guest.SessionToken);
        Action duplicateAction = () => _channel.OpenGuestSession("visitor");
        FaultException<SessionFault> fault =
            Assert.Throws<FaultException<SessionFault>>(duplicateAction);
        SessionFailure actualDuplicateReason = fault.Detail.Reason;
        _channel.CloseSession(guest.SessionToken);
        bool actualActiveAfterClose = _context.Sessions.IsGuestActive(guest.SessionToken);
        ContractGuestSession reopened = _channel.OpenGuestSession(GuestBaseName);
        string actualReopenedDisplayName = reopened.DisplayName;

        Assert.AreEqual(ExpectedGuestDisplayName, actualDisplayName);
        Assert.AreEqual(expectedActiveAfterOpen, actualActiveAfterOpen);
        Assert.AreEqual(expectedDuplicateReason, actualDuplicateReason);
        Assert.AreEqual(expectedActiveAfterClose, actualActiveAfterClose);
        Assert.AreEqual(ExpectedGuestDisplayName, actualReopenedDisplayName);
    }

    [TestMethod]
    public void CloseSession_EmptyTokenThroughWcf_ReturnsTypedFault()
    {
        SessionFailure expectedReason = SessionFailure.MissingSessionToken;
        CommunicationState expectedChannelState = CommunicationState.Opened;
        Action action = () => _channel.CloseSession(string.Empty);

        FaultException<SessionFault> fault =
            Assert.Throws<FaultException<SessionFault>>(action);
        SessionFailure actualReason = fault.Detail.Reason;
        CommunicationState actualChannelState = _scope.ChannelState;

        Assert.AreEqual(expectedReason, actualReason);
        Assert.AreEqual(expectedChannelState, actualChannelState);
    }
    private void PrepareSpacedCodeFailures(int failedAttempts)
    {
        const int SecondsBetweenAttempts = 40;
        _channel.RequestLoginCode(DefaultUsername, DefaultPassword);
        for (int attempt = 0; attempt < failedAttempts; attempt++)
        {
            _context.ApplicationService.CompleteLogin(DefaultUsername, string.Empty);
            _context.UtcNow = _context.UtcNow.AddSeconds(SecondsBetweenAttempts);
        }
    }
}
