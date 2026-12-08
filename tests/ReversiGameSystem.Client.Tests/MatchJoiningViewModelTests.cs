using System;
using System.ServiceModel;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed class MatchJoiningViewModelTests
{
    private const string SessionToken = "lobby-tests";
    private const string MatchCode = "AN4B2C";

    [TestMethod]
    public async Task ReopenMatchList_ConfirmedSnapshot_RestoresEntriesBeforeQuery()
    {
        using MatchLobbyViewModelTests.LobbyHost host = new MatchLobbyViewModelTests.LobbyHost();
        ClientSession session = CreateSession(false);
        MatchJoiningViewModel previous = new MatchJoiningViewModel(
            host.Catalog, host.Client, session);
        await previous.LoadAvailableMatches();
        previous.StopJoiningMatches();

        MatchJoiningViewModel reopened = new MatchJoiningViewModel(
            host.Catalog, host.Client, session);
        string restoredCode = reopened.Matches[0].Match.MatchCode;
        reopened.StopJoiningMatches();

        Assert.AreEqual(MatchCode, restoredCode);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task LoadAvailableMatches_RejectedRefresh_PreservesConfirmedEntries(bool guest)
    {
        using MatchLobbyViewModelTests.LobbyHost host = new MatchLobbyViewModelTests.LobbyHost();
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            host.Catalog, host.Client, CreateSession(guest));
        try
        {
            await model.LoadAvailableMatches();
            JoinableMatchItem[] confirmedEntries = model.Matches;
            host.BeforeListReply = () =>
            {
                throw new FaultException<Proxy.MatchFault>(new Proxy.MatchFault
                {
                    Reason = Proxy.MatchFailure.InactiveAccount
                });
            };

            await model.LoadAvailableMatches();

            CollectionAssert.AreEqual(confirmedEntries, model.Matches);
        }
        finally
        {
            model.StopJoiningMatches();
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task LoadAvailableMatches_TechnicalFailure_PreservesConfirmedEntries(bool guest)
    {
        using MatchLobbyViewModelTests.LobbyHost host = new MatchLobbyViewModelTests.LobbyHost();
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            host.Catalog, host.Client, CreateSession(guest));
        try
        {
            await model.LoadAvailableMatches();
            JoinableMatchItem[] confirmedEntries = model.Matches;
            host.FailListing = true;

            try
            {
                await model.LoadAvailableMatches();
            }
            catch (FaultException<Proxy.ServiceFault>)
            {
                CollectionAssert.AreEqual(confirmedEntries, model.Matches);
                return;
            }
            Assert.Fail("The service fault was not propagated.");
        }
        finally
        {
            model.StopJoiningMatches();
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task LoadAvailableMatches_ConfirmedEmptyReply_RemovesPreviousEntries(bool guest)
    {
        using MatchLobbyViewModelTests.LobbyHost host = new MatchLobbyViewModelTests.LobbyHost();
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            host.Catalog, host.Client, CreateSession(guest));
        try
        {
            await model.LoadAvailableMatches();
            host.EmptyListing = true;

            await model.LoadAvailableMatches();

            Assert.AreEqual(0, model.Matches.Length);
        }
        finally
        {
            model.StopJoiningMatches();
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task LoadAvailableMatches_ConfirmedReply_ListsJoinableMatches(bool guest)
    {
        using MatchLobbyViewModelTests.LobbyHost host = new MatchLobbyViewModelTests.LobbyHost();
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            host.Catalog, host.Client, CreateSession(guest));
        try
        {
            MatchStatus status = await model.LoadAvailableMatches();

            Assert.AreEqual(MatchStatus.Success, status);
            Assert.AreEqual(1, model.Matches.Length);
            Assert.AreEqual(MatchCode, model.Matches[0].Match.MatchCode);
            Assert.AreEqual("Host", model.Matches[0].Match.CreatorDisplayName);
            Assert.IsFalse(model.IsBusy);
        }
        finally
        {
            model.StopJoiningMatches();
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task JoinMatch_LowercaseCode_ConfirmsJoinedLobby(bool guest)
    {
        using MatchLobbyViewModelTests.LobbyHost host = new MatchLobbyViewModelTests.LobbyHost();
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            host.Catalog, host.Client, CreateSession(guest));
        try
        {
            MatchStatus status = await model.JoinMatch(" an4b2c ");

            Assert.AreEqual(MatchStatus.Success, status);
            Assert.AreEqual(MatchCode, host.JoinedCode);
            Assert.IsTrue(model.ReadJoinedLobby().MatchId > 0);
        }
        finally
        {
            model.StopJoiningMatches();
        }
    }

    [TestMethod]
    [DataRow("short")]
    [DataRow("ABCI01")]
    public async Task JoinMatch_InvalidCode_DoesNotCallServer(string code)
    {
        using MatchLobbyViewModelTests.LobbyHost host = new MatchLobbyViewModelTests.LobbyHost();
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            host.Catalog, host.Client, CreateSession(false));
        try
        {
            MatchStatus status = await model.JoinMatch(code);

            Assert.AreEqual(MatchStatus.InvalidMatchCode, status);
            Assert.AreEqual(0, host.JoinCalls);
        }
        finally
        {
            model.StopJoiningMatches();
        }
    }

    [TestMethod]
    public async Task LoadAvailableMatches_SessionChangesBeforeReply_DiscardsList()
    {
        using MatchLobbyViewModelTests.LobbyHost host = new MatchLobbyViewModelTests.LobbyHost();
        ClientSession session = CreateSession(false);
        MatchJoiningViewModel model = new MatchJoiningViewModel(host.Catalog, host.Client, session);
        host.BeforeListReply = session.Clear;
        try
        {
            MatchStatus status = await model.LoadAvailableMatches();

            Assert.AreEqual(MatchStatus.InvalidSession, status);
            Assert.AreEqual(0, model.Matches.Length);
            Assert.IsFalse(model.IsBusy);
        }
        finally
        {
            model.StopJoiningMatches();
        }
    }

    [TestMethod]
    public async Task JoinMatch_ViewClosedBeforeReply_DiscardsLobby()
    {
        using MatchLobbyViewModelTests.LobbyHost host = new MatchLobbyViewModelTests.LobbyHost();
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            host.Catalog, host.Client, CreateSession(false));
        host.BeforeJoinReply = model.StopJoiningMatches;

        MatchStatus status = await model.JoinMatch(MatchCode);

        Assert.AreEqual(MatchStatus.InvalidSession, status);
        Assert.ThrowsExactly<InvalidOperationException>(() => model.ReadJoinedLobby());
        Assert.IsFalse(model.IsBusy);
    }

    [TestMethod]
    public async Task JoinMatch_ServerRejectsCode_PreservesRejection()
    {
        using MatchLobbyViewModelTests.LobbyHost host = new MatchLobbyViewModelTests.LobbyHost();
        host.RejectJoining = true;
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            host.Catalog, host.Client, CreateSession(false));
        try
        {
            MatchStatus status = await model.JoinMatch(MatchCode);

            Assert.AreEqual(MatchStatus.MatchCodeUnavailable, status);
            Assert.ThrowsExactly<InvalidOperationException>(() => model.ReadJoinedLobby());
        }
        finally
        {
            model.StopJoiningMatches();
        }
    }

    [TestMethod]
    public async Task LoadAvailableMatches_ServiceFault_PropagatesTechnicalFailure()
    {
        using MatchLobbyViewModelTests.LobbyHost host = new MatchLobbyViewModelTests.LobbyHost();
        host.FailListing = true;
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            host.Catalog, host.Client, CreateSession(false));
        try
        {
            await Assert.ThrowsExactlyAsync<FaultException<Proxy.ServiceFault>>(
                () => model.LoadAvailableMatches());

            Assert.IsFalse(model.IsBusy);
            Assert.AreEqual(0, model.Matches.Length);
        }
        finally
        {
            model.StopJoiningMatches();
        }
    }

    [TestMethod]
    public async Task RefreshLanguage_CultureChanges_UpdatesDurationWithoutAnotherQuery()
    {
        string originalCulture = LocalizationManager.Instance.CultureName;
        using MatchLobbyViewModelTests.LobbyHost host = new MatchLobbyViewModelTests.LobbyHost();
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            host.Catalog, host.Client, CreateSession(false));
        try
        {
            LocalizationManager.Instance.CultureName = "en-US";
            await model.LoadAvailableMatches();
            string english = model.Matches[0].TurnDurationText;

            LocalizationManager.Instance.CultureName = "es-MX";
            model.RefreshLanguage();

            Assert.AreNotEqual(english, model.Matches[0].TurnDurationText);
            Assert.AreEqual(MatchCode, model.Matches[0].Match.MatchCode);
            Assert.AreEqual(1, host.ListCalls);
        }
        finally
        {
            LocalizationManager.Instance.CultureName = originalCulture;
            model.StopJoiningMatches();
        }
    }

    private static ClientSession CreateSession(bool guest)
    {
        ClientSession session = new ClientSession();
        if (guest)
        {
            session.StartGuest(new GuestAccountSession(SessionToken, "Guest-Player",
                DateTime.UtcNow.AddHours(1)));
        }
        else
        {
            session.StartAuthenticated(new AuthenticatedAccountSession(SessionToken, 7,
                "Player", "player@example.test", "en-US", DateTime.UtcNow.AddHours(1)));
        }
        return session;
    }
}
