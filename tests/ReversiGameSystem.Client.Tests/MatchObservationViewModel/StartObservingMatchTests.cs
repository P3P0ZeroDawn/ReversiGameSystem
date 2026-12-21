using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Services;
using MatchFeatures = ReversiGameSystem.Features.Matches;

namespace ReversiGameSystem.Client.Tests.MatchObservationViewModel;

[TestClass]
[TestCategory("Integration")]
public sealed class StartObservingMatchTests
{
    [TestMethod]
    public void StartObservingMatch_Guest_DoesNotOpenObserverChannel()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        ClientSession session = new ClientSession();
        session.StartGuest(new GuestAccountSession("guest-test-session", "Guest",
            DateTime.UtcNow.AddHours(1)));
        MatchFeatures.MatchObservationViewModel model =
            new MatchFeatures.MatchObservationViewModel(
            service.Gameplay, session, 19);

        model.StartObservingMatch().GetAwaiter().GetResult();

        Assert.AreEqual(0, service.ObserveCalls);
    }

    [TestMethod]
    public void StartObservingMatch_ParticipantChoosingObservation_UsesObserverOperation()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        MatchFeatures.MatchObservationViewModel model =
            new MatchFeatures.MatchObservationViewModel(service.Gameplay,
            ObservableGameplayServiceStub.CreateSession(), 19);
        try
        {
            model.StartObservingMatch().GetAwaiter().GetResult();

            Assert.AreEqual(1, service.ObserveCalls);
        }
        finally
        {
            model.StopObservingMatch();
        }
    }
}
