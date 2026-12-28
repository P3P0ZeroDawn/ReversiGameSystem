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
    public async Task LoadRequestPictures_ConfirmedImage_UpdatesSenderPicture()
    {
        using LeaderboardViewModelTests.LeaderboardHost host =
            new LeaderboardViewModelTests.LeaderboardHost();
        FriendshipViewModel model = CreateRequestsWithPicture();

        await model.LoadRequestPictures(host.CreateProfiles(), CreatePictureErrors());

        Assert.IsNotNull(model.IncomingRequests[0].Picture);
    }

    [TestMethod]
    public async Task LoadRequestPictures_TechnicalFailure_KeepsDefaultPicture()
    {
        using LeaderboardViewModelTests.LeaderboardHost host =
            new LeaderboardViewModelTests.LeaderboardHost();
        host.Service.FailImageTechnically = true;
        FriendshipViewModel model = CreateRequestsWithPicture();

        await model.LoadRequestPictures(host.CreateProfiles(), CreatePictureErrors());

        Assert.IsNull(model.IncomingRequests[0].Picture);
    }

    [TestMethod]
    public async Task LoadRequestPictures_UnavailableAccount_PreservesRequest()
    {
        using LeaderboardViewModelTests.LeaderboardHost host =
            new LeaderboardViewModelTests.LeaderboardHost();
        host.Service.ImageFailure = ServerProxy.ProfileFailure.AccountNotFound;
        FriendshipViewModel model = CreateRequestsWithPicture();

        await model.LoadRequestPictures(host.CreateProfiles(), CreatePictureErrors());

        Assert.AreEqual(OtherId, model.IncomingRequests[0].Request.Sender.AccountId);
    }

    [TestMethod]
    public async Task LoadRequestPictures_SessionEnds_DiscardsResponse()
    {
        using LeaderboardViewModelTests.LeaderboardHost host =
            new LeaderboardViewModelTests.LeaderboardHost();
        ClientSession session = CreateSession();
        FriendshipViewModel model = CreateRequestsWithPicture(session);
        FriendRequestItem item = model.IncomingRequests[0];
        host.Service.BeforeImageResponse = session.Clear;

        await model.LoadRequestPictures(host.CreateProfiles(), CreatePictureErrors());

        Assert.IsNull(item.Picture);
    }

    [TestMethod]
    public async Task LoadRequestPictures_ListReplaced_DiscardsOldResponse()
    {
        using LeaderboardViewModelTests.LeaderboardHost host =
            new LeaderboardViewModelTests.LeaderboardHost();
        FriendshipViewModel model = CreateRequestsWithPicture();
        FriendRequestItem item = model.IncomingRequests[0];
        host.Service.BeforeImageResponse = model.RefreshConfirmedRequests;

        await model.LoadRequestPictures(host.CreateProfiles(), CreatePictureErrors());

        Assert.IsNull(item.Picture);
    }

    [TestMethod]
    public void RequestsWindow_ConfirmedImage_DisplaysSenderPicture()
    {
        void VerifyPicture()
        {
            using LeaderboardViewModelTests.LeaderboardHost host =
                new LeaderboardViewModelTests.LeaderboardHost();
            FriendshipViewModel model = CreateRequestsWithPicture();
            FriendRequestsWindow window = new FriendRequestsWindow(model, host.CreateProfiles());
            try
            {
                window.Show();
                MatchScreenTests.PumpUntil(() => model.IncomingRequests.Length == 1
                    && model.IncomingRequests[0].Picture != null);
                window.UpdateLayout();
                ItemsControl rows = (ItemsControl)window.FindName("requestsItemsControl");
                Button picture = SocialVisualChildren(rows).OfType<Button>()
                    .Single(button => button.Background is ImageBrush);

                Assert.AreSame(model.IncomingRequests[0].Picture,
                    ((ImageBrush)picture.Background).ImageSource);
            }
            finally
            {
                window.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyPicture);
    }

    private static FriendshipViewModel CreateRequestsWithPicture(ClientSession? session = null)
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            PendingRequests = new[] { CreateRequest("incoming", OtherId, CallerId) }
        };
        return new FriendshipViewModel(client, session ?? CreateSession());
    }
}
