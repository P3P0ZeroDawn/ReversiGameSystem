using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Features.Matches;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class InconclusiveMatchHistoryTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task LoadHistory_ServerIndicator_UpdatesInconclusiveMatches(bool expected)
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.HasInconclusiveMatches = expected;
        MatchHistoryViewModel model = new MatchHistoryViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Gameplay);
        try
        {
            await model.LoadHistory();

            Assert.AreEqual(expected, model.HasInconclusiveMatches);
        }
        finally
        {
            model.StopLoadingHistory();
        }
    }

    [TestMethod]
    public async Task LoadHistory_SecondResponseWithoutInconclusiveMatches_ClearsPreviousIndicator()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.HasInconclusiveMatches = true;
        MatchHistoryViewModel model = new MatchHistoryViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Gameplay);
        try
        {
            await model.LoadHistory();
            service.HasInconclusiveMatches = false;

            await model.LoadHistory();

            Assert.IsFalse(model.HasInconclusiveMatches);
        }
        finally
        {
            model.StopLoadingHistory();
        }
    }
}
