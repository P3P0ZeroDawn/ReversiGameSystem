using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Features.Matches;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class MatchObservationRecoveryIntegrationTests
{
    private const long MatchId = 19;
    private const long UpdatedStateVersion = 2;
    private const int ExpectedHistoryReads = 2;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RecoverObserverConnection_ChannelRestored_LoadsLatestState(
        bool disconnectFirstAttempt)
    {
        using ObserverRecoveryScenario scenario = new ObserverRecoveryScenario();
        await scenario.PrepareRecovery(disconnectFirstAttempt);
        long expectedVersion = UpdatedStateVersion;

        await scenario.Observer.RecoverObserverConnection();
        long actualVersion = scenario.Observer.State.Version;

        Assert.AreEqual(expectedVersion, actualVersion);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RecoverObserverConnection_ChannelRestored_QueriesMoveHistoryAgain(
        bool disconnectFirstAttempt)
    {
        using ObserverRecoveryScenario scenario = new ObserverRecoveryScenario();
        await scenario.PrepareRecovery(disconnectFirstAttempt);
        int expectedHistoryReads = ExpectedHistoryReads;

        await scenario.Observer.RecoverObserverConnection();
        int actualHistoryReads = scenario.Service.MoveHistoryCalls;

        Assert.AreEqual(expectedHistoryReads, actualHistoryReads);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RecoverObserverConnection_ChannelRestored_ClearsConnectionMessage(
        bool disconnectFirstAttempt)
    {
        using ObserverRecoveryScenario scenario = new ObserverRecoveryScenario();
        await scenario.PrepareRecovery(disconnectFirstAttempt);
        string expectedMessage = string.Empty;

        await scenario.Observer.RecoverObserverConnection();
        string actualMessage = scenario.Observer.ConnectionMessage;

        Assert.AreEqual(expectedMessage, actualMessage);
    }

    private sealed class ObserverRecoveryScenario : IDisposable
    {
        internal ObserverRecoveryScenario()
        {
            Service = new ObservableGameplayServiceStub();
            bool observerCreated = false;
            try
            {
                Observer = new MatchObservationViewModel(Service.Gameplay,
                    ObservableGameplayServiceStub.CreateSession(), MatchId);
                observerCreated = true;
            }
            finally
            {
                if (!observerCreated)
                {
                    Service.Dispose();
                }
            }
        }

        internal ObservableGameplayServiceStub Service { get; }

        internal MatchObservationViewModel Observer { get; }

        internal async Task PrepareRecovery(bool disconnectFirstAttempt)
        {
            await Observer.StartObservingMatch();
            Service.StateVersion = UpdatedStateVersion;
            Service.DisconnectNextStateRead = disconnectFirstAttempt;
        }

        public void Dispose()
        {
            try
            {
                Observer.StopObservingMatch();
            }
            finally
            {
                Service.Dispose();
            }
        }
    }
}
