using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed class DialogServiceTests
{
    private const string FailureMessageKey = "Leaderboard_LoadFailureMessage";

    [TestMethod]
    public void ShowQueryFailure_DisplaysOneLocalizedMessage()
    {
        void VerifyNotice()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            DialogService dialogs = new DialogService(localization);
            TextBlock status = new TextBlock();

            dialogs.ShowQueryFailure(status, FailureMessageKey);

            Assert.AreEqual(localization[FailureMessageKey], status.Text);
        }
        WpfTestApplication.Current.VerifyScreen(VerifyNotice);
    }

    [TestMethod]
    [DataRow(false, "Friends_Loading")]
    [DataRow(true, "Friends_Updating")]
    public void ShowQueryLoading_UsesTextForInitialOrPreviousData(bool updating, string messageKey)
    {
        void VerifyMessage()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            DialogService dialogs = new DialogService(localization);
            ContentControl indicator = new ContentControl();

            dialogs.ShowQueryLoading(indicator, "Friends", updating);

            Assert.AreEqual(localization[messageKey], indicator.Content);
        }
        WpfTestApplication.Current.VerifyScreen(VerifyMessage);
    }

    [TestMethod]
    [DataRow(true, Visibility.Visible)]
    [DataRow(false, Visibility.Hidden)]
    public void QueryLoadingIndicator_ActivityControlsVisibility(bool active, Visibility expected)
    {
        void VerifyIndicator(FrameworkElement control, Window window)
        {
            ContentControl indicator = (ContentControl)control;
            DialogService dialogs = new DialogService(LocalizationManager.Instance);
            dialogs.ShowQueryLoading(indicator, "Friends", false);

            indicator.Tag = active;
            MatchScreenTests.PumpUntil(() => indicator.Visibility == expected);

            Assert.AreEqual(expected, indicator.Visibility);
        }
        FrameworkElement CreateIndicator()
        {
            return new ContentControl
            {
                Style = (Style)Application.Current.FindResource("QueryLoadingIndicatorStyle")
            };
        }
        WpfTestApplication.Current.VerifyLoadedControl(CreateIndicator, VerifyIndicator);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void QueryLoadingIndicator_ActivityChanges_KeepsReservedHeight(bool initiallyActive)
    {
        void VerifyHeight(FrameworkElement control, Window window)
        {
            ContentControl indicator = (ContentControl)control;
            DialogService dialogs = new DialogService(LocalizationManager.Instance);
            indicator.Tag = initiallyActive;
            indicator.UpdateLayout();
            double previousHeight = indicator.ActualHeight;

            dialogs.ShowQueryLoading(indicator, "Friends", false);
            indicator.Tag = !initiallyActive;
            indicator.UpdateLayout();

            Assert.AreEqual(previousHeight, indicator.ActualHeight);
        }
        FrameworkElement CreateIndicator()
        {
            return new ContentControl
            {
                Style = (Style)Application.Current.FindResource("QueryLoadingIndicatorStyle")
            };
        }
        WpfTestApplication.Current.VerifyLoadedControl(CreateIndicator, VerifyHeight);
    }

}
