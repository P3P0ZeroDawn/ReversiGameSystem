using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Features.Matches;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class ExcludedMatchHistoryTests
{
    [TestMethod]
    public async Task LoadHistory_ExcludedMatches_PreservesValidEntries()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.HasExcludedMatches = true;
        MatchHistoryViewModel model = new MatchHistoryViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Gameplay);
        try
        {
            await model.LoadHistory();

            Assert.AreEqual(service.History.Length, model.Matches.Length);
        }
        finally
        {
            model.StopLoadingHistory();
        }
    }

    [TestMethod]
    public async Task LoadHistory_AllMatchesExcluded_DoesNotShowNormalEmptyHistory()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.HasExcludedMatches = true;
        service.History = Array.Empty<Proxy.MatchSummary>();
        MatchHistoryViewModel model = new MatchHistoryViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Gameplay);
        try
        {
            await model.LoadHistory();

            Assert.IsFalse(model.IsHistoryEmpty);
        }
        finally
        {
            model.StopLoadingHistory();
        }
    }

    [TestMethod]
    public async Task LoadHistory_ExcludedMatches_ExposesPartialResult()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.HasExcludedMatches = true;
        MatchHistoryViewModel model = new MatchHistoryViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Gameplay);
        try
        {
            await model.LoadHistory();

            Assert.IsTrue(model.HasExcludedMatches);
        }
        finally
        {
            model.StopLoadingHistory();
        }
    }

    [TestMethod]
    public async Task LoadHistory_CompleteRefresh_ClearsPreviousExclusionNotice()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.HasExcludedMatches = true;
        MatchHistoryViewModel model = new MatchHistoryViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Gameplay);
        try
        {
            await model.LoadHistory();
            service.HasExcludedMatches = false;

            await model.LoadHistory();

            Assert.IsFalse(model.HasExcludedMatches);
        }
        finally
        {
            model.StopLoadingHistory();
        }
    }

    [TestMethod]
    public async Task LoadHistory_RejectedRefresh_PreservesPreviousExclusionNotice()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.HasExcludedMatches = true;
        MatchHistoryViewModel model = new MatchHistoryViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Gameplay);
        try
        {
            await model.LoadHistory();
            service.HistoryFailure = Proxy.MatchFailure.InactiveAccount;

            await model.LoadHistory();

            Assert.IsTrue(model.HasExcludedMatches);
        }
        finally
        {
            model.StopLoadingHistory();
        }
    }
}
