using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class DialogServiceTests
{
    private const int HeaderWidth = 340;

    [TestMethod]
    [DataRow(false, "es-MX")]
    [DataRow(true, "es-MX")]
    [DataRow(false, "en-US")]
    [DataRow(true, "en-US")]
    public void ProgressHeader_ActivityChanges_DoesNotMoveFollowingContent(
        bool initiallyActive, string cultureName)
    {
        void VerifyHeader(FrameworkElement control, Window window)
        {
            StackPanel panel = (StackPanel)control;
            Grid header = (Grid)panel.Children[0];
            ContentControl indicator = (ContentControl)header.Children[1];
            Button followingContent = (Button)panel.Children[1];
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            try
            {
                localization.CultureName = cultureName;
                indicator.Tag = initiallyActive;
                panel.UpdateLayout();
                double previousPosition = followingContent.TranslatePoint(new Point(), panel).Y;

                DialogService dialogs = new DialogService(localization);
                dialogs.ShowQueryLoading(indicator, true);
                indicator.Tag = !initiallyActive;
                panel.UpdateLayout();

                Assert.AreEqual(previousPosition,
                    followingContent.TranslatePoint(new Point(), panel).Y);
            }
            finally
            {
                localization.CultureName = previousCulture;
            }
        }
        WpfTestApplication.Current.VerifyLoadedControl(CreateHeaderPanel, VerifyHeader);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void CodeDialog_RequestPending_ShowsProgressUntilResponse(bool observePending)
    {
        void VerifyProgress()
        {
            TaskCompletionSource<bool> request = new TaskCompletionSource<bool>();
            TextInputDialogOptions options = new TextInputDialogOptions(
                "LoginScreen_VerificationCodeDialogTitle",
                "LoginScreen_VerificationCodeDialogMessage",
                "LoginScreen_VerificationCodeDialogLabel");
            TextInputDialogWindow dialog = new TextInputDialogWindow(
                options, LocalizationManager.Instance);
            ContentControl indicator = (ContentControl)dialog.FindName("requestProgressIndicator");
            bool visible = false;
            Task<bool?>? operation = null;
            using ModalDialogDriver dialogs = new ModalDialogDriver(CompleteRequest);
            void ShowCodeRequest()
            {
                operation = dialog.ShowDuringRequest(request.Task, true);
            }
            void CompleteRequest(TextInputDialogWindow currentDialog)
            {
                if (observePending)
                {
                    visible = (bool)indicator.Tag;
                }
                request.SetResult(false);
            }

            dialogs.Perform(ShowCodeRequest, () => operation?.IsCompleted == true);
            operation?.GetAwaiter().GetResult();
            if (!observePending)
            {
                visible = (bool)indicator.Tag;
            }

            Assert.AreEqual(observePending, visible);
        }
        WpfTestApplication.Current.VerifyScreen(VerifyProgress);
    }

    [TestMethod]
    public void RequestProgress_ServiceFault_PropagatesOriginalFailure()
    {
        void VerifyFailure()
        {
            TaskCompletionSource<bool> request = new TaskCompletionSource<bool>();
            FaultException<ServerProxy.ServiceFault> failure =
                new FaultException<ServerProxy.ServiceFault>(new ServerProxy.ServiceFault());
            MessageDialogWindow dialog = new MessageDialogWindow(
                LocalizationManager.Instance["LoginScreen_Title"], string.Empty);
            FaultException<ServerProxy.ServiceFault>? observed = null;
            dialog.Loaded += RejectRequest;
            void RejectRequest(object sender, RoutedEventArgs arguments)
            {
                request.SetException(failure);
            }

            try
            {
                dialog.ShowDuringRequest(request.Task).GetAwaiter().GetResult();
            }
            catch (FaultException<ServerProxy.ServiceFault> exception)
            {
                observed = exception;
            }

            Assert.AreSame(failure, observed);
        }
        WpfTestApplication.Current.VerifyScreen(VerifyFailure);
    }

    private static FrameworkElement CreateHeaderPanel()
    {
        Grid header = new Grid
        {
            Style = (Style)Application.Current.FindResource("ProgressHeaderStyle")
        };
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        TextBlock title = new TextBlock
        {
            Style = (Style)Application.Current.FindResource("MainMenuSectionTitleStyle"),
            Margin = new Thickness(),
            VerticalAlignment = VerticalAlignment.Center
        };
        title.SetBinding(TextBlock.TextProperty,
            new Binding("[MainMenu_TopWinnersTitle]") { Source = LocalizationManager.Instance });
        ContentControl indicator = new ContentControl
        {
            Style = (Style)Application.Current.FindResource("OperationProgressIndicatorStyle")
        };
        Grid.SetColumn(indicator, 1);
        header.Children.Add(title);
        header.Children.Add(indicator);
        StackPanel panel = new StackPanel { Width = HeaderWidth };
        panel.Children.Add(header);
        panel.Children.Add(new Button { Content = "Content" });
        return panel;
    }
}
