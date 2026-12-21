using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Client.Tests.TestDoubles;
using MatchFeatures = ReversiGameSystem.Features.Matches;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class MatchObservationRecoveryIntegrationTests
{
    private const long MatchId = 19;
    private const long UpdatedStateVersion = 2;
    private const int ExpectedHistoryReads = 2;

    [TestMethod]
    public async Task RecoverObserverConnection_ChannelRestored_LoadsLatestState()
    {
        using ObserverRecoveryScenario scenario = new ObserverRecoveryScenario();
        await scenario.PrepareRecovery();
        long expectedVersion = UpdatedStateVersion;

        scenario.Service.DisconnectObserverChannel();
        await ObserverRecoveryScenario.WaitUntil(
            () => scenario.Observer.State.Version == expectedVersion);
        long actualVersion = scenario.Observer.State.Version;

        Assert.AreEqual(expectedVersion, actualVersion);
    }

    [TestMethod]
    public async Task RecoverObserverConnection_ChannelRestored_QueriesMoveHistoryAgain()
    {
        using ObserverRecoveryScenario scenario = new ObserverRecoveryScenario();
        await scenario.PrepareRecovery();
        int expectedHistoryReads = ExpectedHistoryReads;

        scenario.Service.DisconnectObserverChannel();
        await ObserverRecoveryScenario.WaitUntil(
            () => scenario.Service.MoveHistoryCalls >= expectedHistoryReads);
        int actualHistoryReads = scenario.Service.MoveHistoryCalls;

        Assert.IsGreaterThanOrEqualTo(expectedHistoryReads, actualHistoryReads);
    }

    [TestMethod]
    public async Task RecoverObserverConnection_ChannelRestored_ClearsConnectionMessage()
    {
        using ObserverRecoveryScenario scenario = new ObserverRecoveryScenario();
        await scenario.PrepareRecovery();
        string expectedMessage = string.Empty;

        scenario.Service.DisconnectObserverChannel();
        await ObserverRecoveryScenario.WaitUntil(
            () => scenario.Observer.State.Version == UpdatedStateVersion
            && scenario.Observer.ConnectionMessage.Length == 0);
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
                Observer = new MatchFeatures.MatchObservationViewModel(Service.Gameplay,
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

        internal MatchFeatures.MatchObservationViewModel Observer { get; }

        internal async Task PrepareRecovery()
        {
            await Observer.StartObservingMatch();
            Service.StateVersion = UpdatedStateVersion;
        }

        internal static async Task WaitUntil(Func<bool> condition)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(5);
            while (!condition() && DateTime.UtcNow < deadline)
            {
                await Task.Delay(25).ConfigureAwait(false);
            }

            Assert.IsTrue(condition(), "Timed out waiting for observer channel recovery.");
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
