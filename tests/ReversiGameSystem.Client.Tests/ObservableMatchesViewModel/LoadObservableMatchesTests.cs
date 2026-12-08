using System;
using System.Linq;
using System.ServiceModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests.ObservableMatchesViewModelTests;

[TestClass]
[TestCategory("Integration")]
public sealed class LoadObservableMatchesTests
{
    [TestMethod]
    public void ReopenObservableMatches_ConfirmedSnapshot_RestoresEntriesBeforeQuery()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        ClientSession session = ObservableGameplayServiceStub.CreateSession();
        ObservableMatchesViewModel previous = new ObservableMatchesViewModel(session,
            service.Catalog);
        previous.LoadObservableMatches().GetAwaiter().GetResult();
        long[] confirmedMatches = previous.ObservableMatches
            .Select(match => match.MatchId).ToArray();
        previous.StopLoadingMatches();

        ObservableMatchesViewModel reopened = new ObservableMatchesViewModel(session,
            service.Catalog);
        long[] restoredMatches = reopened.ObservableMatches
            .Select(match => match.MatchId).ToArray();
        reopened.StopLoadingMatches();

        CollectionAssert.AreEqual(confirmedMatches, restoredMatches);
    }

    [TestMethod]
    public void LoadObservableMatches_TechnicalFailure_PreservesConfirmedMatches()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        ObservableMatchesViewModel model = new ObservableMatchesViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Catalog);
        model.LoadObservableMatches().GetAwaiter().GetResult();
        long[] confirmedMatches = model.ObservableMatches.Select(match => match.MatchId).ToArray();
        service.BeforeListResponse = () =>
        {
            throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
        };

        try
        {
            model.LoadObservableMatches().GetAwaiter().GetResult();
        }
        catch (FaultException<Proxy.ServiceFault>)
        {
            CollectionAssert.AreEqual(confirmedMatches,
                model.ObservableMatches.Select(match => match.MatchId).ToArray());
            return;
        }
        Assert.Fail("The service fault was not propagated.");
    }

    [TestMethod]
    public void LoadObservableMatches_ConfirmedEmptyResponse_RemovesPreviousMatches()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        ObservableMatchesViewModel model = new ObservableMatchesViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Catalog);
        model.LoadObservableMatches().GetAwaiter().GetResult();
        service.Matches = Array.Empty<Proxy.MatchInformation>();

        model.LoadObservableMatches().GetAwaiter().GetResult();

        Assert.AreEqual(0, model.ObservableMatches.Length);
    }

    [TestMethod]
    public void LoadObservableMatches_Guest_DoesNotCallServer()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        ClientSession session = new ClientSession();
        session.StartGuest(new GuestAccountSession("guest-test-session", "Guest",
            DateTime.UtcNow.AddHours(1)));
        ObservableMatchesViewModel model = new ObservableMatchesViewModel(session, service.Catalog);

        model.LoadObservableMatches().GetAwaiter().GetResult();

        Assert.AreEqual(0, service.ListCalls);
    }

    [TestMethod]
    public void LoadObservableMatches_Authenticated_IncludesOwnSeatMatch()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        ObservableMatchesViewModel model = new ObservableMatchesViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Catalog);

        model.LoadObservableMatches().GetAwaiter().GetResult();

        CollectionAssert.AreEqual(new long[] { 19, 20 },
            model.ObservableMatches.Select(match => match.MatchId).ToArray());
    }

    [TestMethod]
    public void LoadObservableMatches_SessionClearedDuringRequest_DiscardsResponse()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        ClientSession session = ObservableGameplayServiceStub.CreateSession();
        service.BeforeListResponse = session.Clear;
        ObservableMatchesViewModel model = new ObservableMatchesViewModel(session, service.Catalog);

        MatchStatus status = model.LoadObservableMatches().GetAwaiter().GetResult();

        Assert.AreEqual(MatchStatus.InvalidSession, status);
    }
}
