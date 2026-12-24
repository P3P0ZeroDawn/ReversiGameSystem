using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Features.Preferences;
using ReversiGameSystem.Profiles;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class SettingsViewModelTests
{
    private const int PreferencesAndBackgroundQueryCount = 2;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void NetworkRecovery_SettingsScreenLifetime_ControlsPreferenceReload(bool leaveScreen)
    {
        PreferencesClientFake client = new PreferencesClientFake();
        SettingsViewModel model = new SettingsViewModel(client, CreateSession());
        WpfTestApplication.Current.VerifyLoadedControl(
            CreateSettingsPage, VerifyRecovery);

        FrameworkElement CreateSettingsPage()
        {
            ClientRuntime.CurrentSession.Clear();
            return new SettingsPage(model, (_, _) => false);
        }

        void VerifyRecovery(FrameworkElement page, Window window)
        {
            if (leaveScreen)
            {
                window.Content = null;
                DrainPreferencesDispatcher(page);
            }
            int previousCalls = client.Calls;
            ClientRuntimeHeartbeatTests.SessionClientStub heartbeat =
                new ClientRuntimeHeartbeatTests.SessionClientStub(
                    SessionStatus.ServiceUnavailable, SessionStatus.Success);

            ClientRuntime.SendSessionHeartbeat(heartbeat, "preferences-recovery-test")
                .GetAwaiter().GetResult();
            ClientRuntime.SendSessionHeartbeat(heartbeat, "preferences-recovery-test")
                .GetAwaiter().GetResult();
            DrainPreferencesDispatcher(page);

            int expectedCalls = leaveScreen
                ? previousCalls : previousCalls + PreferencesAndBackgroundQueryCount;
            Assert.AreEqual(expectedCalls, client.Calls);
        }
    }

    private static void DrainPreferencesDispatcher(FrameworkElement page)
    {
        DispatcherFrame frame = new DispatcherFrame();
        page.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
            new Action(() => { frame.Continue = false; }));
        Dispatcher.PushFrame(frame);
    }

    [TestMethod]
    public void ChangeBoardBackground_CancelledFileSelection_DoesNotUpload()
    {
        CancelBackgroundSelection(false, (calls, expected, actual) => Assert.AreEqual(0, calls));
    }

    [TestMethod]
    public void ChangeBoardBackground_CancelledFileSelection_PreservesConfirmedPreview()
    {
        CancelBackgroundSelection(false,
            (calls, expected, actual) => Assert.AreSame(expected, actual));
    }

    [TestMethod]
    public void ChangeBoardBackground_CancelledConfirmation_DoesNotUpload()
    {
        CancelBackgroundSelection(true, (calls, expected, actual) => Assert.AreEqual(0, calls));
    }

    [TestMethod]
    public void ChangeBoardBackground_CancelledConfirmation_PreservesConfirmedPreview()
    {
        CancelBackgroundSelection(true,
            (calls, expected, actual) => Assert.AreSame(expected, actual));
    }

    private static void CancelBackgroundSelection(bool selectImage,
        Action<int, BitmapSource?, BitmapSource?> verify)
    {
        void VerifyCancellation()
        {
            string imagePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".jpg");
            UserPreferencesState.Reset();
            try
            {
                PreferencesClientFake client = new PreferencesClientFake
                {
                    Background = CreateImage(Colors.Blue)
                };
                client.Preferences.UseCustomBoardBackground = true;
                SettingsViewModel model = new SettingsViewModel(client, CreateSession());
                model.LoadPreferences().GetAwaiter().GetResult();
                BitmapSource expected = model.BackgroundPreview
                    ?? throw new InvalidOperationException(
                        "The confirmed background must have a preview.");
                SettingsPage page = new SettingsPage(model, SelectFile);
                Button change = (Button)page.FindName("changeBackgroundButton");
                Image preview = (Image)page.FindName("backgroundPreviewImage");
                page.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                page.Arrange(new Rect(page.DesiredSize));
                page.UpdateLayout();
                BindingOperations.GetBindingExpression(preview, Image.SourceProperty)
                    ?.UpdateTarget();
                if (selectImage)
                {
                    WriteBackgroundJpeg(imagePath);
                    page.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                        new Action(CancelConfirmation));
                }

                change.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                verify(client.WriteCalls, expected, (BitmapSource?)preview.Source);
            }
            finally
            {
                File.Delete(imagePath);
                UserPreferencesState.Reset();
            }

            bool? SelectFile(OpenFileDialog picker, Window? owner)
            {
                picker.FileName = imagePath;
                return selectImage;
            }

            void CancelConfirmation()
            {
                ConfirmationDialogWindow dialog = Application.Current.Windows
                    .OfType<ConfirmationDialogWindow>().Single(window => window.IsVisible);
                ((Button)dialog.FindName("cancelButton"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyCancellation);
    }

    private static void WriteBackgroundJpeg(string path)
    {
        PlayerImageContent image = CreateImage(Colors.Red);
        BitmapSource preview = PlayerImageService.CreatePreview(image)
            ?? throw new InvalidOperationException("The test image must have a preview.");
        JpegBitmapEncoder encoder = new JpegBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(preview));
        using (FileStream stream = File.Create(path))
        {
            encoder.Save(stream);
        }
    }
}
