using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class MatchJoiningViewModelTests
{
    private const long ExpectedCreatorAccountId = 7;
    [TestMethod]
    public async Task LoadAvailableMatches_CreatorAccount_PreservesProfileIdentity()
    {
        using MatchLobbyViewModelTests.LobbyHost lobby = new MatchLobbyViewModelTests.LobbyHost
        {
            CreatorAccountId = ExpectedCreatorAccountId
        };
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            lobby.Catalog, lobby.Client, CreateSession(false));
        try
        {
            await model.LoadAvailableMatches();

            Assert.AreEqual(lobby.CreatorAccountId, model.Matches[0].Match.CreatorAccountId);
        }
        finally
        {
            model.StopJoiningMatches();
        }
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    public async Task LoadCreatorPictures_AccountAndGuestRoles_QueriesOnlyRegisteredCreators(
        bool guestViewer, bool guestCreator)
    {
        using MatchLobbyViewModelTests.LobbyHost lobby = new MatchLobbyViewModelTests.LobbyHost
        {
            CreatorAccountId = ExpectedCreatorAccountId
        };
        using LeaderboardViewModelTests.LeaderboardHost images =
            new LeaderboardViewModelTests.LeaderboardHost();
        if (guestCreator)
        {
            lobby.CreatorAccountId = null;
        }
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            lobby.Catalog, lobby.Client, CreateSession(guestViewer));
        try
        {
            await model.LoadAvailableMatches();

            await model.LoadCreatorPictures(images.CreateProfiles(), CreatePictureErrors());

            Assert.AreEqual(guestViewer || guestCreator ? 0 : 1, images.Service.ImageReads);
        }
        finally
        {
            model.StopJoiningMatches();
        }
    }

    [TestMethod]
    public async Task LoadCreatorPictures_ConfirmedImage_UpdatesTheRow()
    {
        using MatchLobbyViewModelTests.LobbyHost lobby = new MatchLobbyViewModelTests.LobbyHost
        {
            CreatorAccountId = ExpectedCreatorAccountId
        };
        using LeaderboardViewModelTests.LeaderboardHost images =
            new LeaderboardViewModelTests.LeaderboardHost();
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            lobby.Catalog, lobby.Client, CreateSession(false));
        try
        {
            await model.LoadAvailableMatches();

            await model.LoadCreatorPictures(images.CreateProfiles(), CreatePictureErrors());

            Assert.IsNotNull(model.Matches[0].Picture);
        }
        finally
        {
            model.StopJoiningMatches();
        }
    }

    [TestMethod]
    public async Task LoadCreatorPictures_ImageFailure_KeepsDefaultPicture()
    {
        using MatchLobbyViewModelTests.LobbyHost lobby = new MatchLobbyViewModelTests.LobbyHost
        {
            CreatorAccountId = ExpectedCreatorAccountId
        };
        using LeaderboardViewModelTests.LeaderboardHost images =
            new LeaderboardViewModelTests.LeaderboardHost();
        images.Service.FailImageTechnically = true;
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            lobby.Catalog, lobby.Client, CreateSession(false));
        try
        {
            await model.LoadAvailableMatches();

            await model.LoadCreatorPictures(images.CreateProfiles(), CreatePictureErrors());

            Assert.IsNull(model.Matches[0].Picture);
        }
        finally
        {
            model.StopJoiningMatches();
        }
    }

    [TestMethod]
    public async Task LoadCreatorPictures_SessionEnds_DiscardsLateImage()
    {
        using MatchLobbyViewModelTests.LobbyHost lobby = new MatchLobbyViewModelTests.LobbyHost
        {
            CreatorAccountId = ExpectedCreatorAccountId
        };
        using LeaderboardViewModelTests.LeaderboardHost images =
            new LeaderboardViewModelTests.LeaderboardHost();
        ClientSession session = CreateSession(false);
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            lobby.Catalog, lobby.Client, session);
        try
        {
            await model.LoadAvailableMatches();
            JoinableMatchItem row = model.Matches[0];
            images.Service.BeforeImageResponse = session.Clear;

            await model.LoadCreatorPictures(images.CreateProfiles(), CreatePictureErrors());

            Assert.IsNull(row.Picture);
        }
        finally
        {
            model.StopJoiningMatches();
        }
    }

    private static ClientErrorHandler CreatePictureErrors()
    {
        return new ClientErrorHandler(NullLogger<ClientErrorHandler>.Instance,
            (title, message) => Assert.Fail("An optional picture must not open a dialog."));
    }

    [TestMethod]
    public async Task RefreshLanguage_LoadedPicture_PreservesTheRowAndItsImage()
    {
        using MatchLobbyViewModelTests.LobbyHost lobby = new MatchLobbyViewModelTests.LobbyHost
        {
            CreatorAccountId = ExpectedCreatorAccountId
        };
        using LeaderboardViewModelTests.LeaderboardHost images =
            new LeaderboardViewModelTests.LeaderboardHost();
        MatchJoiningViewModel model = new MatchJoiningViewModel(
            lobby.Catalog, lobby.Client, CreateSession(false));
        try
        {
            await model.LoadAvailableMatches();
            await model.LoadCreatorPictures(images.CreateProfiles(), CreatePictureErrors());
            JoinableMatchItem confirmed = model.Matches[0];

            model.RefreshLanguage();

            Assert.AreSame(confirmed, model.Matches[0]);
        }
        finally
        {
            model.StopJoiningMatches();
        }
    }
}
