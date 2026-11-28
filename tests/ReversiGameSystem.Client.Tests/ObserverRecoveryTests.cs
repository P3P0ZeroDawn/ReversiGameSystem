using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Features.Matches;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class ObserverRecoveryTests
{
    private const long MatchId = 19;
    private const long UpdatedStateVersion = 2;
    private const int ExpectedHistoryReads = 2;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RecoverObserverConnection_ChannelRestored_ReloadsStateAndMoveHistory(
        bool disconnectFirstAttempt)
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        MatchObservationViewModel observer = new MatchObservationViewModel(service.Gameplay,
            ObservableGameplayServiceStub.CreateSession(), MatchId);
        try
        {
            await observer.StartObservingMatch();
            service.StateVersion = UpdatedStateVersion;
            service.DisconnectNextStateRead = disconnectFirstAttempt;

            await observer.RecoverObserverConnection();

            Assert.AreEqual(UpdatedStateVersion, observer.State.Version);
            Assert.AreEqual(ExpectedHistoryReads, service.MoveHistoryCalls);
            Assert.AreEqual(string.Empty, observer.ConnectionMessage);
        }
        finally
        {
            observer.StopObservingMatch();
        }
    }
}
