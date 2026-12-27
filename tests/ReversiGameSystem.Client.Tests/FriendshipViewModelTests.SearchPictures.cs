using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Friendships;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class FriendshipViewModelTests
{
    [TestMethod]
    public async Task LoadSearchPictures_ConfirmedImage_UpdatesSearchResult()
    {
        using LeaderboardViewModelTests.LeaderboardHost host =
            new LeaderboardViewModelTests.LeaderboardHost();
        FriendshipViewModel model = new FriendshipViewModel(
            new FriendshipClientStub(), CreateSession());
        await model.FindPlayers("Bob");

        await model.LoadSearchPictures(host.CreateProfiles(), CreatePictureErrors());

        Assert.IsNotNull(model.Players[0].Picture);
    }

    [TestMethod]
    public async Task LoadSearchPictures_NoImage_DoesNotQueryServer()
    {
        using LeaderboardViewModelTests.LeaderboardHost host =
            new LeaderboardViewModelTests.LeaderboardHost();
        FriendshipClientStub client = new FriendshipClientStub { SearchHasProfileImage = false };
        FriendshipViewModel model = new FriendshipViewModel(client, CreateSession());
        await model.FindPlayers("Bob");

        await model.LoadSearchPictures(host.CreateProfiles(), CreatePictureErrors());

        Assert.AreEqual(0, host.Service.ImageReads);
    }

    [TestMethod]
    public async Task LoadSearchPictures_TechnicalFailure_KeepsDefaultPicture()
    {
        using LeaderboardViewModelTests.LeaderboardHost host =
            new LeaderboardViewModelTests.LeaderboardHost();
        host.Service.FailImageTechnically = true;
        FriendshipViewModel model = new FriendshipViewModel(
            new FriendshipClientStub(), CreateSession());
        await model.FindPlayers("Bob");

        await model.LoadSearchPictures(host.CreateProfiles(), CreatePictureErrors());

        Assert.IsNull(model.Players[0].Picture);
    }

    [TestMethod]
    public async Task LoadSearchPictures_SessionEnds_DiscardsResponse()
    {
        using LeaderboardViewModelTests.LeaderboardHost host =
            new LeaderboardViewModelTests.LeaderboardHost();
        ClientSession session = CreateSession();
        FriendshipViewModel model = new FriendshipViewModel(new FriendshipClientStub(), session);
        await model.FindPlayers("Bob");
        host.Service.BeforeImageResponse = session.Clear;

        await model.LoadSearchPictures(host.CreateProfiles(), CreatePictureErrors());

        Assert.IsEmpty(model.Players);
    }

    [TestMethod]
    public void SearchWindow_ConfirmedImage_DisplaysDownloadedPicture()
    {
        void VerifyPicture()
        {
            using LeaderboardViewModelTests.LeaderboardHost host =
                new LeaderboardViewModelTests.LeaderboardHost();
            FriendshipViewModel model = new FriendshipViewModel(
                new FriendshipClientStub(), CreateSession());
            AddFriendsWindow window = new AddFriendsWindow(model, host.CreateProfiles());
            try
            {
                window.Show();
                ((TextBox)window.FindName("searchTextBox")).Text = "Bob";
                MatchScreenTests.PumpUntil(() => model.Players.Length == 1
                    && model.Players[0].Picture != null);
                window.UpdateLayout();
                ItemsControl rows = (ItemsControl)window.FindName("resultsItemsControl");
                Button picture = SocialVisualChildren(rows).OfType<Button>()
                    .Single(button => button.Background is ImageBrush);

                Assert.AreSame(model.Players[0].Picture,
                    ((ImageBrush)picture.Background).ImageSource);
            }
            finally
            {
                window.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyPicture);
    }
}
