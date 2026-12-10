using System;
using System.Data.Common;
using System.Linq;
using System.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Host;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests.Host;

[TestClass]
[TestCategory("Unit")]
public sealed class PeriodicTaskRunnerTests
{
    private const string OperationName = "TestPeriodicOperation";
    private static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan CompletionTimeout = TimeSpan.FromSeconds(5);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow(" ")]
    public void Constructor_MissingOperation_RejectsConfiguration(string? operation)
    {
        Action create = () => _ = new PeriodicTaskRunner(operation!, TickInterval,
            CompleteOperation, NullLogger.Instance);

        Assert.Throws<ArgumentException>(create);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    public void Constructor_NonPositiveInterval_RejectsConfiguration(int milliseconds)
    {
        Action create = () => _ = new PeriodicTaskRunner(OperationName,
            TimeSpan.FromMilliseconds(milliseconds), CompleteOperation, NullLogger.Instance);

        Assert.Throws<ArgumentOutOfRangeException>(create);
    }

    [TestMethod]
    public void Constructor_MissingAction_RejectsConfiguration()
    {
        Action create = () => _ = new PeriodicTaskRunner(OperationName, TickInterval,
            null!, NullLogger.Instance);

        Assert.Throws<ArgumentNullException>(create);
    }

    [TestMethod]
    public void Constructor_MissingLogger_RejectsConfiguration()
    {
        Action create = () => _ = new PeriodicTaskRunner(OperationName, TickInterval,
            CompleteOperation, null!);

        Assert.Throws<ArgumentNullException>(create);
    }

    [TestMethod]
    public void Start_DisposedRunner_RejectsRestart()
    {
        PeriodicTaskRunner runner = new PeriodicTaskRunner(OperationName, TickInterval,
            CompleteOperation, NullLogger.Instance);
        runner.Dispose();
        runner.Dispose();

        Assert.Throws<ObjectDisposedException>(runner.Start);
    }

    [TestMethod]
    public void Tick_FailedAction_LogsOriginalException()
    {
        InvalidOperationException failure = new InvalidOperationException("Test action failure.");
        RecordingLogger<PeriodicTaskRunner> logger = new RecordingLogger<PeriodicTaskRunner>();
        using PeriodicTaskRunner runner = new PeriodicTaskRunner(OperationName, TickInterval,
            () => throw failure, logger);

        runner.Start();
        if (!SpinWait.SpinUntil(() => logger.Entries.Count > 0, CompletionTimeout))
        {
            throw new TimeoutException("The periodic failure was not recorded.");
        }
        runner.Dispose();

        Assert.AreSame(failure, logger.Entries.First().Exception);
    }

    [TestMethod]
    public void Tick_FailedAction_ContinuesOnNextTick()
    {
        using ManualResetEventSlim nextTick = new ManualResetEventSlim();
        int calls = 0;
        void FailOnce()
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                throw new InvalidOperationException("Test action failure.");
            }
            nextTick.Set();
        }
        using PeriodicTaskRunner runner = new PeriodicTaskRunner(OperationName, TickInterval,
            FailOnce, NullLogger.Instance);

        runner.Start();
        bool resumed = nextTick.Wait(CompletionTimeout, TestContext.CancellationToken);
        runner.Dispose();

        Assert.IsTrue(resumed);
    }

    [TestMethod]
    public void Tick_DatabaseFailure_LogsCriticalSeverity()
    {
        DbExceptionStub failure = new DbExceptionStub("Simulated database failure.");
        RecordingLogger<PeriodicTaskRunner> logger = new RecordingLogger<PeriodicTaskRunner>();
        using PeriodicTaskRunner runner = new PeriodicTaskRunner(OperationName, TickInterval,
            () => throw failure, logger);

        runner.Start();
        if (!SpinWait.SpinUntil(() => logger.Entries.Count > 0, CompletionTimeout))
        {
            throw new TimeoutException("The periodic database failure was not recorded.");
        }
        runner.Dispose();

        Assert.AreEqual(LogLevel.Critical, logger.Entries.First().Level);
    }

    [TestMethod]
    public void Tick_NonCriticalFailure_LogsErrorSeverity()
    {
        InvalidOperationException failure = new InvalidOperationException("Test action failure.");
        RecordingLogger<PeriodicTaskRunner> logger = new RecordingLogger<PeriodicTaskRunner>();
        using PeriodicTaskRunner runner = new PeriodicTaskRunner(OperationName, TickInterval,
            () => throw failure, logger);

        runner.Start();
        if (!SpinWait.SpinUntil(() => logger.Entries.Count > 0, CompletionTimeout))
        {
            throw new TimeoutException("The periodic failure was not recorded.");
        }
        runner.Dispose();

        Assert.AreEqual(LogLevel.Error, logger.Entries.First().Level);
    }

    private sealed class DbExceptionStub : DbException
    {
        internal DbExceptionStub(string message) : base(message)
        {
        }
    }

    private static void CompleteOperation()
    {
    }
}
