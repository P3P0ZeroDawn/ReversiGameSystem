using System;
using System.IO;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Features.Profiles;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class PlayerProfileViewModelTests
{
    [TestMethod]
    [DataRow(false, true)]
    [DataRow(true, false)]
    public async Task UpdateProfileImage_ServerResponse_TracksAcknowledgedSave(
        bool failSave, bool expectedSaved)
    {
        using ProfileHost host = new ProfileHost { FailImageSave = failSave, FailImage = true };
        PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, CreateSession());
        string path = CreateUploadImage();
        bool saveFailed = false;
        try
        {
            try
            {
                await profile.UpdateProfileImage(path);
            }
            catch (FaultException<ServerProxy.ServiceFault>)
                when (failSave)
            {
                saveFailed = true;
            }

            (bool SaveFailed, bool ImageSaved) expected = (failSave, expectedSaved);
            (bool SaveFailed, bool ImageSaved) actual = (saveFailed, profile.IsProfileImageSaved);

            Assert.AreEqual(expected, actual);
        }
        finally
        {
            profile.CloseProfile();
            File.Delete(path);
        }
    }

    [TestMethod]
    public async Task UpdateProfileImage_LoadFails_KeepsPreviousPicture()
    {
        using ProfileHost host = new ProfileHost();
        host.UpdateProfileImage(Token, new ServerProxy.ImageContent());
        PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, CreateSession());
        string path = CreateUploadImage();
        try
        {
            await profile.LoadProfile();
            BitmapSource? previous = profile.Picture;
            host.FailImage = true;

            await profile.UpdateProfileImage(path);

            Assert.AreSame(previous, profile.Picture);
        }
        finally
        {
            profile.CloseProfile();
            File.Delete(path);
        }
    }

    [TestMethod]
    [DataRow(false, false, "ProfileImageModification_SavedLoadFailureMessage", "es-MX")]
    [DataRow(false, false, "ProfileImageModification_SavedLoadFailureMessage", "en-US")]
    [DataRow(false, true, "ProfileImageModification_SavedDisplayFailureMessage", "es-MX")]
    [DataRow(false, true, "ProfileImageModification_SavedDisplayFailureMessage", "en-US")]
    [DataRow(true, false, "ProfileImageModification_PersistenceErrorMessage", "es-MX")]
    [DataRow(true, false, "ProfileImageModification_PersistenceErrorMessage", "en-US")]
    public void UpdateProfileImage_Failure_ShowsMessageForFailedStage(
        bool failSave, bool corruptImage, string messageKey, string cultureName)
    {
        void VerifyMessage()
        {
            using ProfileHost host = new ProfileHost();
            ClientSession session = ClientRuntime.CurrentSession;
            session.StartAuthenticated(new AuthenticatedAccountSession(
                Token, OwnAccountId, "Local", "local@example.test", "en-US", DateTime.MaxValue));
            PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, session);
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            string path = CreateUploadImage();
            ProfileImageSelectionService selection = new ProfileImageSelectionService(
                localization, new DialogService(localization), SelectImage);
            AccountInformationPage page = new AccountInformationPage(profile,
                new AccountViewModel(ClientRuntime.AccountService, session), selection);
            Window window = new Window { Content = page, ShowInTaskbar = false };
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close())
            {
                RespondToChoice = ConfirmImage
            };
            try
            {
                localization.CultureName = cultureName;
                using (ModalDialogDriver loading = new ModalDialogDriver(input => input.Close()))
                {
                    loading.Perform(window.Show, () => profile.IsReady && !profile.IsBusy);
                }
                host.FailImageSave = failSave;
                host.FailImage = !failSave && !corruptImage;
                host.CorruptImage = corruptImage;
                Button changePicture = (Button)page.FindName("profilePictureButton");

                dialogs.Submit(changePicture, () => dialogs.MessageCount > 0);

                Assert.AreEqual(localization[messageKey], dialogs.LastMessage);
            }
            finally
            {
                window.Close();
                profile.CloseProfile();
                session.Clear();
                File.Delete(path);
                localization.CultureName = previousCulture;
            }

            bool? SelectImage(OpenFileDialog dialog, Window? owner)
            {
                dialog.FileName = path;
                return true;
            }

            void ConfirmImage(Window dialog)
            {
                ((Button)dialog.FindName("confirmButton"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyMessage);
    }

    private static string CreateUploadImage()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllBytes(path,
            CreateImage(new byte[] { 0, 0, MaximumColorComponent, MaximumColorComponent }));
        return path;
    }
}
