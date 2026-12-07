using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Features.Profiles;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class PlayerProfileViewModelTests
{
    private const int InitialImageWrites = 1;
    private const int ImagePixelSize = 1;
    private const int JpegPixelStride = 3;
    private const byte MaximumColorComponent = 255;
    private const string JpegExtension = ".jpg";

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ProfileImage_Cancelled_DoesNotUpload(bool selectFile)
    {
        using ProfileHost host = new ProfileHost();
        host.UpdateProfileImage(Token, new Proxy.ImageContent());
        ClientSession session = CreateSession();
        PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, session);
        try
        {
            await profile.LoadProfile();

            VerifyImageCancellation(profile, session, selectFile);

            Assert.AreEqual(InitialImageWrites, host.ImageWrites);
        }
        finally
        {
            profile.CloseProfile();
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ProfileImage_Cancelled_PreservesConfirmedImage(bool selectFile)
    {
        using ProfileHost host = new ProfileHost();
        host.UpdateProfileImage(Token, new Proxy.ImageContent());
        ClientSession session = CreateSession();
        PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, session);
        try
        {
            await profile.LoadProfile();
            BitmapSource expectedPicture = profile.Picture
                ?? throw new InvalidOperationException(
                    "The confirmed profile image was not loaded.");

            BitmapSource? actualPicture = VerifyImageCancellation(profile, session, selectFile);

            Assert.AreSame(expectedPicture, actualPicture);
        }
        finally
        {
            profile.CloseProfile();
        }
    }

    private static BitmapSource? VerifyImageCancellation(
        PlayerProfileViewModel profile, ClientSession session, bool selectFile)
    {
        string imagePath = Path.Combine(Path.GetTempPath(),
            Guid.NewGuid().ToString("N") + JpegExtension);
        BitmapSource? actualPicture = null;
        try
        {
            WpfTestApplication.Current.VerifyScreen(VerifyScreen);
        }
        finally
        {
            File.Delete(imagePath);
        }

        return actualPicture;

        void VerifyScreen()
        {
            BitmapSource source = BitmapSource.Create(ImagePixelSize, ImagePixelSize,
                ImageResolution, ImageResolution, PixelFormats.Bgr24, null,
                new byte[] { 0, 0, MaximumColorComponent }, JpegPixelStride);
            JpegBitmapEncoder encoder = new JpegBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(source));
            using (FileStream stream = File.Create(imagePath))
            {
                encoder.Save(stream);
            }
            LocalizationManager localization = LocalizationManager.Instance;
            ProfileImageSelectionService selection = new ProfileImageSelectionService(
                localization, new DialogService(localization), SelectFile);
            AccountViewModel account = new AccountViewModel(ClientRuntime.AccountService, session);
            BitmapSource? previousPicture = ClientRuntime.CurrentSession.ProfilePicture;
            AccountInformationPage page;
            try
            {
                ClientRuntime.CurrentSession.UpdateProfilePicture(profile.Picture);
                page = new AccountInformationPage(profile, account, selection);
            }
            finally
            {
                ClientRuntime.CurrentSession.UpdateProfilePicture(previousPicture);
            }
            Button changePicture = (Button)page.FindName("profilePictureButton");
            if (selectFile)
            {
                page.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                    new Action(CancelConfirmation));
            }

            changePicture.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            actualPicture = (changePicture.Background as ImageBrush)?.ImageSource as BitmapSource;
        }

        bool? SelectFile(OpenFileDialog dialog, Window? owner)
        {
            dialog.FileName = imagePath;
            return selectFile;
        }

        void CancelConfirmation()
        {
            ConfirmationDialogWindow dialog = Application.Current.Windows
                .OfType<ConfirmationDialogWindow>().Single(window => window.IsVisible);
            Button cancel = (Button)dialog.FindName("cancelButton");
            cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
    }
}
