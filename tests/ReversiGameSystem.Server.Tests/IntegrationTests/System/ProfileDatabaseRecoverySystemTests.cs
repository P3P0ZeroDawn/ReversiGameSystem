using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Contracts.Accounts;
using ReversiGameSystem.Server.Contracts.Common;
using ReversiGameSystem.Server.Contracts.Players;
using ReversiGameSystem.Server.Contracts.Services;
using ReversiGameSystem.Server.ServiceApi;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.IntegrationTests.SystemTests;

[TestClass]
[DoNotParallelize]
[TestCategory("Integration")]
[TestCategory("System")]
[TestCategory("Database")]
public sealed class ProfileDatabaseRecoverySystemTests
{
    private const string PlayerUsername = "databaseRecovery";
    private const string PlayerEmail = "db.recovery@example.test";
    private const string PlayerPassword = "StrongPassword1!";
    private const string ProfileFailureCode = "PROFILE_OPERATION_FAILURE";
    private const string SafeFailureMessage = "The server could not complete the operation.";
    private const int ProviderInitialBlockingSeconds = 5;
    private const int RecoverySchedulingMarginSeconds = 1;
    private static readonly TimeSpan LogArrivalTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LogCheckInterval = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan ProviderRecoveryDelay = TimeSpan.FromSeconds(
        ProviderInitialBlockingSeconds + RecoverySchedulingMarginSeconds);

    private SystemTestHost _host = null!;
    private SystemTestHost.ClientChannelScope<IPlayerProfileService>? _profileScope;
    private AuthenticatedSession _session = null!;
    private readonly RecordingLogger<ServiceErrorBehavior> _errorLog =
        new RecordingLogger<ServiceErrorBehavior>();

    public TestContext TestContext { get; set; } = null!;

    private IPlayerProfileService ProfileChannel
    {
        get
        {
            return _profileScope?.Channel
                ?? throw new InvalidOperationException("The profile test channel is not open.");
        }
    }

    [TestInitialize]
    public void Initialize()
    {
        _host = new SystemTestHost(_errorLog);
        _session = _host.RegisterAndLogin(PlayerUsername, PlayerEmail, PlayerPassword);
        _profileScope = _host.OpenChannel<IPlayerProfileService>();
        PlayerProfile profile = ProfileChannel.GetPlayerProfile(_session.SessionToken, null);
        if (profile.Account.AccountId != _session.Account.AccountId)
        {
            throw new InvalidOperationException("The initial profile belongs to another account.");
        }
    }

    [TestCleanup]
    public void Cleanup()
    {
        List<Exception> failures = new List<Exception>();
        Action[] cleanupOperations =
        {
            () => _profileScope?.Dispose(),
            () => _host?.Dispose()
        };
        foreach (Action cleanup in cleanupOperations)
        {
            try
            {
                cleanup();
            }
            catch (Exception exception) when (exception is CommunicationException
                or TimeoutException or AggregateException)
            {
                failures.Add(exception);
            }
        }
        if (TestContext.CurrentTestOutcome != UnitTestOutcome.Passed)
        {
            foreach (RecordedLogEntry entry in _errorLog.Entries)
            {
                TestContext.WriteLine(entry.Message);
                if (entry.Exception != null)
                {
                    TestContext.WriteLine(FailureDiagnostics.Describe(entry.Exception));
                }
            }
        }
        if (failures.Count != 0)
        {
            AggregateException cleanupFailure = new AggregateException(
                "The profile test could not release all resources.",
                failures);
            TestContext.WriteLine(FailureDiagnostics.Describe(cleanupFailure));
            throw cleanupFailure;
        }
    }

    [TestMethod]
    public void GetProfile_DatabaseOffline_ReturnsTechnicalFailure()
    {
        FaultException<ServiceFault> failure = ReadProfileWhileOffline();

        Assert.AreEqual(ProfileFailureCode, failure.Detail.FailureCode);
    }

    [TestMethod]
    public void GetProfile_DatabaseOffline_ProvidesCorrelation()
    {
        FaultException<ServiceFault> failure = ReadProfileWhileOffline();

        Assert.IsFalse(string.IsNullOrWhiteSpace(failure.Detail.CorrelationId));
    }

    [TestMethod]
    public async Task GetProfile_DatabaseOffline_RecordsMatchingCorrelation()
    {
        FaultException<ServiceFault> failure = ReadProfileWhileOffline();
        string expectedCorrelation = failure.Detail.CorrelationId;
        if (string.IsNullOrWhiteSpace(expectedCorrelation))
        {
            throw new InvalidOperationException("The service fault has no correlation identifier.");
        }

        Stopwatch elapsed = Stopwatch.StartNew();
        bool recorded;
        do
        {
            recorded = _errorLog.Entries.Any(entry =>
                entry.Message.Contains(nameof(IPlayerProfileService.GetPlayerProfile))
                    && entry.Message.Contains(expectedCorrelation));
            if (!recorded)
            {
                await Task.Delay(LogCheckInterval, TestContext.CancellationToken);
            }
        }
        while (!recorded && elapsed.Elapsed < LogArrivalTimeout);

        Assert.IsTrue(recorded);
    }

    [TestMethod]
    public void GetProfile_DatabaseOffline_PreservesWcfChannel()
    {
        ReadProfileWhileOffline();

        CommunicationState actualState = _profileScope?.ChannelState
            ?? throw new InvalidOperationException("The profile test channel is not open.");

        Assert.AreEqual(CommunicationState.Opened, actualState);
    }

    [TestMethod]
    public void GetProfile_DatabaseOffline_ReturnsSafeFailureMessage()
    {
        FaultException<ServiceFault> failure = ReadProfileWhileOffline();

        Assert.AreEqual(SafeFailureMessage, failure.Message);
    }

    [TestMethod]
    public async Task GetProfile_DatabaseRestored_RecoversWithSameSessionAndChannel()
    {
        ReadProfileWhileOffline();

        _host.Database.BringOnline();
        await Task.Delay(ProviderRecoveryDelay, TestContext.CancellationToken);
        PlayerProfile actualProfile = ProfileChannel.GetPlayerProfile(_session.SessionToken, null);

        Assert.AreEqual(_session.Account.AccountId, actualProfile.Account.AccountId);
    }

    private FaultException<ServiceFault> ReadProfileWhileOffline()
    {
        _host.Database.TakeOffline();
        FaultException<ServiceFault>? failure = null;
        try
        {
            ProfileChannel.GetPlayerProfile(_session.SessionToken, null);
        }
        catch (FaultException<ServiceFault> exception)
        {
            failure = exception;
        }
        return failure
            ?? throw new InvalidOperationException("The offline database query did not fail.");
    }
}
