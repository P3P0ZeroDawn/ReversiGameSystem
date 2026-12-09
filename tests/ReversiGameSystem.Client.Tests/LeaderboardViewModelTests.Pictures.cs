using System;
using System.IO;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Features.Leaderboards;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Leaderboards;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Profiles;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class LeaderboardViewModelTests
{
    private const string PictureSessionToken = "leaderboard-picture-session";
    private const double PictureResolution = 96;

    [TestMethod]
    public void LeaderboardRow_MissingPicture_ShowsDefaultAvatar()
    {
        FrameworkElement CreateRow()
        {
            return CreateLeaderboardRow(new LeaderboardItem(
                new LeaderboardEntry(new PlayerAccount(7, "Player", false), 1, 4)));
        }

        void VerifyAvatar(FrameworkElement control, Window window)
        {
            Border card = (Border)control;
            Grid layout = (Grid)card.Child;
            Ellipse avatar = (Ellipse)layout.Children[1];
            ImageBrush picture = (ImageBrush)avatar.Fill;

            Assert.IsNotNull(picture.ImageSource);
        }
        WpfTestApplication.Current.VerifyLoadedControl(CreateRow, VerifyAvatar);
    }

    [TestMethod]
    public void LeaderboardRow_ConfirmedPicture_ReplacesDefaultAvatar()
    {
        FrameworkElement CreateRow()
        {
            return CreateLeaderboardRow(new LeaderboardItem(
                new LeaderboardEntry(new PlayerAccount(7, "Player", true), 1, 4)));
        }

        void VerifyAvatar(FrameworkElement control, Window window)
        {
            Border card = (Border)control;
            LeaderboardItem player = (LeaderboardItem)card.DataContext;
            BitmapSource? confirmed = PlayerImageService.CreatePreview(
                new PlayerImageContent(CreatePlayerPicture(), "image/png"));
            Grid layout = (Grid)card.Child;
            Ellipse avatar = (Ellipse)layout.Children[1];
            ImageBrush picture = (ImageBrush)avatar.Fill;

            player.Picture = confirmed;
            BindingOperations.GetBindingExpression(picture, ImageBrush.ImageSourceProperty)
                ?.UpdateTarget();

            Assert.AreSame(confirmed, picture.ImageSource);
        }
        WpfTestApplication.Current.VerifyLoadedControl(CreateRow, VerifyAvatar);
    }

    private static Border CreateLeaderboardRow(LeaderboardItem player)
    {
        MainMenuPage page = new MainMenuPage();
        ItemsControl ranking = (ItemsControl)page.FindName("topWinnersItemsControl");
        Border card = (Border)ranking.ItemTemplate.LoadContent();
        card.DataContext = player;
        return card;
    }

    [TestMethod]
    public async Task LoadLeaderboard_PlayerWithPicture_PreservesImageAvailability()
    {
        using LeaderboardHost host = new LeaderboardHost();
        host.Service.Entries[0].HasProfileImage = true;
        LeaderboardClient client = host.CreateClient();

        await client.LoadLeaderboard(10);

        Assert.IsTrue(client.ReadLeaderboard()[0].Account.HasProfileImage);
    }

    [TestMethod]
    public async Task LoadPlayerPictures_PlayerWithoutPicture_DoesNotQueryImage()
    {
        using LeaderboardHost host = new LeaderboardHost();
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        model.EnableLeaderboardLoading();
        await model.LoadLeaderboard(10);

        await model.LoadPlayerPictures(host.CreateProfiles(), CreatePictureSession());

        Assert.AreEqual(0, host.Service.ImageReads);
    }

    [TestMethod]
    public async Task LoadPlayerPictures_ConfirmedImage_UpdatesPlayerRow()
    {
        using LeaderboardHost host = new LeaderboardHost();
        host.Service.Entries[0].HasProfileImage = true;
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        model.EnableLeaderboardLoading();
        await model.LoadLeaderboard(10);

        await model.LoadPlayerPictures(host.CreateProfiles(), CreatePictureSession());

        Assert.IsNotNull(model.Rows[0].Picture);
    }

    [TestMethod]
    public async Task LoadPlayerPictures_AlreadyLoaded_DoesNotDownloadAgain()
    {
        using LeaderboardHost host = new LeaderboardHost();
        host.Service.Entries[0].HasProfileImage = true;
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        model.EnableLeaderboardLoading();
        await model.LoadLeaderboard(10);
        PlayerProfileClient profiles = host.CreateProfiles();
        ClientSession session = CreatePictureSession();
        await model.LoadPlayerPictures(profiles, session);

        await model.LoadPlayerPictures(profiles, session);

        Assert.AreEqual(1, host.Service.ImageReads);
    }

    [TestMethod]
    public async Task LoadPlayerPictures_RejectedImage_PreservesConfirmedRow()
    {
        using LeaderboardHost host = new LeaderboardHost();
        host.Service.Entries[0].HasProfileImage = true;
        host.Service.ImageFailure = Proxy.ProfileFailure.AccountNotFound;
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        model.EnableLeaderboardLoading();
        await model.LoadLeaderboard(10);
        LeaderboardItem confirmed = model.Rows[0];

        await model.LoadPlayerPictures(host.CreateProfiles(), CreatePictureSession());

        Assert.AreSame(confirmed, model.Rows[0]);
    }

    [TestMethod]
    public async Task LoadPlayerPictures_PageClosedDuringQuery_DiscardsLateImage()
    {
        using LeaderboardHost host = new LeaderboardHost();
        host.Service.Entries[0].HasProfileImage = true;
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        model.EnableLeaderboardLoading();
        await model.LoadLeaderboard(10);
        host.Service.BeforeImageResponse = model.StopLoadingLeaderboard;

        await model.LoadPlayerPictures(host.CreateProfiles(), CreatePictureSession());

        Assert.IsNull(model.Rows[0].Picture);
    }

    [TestMethod]
    public async Task LoadPlayerPictures_SessionClearedDuringQuery_DiscardsLateImage()
    {
        using LeaderboardHost host = new LeaderboardHost();
        host.Service.Entries[0].HasProfileImage = true;
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        model.EnableLeaderboardLoading();
        await model.LoadLeaderboard(10);
        ClientSession session = CreatePictureSession();
        host.Service.BeforeImageResponse = session.Clear;

        await model.LoadPlayerPictures(host.CreateProfiles(), session);

        Assert.IsNull(model.Rows[0].Picture);
    }

    [TestMethod]
    public async Task LoadPlayerPictures_TechnicalFault_PreservesDefaultAvatar()
    {
        using LeaderboardHost host = new LeaderboardHost();
        host.Service.Entries[0].HasProfileImage = true;
        host.Service.FailImageTechnically = true;
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        model.EnableLeaderboardLoading();
        await model.LoadLeaderboard(10);

        await model.LoadPlayerPictures(host.CreateProfiles(), CreatePictureSession());

        Assert.IsNull(model.Rows[0].Picture);
    }

    [TestMethod]
    public async Task LoadPlayerPictures_FirstImageFails_LoadsFollowingImage()
    {
        using LeaderboardHost host = new LeaderboardHost();
        host.Service.Entries[0].HasProfileImage = true;
        host.Service.Entries = new[]
        {
            host.Service.Entries[0],
            new Proxy.LeaderboardEntry
            {
                Account = new Proxy.AccountReference { AccountId = 8, Username = "Other" },
                Position = 2,
                Wins = 3,
                HasProfileImage = true
            }
        };
        host.Service.BeforeImageResponse = RejectFirstImage;
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        model.EnableLeaderboardLoading();
        await model.LoadLeaderboard(10);

        await model.LoadPlayerPictures(host.CreateProfiles(), CreatePictureSession());

        Assert.IsNotNull(model.Rows[1].Picture);

        void RejectFirstImage()
        {
            if (host.Service.ImageReads == 1)
            {
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
            }
        }
    }

    private static LeaderboardViewModel CreateLeaderboardViewModel(LeaderboardClient client)
    {
        ClientErrorHandler errors = new ClientErrorHandler(
            NullLogger<ClientErrorHandler>.Instance,
            (title, message) => Assert.Fail("An optional picture must not open an error dialog."));
        return new LeaderboardViewModel(client, errors);
    }

    [TestMethod]
    public async Task RefreshLanguage_LoadedPicture_PreservesConfirmedImage()
    {
        using LeaderboardHost host = new LeaderboardHost();
        host.Service.Entries[0].HasProfileImage = true;
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        model.EnableLeaderboardLoading();
        await model.LoadLeaderboard(10);
        await model.LoadPlayerPictures(host.CreateProfiles(), CreatePictureSession());
        BitmapSource? confirmed = model.Rows[0].Picture;
        string previousCulture = LocalizationManager.Instance.CultureName;
        try
        {
            LocalizationManager.Instance.CultureName = "es-MX";

            model.RefreshLanguage();

            Assert.AreSame(confirmed, model.Rows[0].Picture);
        }
        finally
        {
            LocalizationManager.Instance.CultureName = previousCulture;
        }
    }

    private static ClientSession CreatePictureSession()
    {
        ClientSession session = new ClientSession();
        session.StartAuthenticated(new AuthenticatedAccountSession(PictureSessionToken, 11,
            "Local", "local@example.test", "en-US", DateTime.UtcNow.AddHours(1)));
        return session;
    }

    private static byte[] CreatePlayerPicture()
    {
        byte[] pixel = { 0, 0, 255, 255 };
        BitmapSource source = BitmapSource.Create(1, 1, PictureResolution, PictureResolution,
            PixelFormats.Bgra32, null, pixel, pixel.Length);
        PngBitmapEncoder encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using MemoryStream stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    [ServiceContract(Name = "IPlayerProfileService", Namespace = "urn:reversi:services:v1")]
    public interface ILeaderboardImageTestService
    {
        [OperationContract(Action = "urn:reversi:services:v1/IPlayerProfileService/GetProfileImage",
            ReplyAction = "urn:reversi:services:v1/IPlayerProfileService/GetProfileImageResponse")]
        [FaultContract(typeof(Proxy.ProfileFault),
            Action =
                "urn:reversi:services:v1/IPlayerProfileService/GetProfileImageProfileFaultFault",
            Name = "ProfileFault", Namespace = "urn:reversi:contracts:v1")]
        [FaultContract(typeof(Proxy.ServiceFault),
            Action =
                "urn:reversi:services:v1/IPlayerProfileService/GetProfileImageServiceFaultFault",
            Name = "ServiceFault", Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.ImageContent GetProfileImage(string sessionToken, long? targetAccountId);
    }
}
