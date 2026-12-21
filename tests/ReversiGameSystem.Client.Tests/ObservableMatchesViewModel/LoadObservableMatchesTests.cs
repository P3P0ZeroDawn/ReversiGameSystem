using System;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using MatchFeatures = ReversiGameSystem.Features.Matches;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests.ObservableMatchesViewModel;

[TestClass]
[TestCategory("Integration")]
public sealed class LoadObservableMatchesTests
{
    [TestMethod]
    public void ReopenObservableMatches_ConfirmedSnapshot_RestoresEntriesBeforeQuery()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        ClientSession session = ObservableGameplayServiceStub.CreateSession();
        MatchFeatures.ObservableMatchesViewModel previous =
            new MatchFeatures.ObservableMatchesViewModel(session,
            service.Catalog);
        previous.LoadObservableMatches().GetAwaiter().GetResult();
        long[] confirmedMatches = previous.ObservableMatches
            .Select(match => match.MatchId).ToArray();
        previous.StopLoadingMatches();

        MatchFeatures.ObservableMatchesViewModel reopened =
            new MatchFeatures.ObservableMatchesViewModel(session,
            service.Catalog);
        long[] restoredMatches = reopened.ObservableMatches
            .Select(match => match.MatchId).ToArray();
        reopened.StopLoadingMatches();

        Assert.AreSequenceEqual(confirmedMatches, restoredMatches);
    }

    [TestMethod]
    public async Task LoadObservableMatches_TechnicalFailure_PreservesConfirmedMatches()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        MatchFeatures.ObservableMatchesViewModel model =
            new MatchFeatures.ObservableMatchesViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Catalog);
        model.LoadObservableMatches().GetAwaiter().GetResult();
        long[] confirmedMatches = model.ObservableMatches.Select(match => match.MatchId).ToArray();
        service.BeforeListResponse = () =>
        {
            throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
        };

        await Assert.ThrowsExactlyAsync<FaultException<Proxy.ServiceFault>>(
            () => model.LoadObservableMatches());

        Assert.AreSequenceEqual(confirmedMatches,
            model.ObservableMatches.Select(match => match.MatchId).ToArray());
    }

    [TestMethod]
    public void LoadObservableMatches_ConfirmedEmptyResponse_RemovesPreviousMatches()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        MatchFeatures.ObservableMatchesViewModel model =
            new MatchFeatures.ObservableMatchesViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Catalog);
        model.LoadObservableMatches().GetAwaiter().GetResult();
        service.Matches = Array.Empty<Proxy.MatchInformation>();

        model.LoadObservableMatches().GetAwaiter().GetResult();

        Assert.IsEmpty(model.ObservableMatches);
    }

    [TestMethod]
    public void LoadObservableMatches_Guest_DoesNotCallServer()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        ClientSession session = new ClientSession();
        session.StartGuest(new GuestAccountSession("guest-test-session", "Guest",
            DateTime.UtcNow.AddHours(1)));
        MatchFeatures.ObservableMatchesViewModel model =
            new MatchFeatures.ObservableMatchesViewModel(session, service.Catalog);

        model.LoadObservableMatches().GetAwaiter().GetResult();

        Assert.AreEqual(0, service.ListCalls);
    }

    [TestMethod]
    public void LoadObservableMatches_Authenticated_IncludesOwnSeatMatch()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        MatchFeatures.ObservableMatchesViewModel model =
            new MatchFeatures.ObservableMatchesViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Catalog);

        model.LoadObservableMatches().GetAwaiter().GetResult();

        Assert.AreSequenceEqual(new long[] { 19, 20 },
            model.ObservableMatches.Select(match => match.MatchId).ToArray());
    }

    [TestMethod]
    public void LoadObservableMatches_SessionClearedDuringRequest_DiscardsResponse()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        ClientSession session = ObservableGameplayServiceStub.CreateSession();
        service.BeforeListResponse = session.Clear;
        MatchFeatures.ObservableMatchesViewModel model =
            new MatchFeatures.ObservableMatchesViewModel(session, service.Catalog);

        MatchStatus status = model.LoadObservableMatches().GetAwaiter().GetResult();

        Assert.AreEqual(MatchStatus.InvalidSession, status);
    }
}
