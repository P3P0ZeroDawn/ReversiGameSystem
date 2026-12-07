using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed class MessageDialogTests
{
    private const string DialogTitle = "Test message";
    private const string DialogContent = "A message that can be closed.";
    private const string LanguageTitleKey = "Common_ChangeLanguageTitle";
    private const string LanguageMessageKey = "Common_ChangeLanguageMessage";
    private const int LongMessageLineCount = 60;
    private const double SmallWindowHeight = 320;
    private const double ImageResolution = 96;

    [TestMethod]
    [DataRow(nameof(DialogService.ShowInformation))]
    [DataRow(nameof(DialogService.ShowWarning))]
    [DataRow(nameof(DialogService.ShowError))]
    public void LocalizedAlert_AnySeverity_UsesMessageDialog(string operation)
    {
        void VerifyDialog()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            DialogService dialogs = new DialogService(localization);
            Window owner = new Window();
            owner.Show();
            string expectedMessage = localization[LanguageMessageKey];
            string actualMessage = string.Empty;
            owner.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Close));

            switch (operation)
            {
                case nameof(DialogService.ShowInformation):
                    dialogs.ShowInformation(owner, LanguageTitleKey, LanguageMessageKey);
                    break;
                case nameof(DialogService.ShowWarning):
                    dialogs.ShowWarning(owner, LanguageTitleKey, LanguageMessageKey);
                    break;
                case nameof(DialogService.ShowError):
                    dialogs.ShowError(owner, LanguageTitleKey, LanguageMessageKey);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(operation));
            }

            Assert.AreEqual(expectedMessage, actualMessage);

            void Close()
            {
                MessageDialogWindow dialog = Application.Current.Windows
                    .OfType<MessageDialogWindow>().Single();
                TextBlock message = (TextBlock)dialog.FindName("dialogMessageTextBlock");
                actualMessage = message.Text;
                dialog.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    [TestMethod]
    public void Confirmation_Accepted_ReturnsTrue()
    {
        void VerifyDialog()
        {
            DialogService dialogs = new DialogService(LocalizationManager.Instance);
            Window owner = new Window();
            owner.Show();
            owner.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Confirm));

            bool actualConfirmed = dialogs.Confirm(owner, LanguageTitleKey, LanguageMessageKey);

            Assert.IsTrue(actualConfirmed);

            void Confirm()
            {
                ConfirmationDialogWindow dialog = Application.Current.Windows
                    .OfType<ConfirmationDialogWindow>().Single();
                Button confirm = (Button)dialog.FindName("confirmButton");
                confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    [TestMethod]
    public void Confirmation_Loaded_FocusesCancelButton()
    {
        void VerifyDialog()
        {
            DialogService dialogs = new DialogService(LocalizationManager.Instance);
            Window owner = new Window();
            owner.Show();
            bool actualCancelFocused = false;
            owner.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Cancel));

            dialogs.Confirm(owner, LanguageTitleKey, LanguageMessageKey);

            Assert.IsTrue(actualCancelFocused);

            void Cancel()
            {
                ConfirmationDialogWindow dialog = Application.Current.Windows
                    .OfType<ConfirmationDialogWindow>().Single();
                Button cancel = (Button)dialog.FindName("cancelButton");
                actualCancelFocused = Keyboard.FocusedElement == cancel;
                cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    [TestMethod]
    [DataRow("en-US", "Close")]
    [DataRow("es-MX", "Cerrar")]
    public void MessageDialog_SelectedLanguage_LocalizesCloseButton(
        string cultureName, string expectedCaption)
    {
        void VerifyDialog()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            try
            {
                localization.CultureName = cultureName;
                MessageDialogWindow dialog = new MessageDialogWindow(DialogTitle, DialogContent);
                Button close = (Button)dialog.FindName("closeButton");

                Assert.AreEqual(expectedCaption, close.Content);
            }
            finally
            {
                localization.CultureName = previousCulture;
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    [TestMethod]
    public void MessageDialog_Loaded_FocusesCloseButton()
    {
        void VerifyDialog()
        {
            MessageDialogWindow dialog = new MessageDialogWindow(DialogTitle, DialogContent);
            bool actualCloseFocused = false;
            dialog.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Close));

            dialog.ShowDialog();

            Assert.IsTrue(actualCloseFocused);

            void Close()
            {
                Button close = (Button)dialog.FindName("closeButton");
                actualCloseFocused = Keyboard.FocusedElement == close;
                close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    [TestMethod]
    public void MessageDialog_CloseButton_ClosesWindow()
    {
        void VerifyDialog()
        {
            MessageDialogWindow dialog = new MessageDialogWindow(DialogTitle, DialogContent);
            dialog.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Close));

            dialog.ShowDialog();

            Assert.IsFalse(dialog.IsVisible);

            void Close()
            {
                Button close = (Button)dialog.FindName("closeButton");
                close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    [TestMethod]
    public void MessageDialog_LongText_ScrollsWithinSmallWindow()
    {
        void VerifyDialog()
        {
            string content = string.Join(Environment.NewLine,
                Enumerable.Repeat(DialogContent, LongMessageLineCount));
            MessageDialogWindow dialog = new MessageDialogWindow(DialogTitle, content)
            {
                MaxHeight = SmallWindowHeight
            };
            bool actualContentScrollable = false;
            dialog.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Close));

            dialog.ShowDialog();

            Assert.IsTrue(actualContentScrollable);

            void Close()
            {
                ScrollViewer scroll = (ScrollViewer)dialog.FindName("messageScrollViewer");
                actualContentScrollable = scroll.ScrollableHeight > 0;
                SaveDialogImage(dialog, "message-long.png");
                dialog.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    [TestMethod]
    public void MessageDialog_LongText_KeepsCloseButtonVisible()
    {
        void VerifyDialog()
        {
            string content = string.Join(Environment.NewLine,
                Enumerable.Repeat(DialogContent, LongMessageLineCount));
            MessageDialogWindow dialog = new MessageDialogWindow(DialogTitle, content)
            {
                MaxHeight = SmallWindowHeight
            };
            bool actualCloseVisible = false;
            dialog.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Close));

            dialog.ShowDialog();

            Assert.IsTrue(actualCloseVisible);

            void Close()
            {
                Button close = (Button)dialog.FindName("closeButton");
                Point bottom = close.TranslatePoint(new Point(0, close.ActualHeight), dialog);
                actualCloseVisible = close.ActualHeight > 0 && bottom.Y <= dialog.ActualHeight;
                dialog.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    [TestMethod]
    public void ShowMessage_VisibleOwner_AssignsOwnerToDialog()
    {
        void VerifyDialog()
        {
            Window owner = new Window();
            owner.Show();
            bool actualOwnerAssigned = false;
            owner.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Close));

            DialogService.ShowMessage(owner, DialogTitle, DialogContent);

            Assert.IsTrue(actualOwnerAssigned);

            void Close()
            {
                MessageDialogWindow dialog = Application.Current.Windows
                    .OfType<MessageDialogWindow>().Single();
                actualOwnerAssigned = ReferenceEquals(owner, dialog.Owner);
                SaveDialogImage(dialog, "message-short.png");
                dialog.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyDialog);
    }

    private static void SaveDialogImage(Window dialog, string filename)
    {
        RenderTargetBitmap bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(dialog.ActualWidth), (int)Math.Ceiling(dialog.ActualHeight),
            ImageResolution, ImageResolution, PixelFormats.Pbgra32);
        bitmap.Render(dialog);
        PngBitmapEncoder encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        string directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DialogReview");
        Directory.CreateDirectory(directory);
        using FileStream stream = File.Create(Path.Combine(directory, filename));
        encoder.Save(stream);
    }
}
