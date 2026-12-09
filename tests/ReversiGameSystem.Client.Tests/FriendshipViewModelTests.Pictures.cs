using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Friendships;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class FriendshipViewModelTests
{
    [TestMethod]
    public async Task LoadFriendPictures_ConfirmedImage_UpdatesFriend()
    {
        using LeaderboardViewModelTests.LeaderboardHost host
            = new LeaderboardViewModelTests.LeaderboardHost();
        FriendshipViewModel model = CreateFriendsWithPicture();

        await model.LoadFriendPictures(host.CreateProfiles(), CreatePictureErrors());

        Assert.IsNotNull(model.Friends[0].Picture);
    }

    [TestMethod]
    public async Task LoadFriendPictures_PresenceChanges_PreservesConfirmedPicture()
    {
        using LeaderboardViewModelTests.LeaderboardHost host
            = new LeaderboardViewModelTests.LeaderboardHost();
        FriendshipViewModel model = CreateFriendsWithPicture();
        await model.LoadFriendPictures(host.CreateProfiles(), CreatePictureErrors());
        BitmapSource? confirmedPicture = model.Friends[0].Picture;

        model.RefreshConfirmedFriends();

        Assert.AreSame(confirmedPicture, model.Friends[0].Picture);
    }

    [TestMethod]
    public async Task LoadFriendPictures_AlreadyLoaded_DoesNotQueryAgain()
    {
        using LeaderboardViewModelTests.LeaderboardHost host
            = new LeaderboardViewModelTests.LeaderboardHost();
        FriendshipViewModel model = CreateFriendsWithPicture();
        await model.LoadFriendPictures(host.CreateProfiles(), CreatePictureErrors());

        await model.LoadFriendPictures(host.CreateProfiles(), CreatePictureErrors());

        Assert.AreEqual(1, host.Service.ImageReads);
    }

    [TestMethod]
    public async Task LoadFriendPictures_NoImage_DoesNotQueryServer()
    {
        using LeaderboardViewModelTests.LeaderboardHost host
            = new LeaderboardViewModelTests.LeaderboardHost();
        FriendshipClientStub client = new FriendshipClientStub()
        {
            Friends = new[] { new FriendSummary(OtherId, "Bob", false, false) }
        };
        FriendshipViewModel model = new FriendshipViewModel(client, CreateSession());

        await model.LoadFriendPictures(host.CreateProfiles(), CreatePictureErrors());

        Assert.AreEqual(0, host.Service.ImageReads);
    }

    [TestMethod]
    public async Task LoadFriendPictures_SessionEnds_DiscardsResponse()
    {
        using LeaderboardViewModelTests.LeaderboardHost host
            = new LeaderboardViewModelTests.LeaderboardHost();
        FriendshipClientStub client = new FriendshipClientStub()
        {
            Friends = new[] { new FriendSummary(OtherId, "Bob", true, false) }
        };
        ClientSession session = CreateSession();
        FriendshipViewModel model = new FriendshipViewModel(client, session);
        host.Service.BeforeImageResponse = session.Clear;

        await model.LoadFriendPictures(host.CreateProfiles(), CreatePictureErrors());

        Assert.IsEmpty(model.Friends);
    }

    [TestMethod]
    public async Task LoadFriendPictures_TechnicalFailure_PreservesFriendList()
    {
        using LeaderboardViewModelTests.LeaderboardHost host
            = new LeaderboardViewModelTests.LeaderboardHost();
        host.Service.FailImageTechnically = true;
        FriendshipViewModel model = CreateFriendsWithPicture();

        await model.LoadFriendPictures(host.CreateProfiles(), CreatePictureErrors());

        Assert.AreEqual(OtherId, model.Friends[0].AccountId);
    }

    private static FriendshipViewModel CreateFriendsWithPicture()
    {
        FriendshipClientStub client = new FriendshipClientStub()
        {
            Friends = new[] { new FriendSummary(OtherId, "Bob", true, false) }
        };
        return new FriendshipViewModel(client, CreateSession());
    }

    private static ClientErrorHandler CreatePictureErrors()
    {
        return new ClientErrorHandler(NullLogger<ClientErrorHandler>.Instance,
            (title, message) => Assert.Fail("An optional picture must not open a dialog."));
    }
}
