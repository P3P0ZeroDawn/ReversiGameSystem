using System;
using System.Data;
using System.Data.Common;
using System.IO;
using System.ServiceModel;
using System.ServiceModel.Channels;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Players;
using ReversiGameSystem.Server.Contracts.Faults;
using ReversiGameSystem.Server.ServiceApi;

namespace ReversiGameSystem.Server.Tests.UnitTests.Services;

[TestClass]
[TestCategory("Unit")]
public sealed class ServiceErrorBehaviorTests
{
    [TestMethod]
    public void Constructor_NullLogger_ThrowsArgumentNullException()
    {
        Action action = () => _ = new ServiceErrorBehavior(null!);

        Assert.Throws<ArgumentNullException>(action);
    }

    [TestMethod]
    public void ProvideFault_DeclaredBusinessFault_LeavesFaultMessageNull()
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();
        ServiceErrorBehavior behavior = new ServiceErrorBehavior(logger);
        FaultException<SessionFault> error = new FaultException<SessionFault>(
            new SessionFault
            {
                Reason = SessionFailure.InvalidSession
            },
            "Invalid session.");
        Message? fault = null;

        behavior.ProvideFault(error, MessageVersion.Soap12WSAddressing10, ref fault!);

        Assert.IsNull(fault);
    }

    [TestMethod]
    public void ProvideFault_UnexpectedException_CreatesFaultMessageWithoutPrivateDetails()
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();
        ServiceErrorBehavior behavior = new ServiceErrorBehavior(logger);
        InvalidOperationException error =
            new InvalidOperationException("private-provider-secret");
        Message? fault = null;
        bool expectedIsFault = true;
        bool expectedContainsSecret = false;

        behavior.ProvideFault(error, MessageVersion.Soap12WSAddressing10, ref fault!);

        Assert.IsNotNull(fault);
        bool actualIsFault = fault.IsFault;
        bool actualContainsSecret = fault.ToString().Contains("private-provider-secret");
        Assert.AreEqual(expectedIsFault, actualIsFault);
        Assert.AreEqual(expectedContainsSecret, actualContainsSecret);
    }

    [TestMethod]
    public void HandleError_DeclaredBusinessFault_ReturnsTrueWithoutLogging()
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();
        ServiceErrorBehavior behavior = new ServiceErrorBehavior(logger);
        FaultException<SessionFault> error = new FaultException<SessionFault>(
            new SessionFault
            {
                Reason = SessionFailure.MissingSessionToken
            },
            "Missing token.");
        int expectedLogCount = 0;

        bool actualHandled = behavior.HandleError(error);
        int actualLogCount = logger.ErrorCount;

        Assert.IsTrue(actualHandled);
        Assert.AreEqual(expectedLogCount, actualLogCount);
    }

    [TestMethod]
    public void HandleError_UnexpectedException_LogsOnceEvenIfInvokedTwice()
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();
        ServiceErrorBehavior behavior = new ServiceErrorBehavior(logger);
        InvalidOperationException error = new InvalidOperationException("Boom");
        int expectedLogCount = 1;

        bool actualFirstHandled = behavior.HandleError(error);
        bool actualSecondHandled = behavior.HandleError(error);
        int actualLogCount = logger.ErrorCount;

        Assert.IsTrue(actualFirstHandled);
        Assert.IsTrue(actualSecondHandled);
        Assert.AreEqual(expectedLogCount, actualLogCount);
    }

    [TestMethod]
    public void HandleError_FatalException_LogsAsCriticalAndReturnsFalse()
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();
        ServiceErrorBehavior behavior = new ServiceErrorBehavior(logger);
        OutOfMemoryException error = new OutOfMemoryException("Out of memory");
        int expectedLogCount = 1;

        bool actualHandled = behavior.HandleError(error);
        int actualLogCount = logger.CriticalCount;

        Assert.IsFalse(actualHandled);
        Assert.AreEqual(expectedLogCount, actualLogCount);
    }

    [TestMethod]
    public void HandleError_UnmappedCommunicationFailure_DoesNotLogOperationFailure()
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();
        ServiceErrorBehavior behavior = new ServiceErrorBehavior(logger);

        behavior.HandleError(new CommunicationException("The channel closed."));
        int actualLogCount = logger.ErrorCount;

        Assert.AreEqual(0, actualLogCount);
    }

    [TestMethod]
    public void HandleError_UnmappedTimeout_ReturnsHandled()
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();
        ServiceErrorBehavior behavior = new ServiceErrorBehavior(logger);

        bool actualHandled = behavior.HandleError(new TimeoutException("The channel timed out."));

        Assert.IsTrue(actualHandled);
    }

    [TestMethod]
    public void HandleError_UnmappedDisposedChannel_DoesNotLogOperationFailure()
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();
        ServiceErrorBehavior behavior = new ServiceErrorBehavior(logger);

        behavior.HandleError(new ObjectDisposedException("channel"));
        int actualLogCount = logger.ErrorCount;

        Assert.AreEqual(0, actualLogCount);
    }

    [TestMethod]
    [DataRow("AffectedAccountId")]
    [DataRow("ImageFailure")]
    public void ProvideFault_ImageFailureContext_OmitsInternalContext(string privateField)
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();
        ServiceErrorBehavior behavior = new ServiceErrorBehavior(logger);
        IOException error = new IOException("private-storage-location");
        error.Data[FailureContext.AffectedAccountIdKey] = 12L;
        error.Data[FailureContext.ImageFailureReasonKey] = ImageFailureReason.FileNotFound;
        Message? fault = null;
        try
        {
            behavior.ProvideFault(error, MessageVersion.Soap12WSAddressing10, ref fault!);
            string actualFault = TestAssert.IsNotNull(fault).ToString();

            Assert.DoesNotContain(privateField, actualFault);
        }
        finally
        {
            fault?.Close();
        }
    }

    [TestMethod]
    public void HandleError_ImageFailureContext_LogsOnlyOnce()
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();
        ServiceErrorBehavior behavior = new ServiceErrorBehavior(logger);
        IOException error = new IOException("private-storage-location");
        error.Data[FailureContext.AffectedAccountIdKey] = 12L;
        error.Data[FailureContext.ImageFailureReasonKey] = ImageFailureReason.FileNotFound;

        behavior.HandleError(error);
        behavior.HandleError(error);

        Assert.AreEqual(1, logger.ErrorCount);
    }

    [TestMethod]
    public void HandleError_NestedDatabaseException_LogsAsCritical()
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();
        ServiceErrorBehavior behavior = new ServiceErrorBehavior(logger);
        InvalidOperationException error = new InvalidOperationException(
            "Wrapper failure",
            new StubDbException("private-db-error"));

        bool actualHandled = behavior.HandleError(error);

        Assert.IsTrue(actualHandled);
        Assert.AreEqual(1, logger.CriticalCount);
        Assert.AreEqual(0, logger.ErrorCount);
    }

    [TestMethod]
    public void HandleError_DataException_LogsAsCritical()
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();
        ServiceErrorBehavior behavior = new ServiceErrorBehavior(logger);
        DataException error = new DataException("private-entity-error");

        bool actualHandled = behavior.HandleError(error);

        Assert.IsTrue(actualHandled);
        Assert.AreEqual(1, logger.CriticalCount);
        Assert.AreEqual(0, logger.ErrorCount);
    }

    [TestMethod]
    public void HandleError_UnexpectedNonDatabaseException_LogsAsError()
    {
        RecordingLoggerStub logger = new RecordingLoggerStub();
        ServiceErrorBehavior behavior = new ServiceErrorBehavior(logger);
        InvalidOperationException error = new InvalidOperationException("Unexpected state");

        bool actualHandled = behavior.HandleError(error);

        Assert.IsTrue(actualHandled);
        Assert.AreEqual(1, logger.ErrorCount);
        Assert.AreEqual(0, logger.CriticalCount);
    }

    private sealed class StubDbException : DbException
    {
        internal StubDbException(string message) : base(message)
        {
        }
    }

    private sealed class RecordingLoggerStub : ILogger<ServiceErrorBehavior>
    {
        internal int ErrorCount { get; private set; }

        internal int CriticalCount { get; private set; }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel == LogLevel.Error || logLevel == LogLevel.Critical;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Critical)
            {
                CriticalCount++;
            }
            else if (logLevel == LogLevel.Error)
            {
                ErrorCount++;
            }
        }
    }
}
