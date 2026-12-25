using System;
using System.ServiceModel;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Infrastructure;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class RemoteCallTests
{
    private const string UnusedEndpoint = "net.tcp://localhost:1/UnusedPreferences";

    [TestMethod]
    public void SendServiceCall_Timeout_PreservesCauseAndAddsCorrelation()
    {
        TimeoutException originalFailure = new TimeoutException("Timeout test.");
        void SendRequest()
        {
            SendFailingRequest(originalFailure);
        }

        TimeoutException reportedFailure = Assert.Throws<TimeoutException>(SendRequest);

        Assert.IsTrue(ReferenceEquals(originalFailure, reportedFailure.InnerException));
        Assert.Contains("CorrelationId:", reportedFailure.Message);
    }

    [TestMethod]
    public void SendServiceCall_ConnectionFailure_PreservesCauseAndAddsCorrelation()
    {
        CommunicationException originalFailure = new CommunicationException("Connection test.");
        void SendRequest()
        {
            SendFailingRequest(originalFailure);
        }

        CommunicationException reportedFailure =
            Assert.Throws<CommunicationException>(SendRequest);

        Assert.IsTrue(ReferenceEquals(originalFailure, reportedFailure.InnerException));
        Assert.Contains("CorrelationId:", reportedFailure.Message);
    }

    [TestMethod]
    public void SendServiceCall_ProgrammingFailure_PropagatesOriginalException()
    {
        InvalidOperationException originalFailure = new InvalidOperationException("State test.");
        void SendRequest()
        {
            SendFailingRequest(originalFailure);
        }

        InvalidOperationException reportedFailure =
            Assert.Throws<InvalidOperationException>(SendRequest);

        Assert.IsTrue(ReferenceEquals(originalFailure, reportedFailure));
    }

    private static void SendFailingRequest(Exception failure)
    {
        using Proxy.PlayerPreferencesServiceClient client =
            new Proxy.PlayerPreferencesServiceClient(new NetTcpBinding(SecurityMode.None),
                new EndpointAddress(UnusedEndpoint));
        Task<int> FailRequest()
        {
            return Task.FromException<int>(failure);
        }
        RemoteCall.SendServiceCall(client, FailRequest,
            NullLogger<Proxy.PlayerPreferencesServiceClient>.Instance)
            .GetAwaiter().GetResult();
    }

    [TestMethod]
    [DataRow("ChangeUsername")]
    [DataRow("UpdateProfileImage")]
    [DataRow("ChangePassword")]
    [DataRow("DeactivateAccount")]
    public void SendServiceCall_ConnectionFails_LogsAffectedOperation(string operationName)
    {
        using Proxy.PlayerPreferencesServiceClient client =
            new Proxy.PlayerPreferencesServiceClient(new NetTcpBinding(SecurityMode.None),
                new EndpointAddress(UnusedEndpoint));
        OperationLoggerStub logger = new OperationLoggerStub();
        void SendRequest()
        {
            RemoteCall.SendServiceCall(client, FailRequest, logger, operationName)
                .GetAwaiter().GetResult();
        }
        Task FailRequest()
        {
            return Task.FromException(new CommunicationException("Connection test."));
        }

        string actualMessage = string.Empty;
        try
        {
            SendRequest();
        }
        catch (CommunicationException)
        {
            actualMessage = logger.Message;
        }

        Assert.Contains(operationName, actualMessage);
    }

    private sealed class OperationLoggerStub : ILogger<Proxy.PlayerPreferencesServiceClient>
    {
        internal string Message { get; private set; } = string.Empty;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return NullLogger<Proxy.PlayerPreferencesServiceClient>.Instance.BeginScope(state);
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Message = formatter(state, exception);
        }
    }
}
