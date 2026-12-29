using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Client.Tests.TestDoubles;
using MatchFeatures = ReversiGameSystem.Features.Matches;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class MatchObservationFailureTests
{
    private const long MatchId = 19;

    [TestMethod]
    public async Task StartObservingMatch_HistoryFailure_KeepsConfirmedBoardReady()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.FailMoveHistory = true;
        MatchFeatures.MatchObservationViewModel model =
            new MatchFeatures.MatchObservationViewModel(service.Gameplay,
            ObservableGameplayServiceStub.CreateSession(), MatchId);
        try
        {
            await model.StartObservingMatch();

            Assert.IsTrue(model.IsReady);
        }
        finally
        {
            model.StopObservingMatch();
        }
    }

    [TestMethod]
    public async Task RefreshMoveHistory_ServerFailure_PreservesReceivedMoves()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.Moves = new[] { new Proxy.MoveRecord { MoveNumber = 1, SeatNumber = 1 } };
        MatchFeatures.MatchObservationViewModel model =
            new MatchFeatures.MatchObservationViewModel(service.Gameplay,
            ObservableGameplayServiceStub.CreateSession(), MatchId);
        try
        {
            await model.StartObservingMatch();
            string[] previousMoves = model.ReadMoveDescriptions();
            service.FailMoveHistory = true;

            await model.RefreshMoveHistory();

            Assert.AreSequenceEqual(previousMoves, model.ReadMoveDescriptions());
        }
        finally
        {
            model.StopObservingMatch();
        }
    }

}
