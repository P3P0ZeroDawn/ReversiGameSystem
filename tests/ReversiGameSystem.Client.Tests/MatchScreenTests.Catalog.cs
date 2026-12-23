using System;
using System.Linq;
using System.ServiceModel;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class MatchScreenTests
{
    private const string CatalogMatchCode = "ABC234";
    private const string CatalogGuestName = "Guest";
    private const long CatalogAccountId = 1;
    private const int CatalogTurnDurationSeconds = 40;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Catalog_InitialLoad_ShowsJoinableMatch(bool guest)
    {
        void VerifyJoinableMatch(AvailableMatchesPage page, ObservableGameplayServiceStub _)
        {
            int expectedMatchCount = 1;
            ItemsControl matches = Control<ItemsControl>(page, "availableMatchesItemsControl");
            PumpUntil(() => matches.Items.Count == expectedMatchCount);
            int actualMatchCount = matches.Items.Count;

            Assert.AreEqual(expectedMatchCount, actualMatchCount);
        }

        VerifyCatalogScreen(VerifyJoinableMatch, guest);
    }

    [TestMethod]
    public void Catalog_AuthenticatedAccount_ShowsObservableMatches()
    {
        void VerifyObservableMatches(AvailableMatchesPage page, ObservableGameplayServiceStub _)
        {
            int expectedMatchCount = 2;
            ItemsControl matches = Control<ItemsControl>(page, "spectatableMatchesItemsControl");
            PumpUntil(() => matches.Items.Count == expectedMatchCount);
            int actualMatchCount = matches.Items.Count;

            Assert.AreEqual(expectedMatchCount, actualMatchCount);
        }

        VerifyCatalogScreen(VerifyObservableMatches);
    }

    [TestMethod]
    public void Catalog_Guest_HidesSpectatorSection()
    {
        void VerifyGuestSection(AvailableMatchesPage page, ObservableGameplayServiceStub _)
        {
            Visibility expectedVisibility = Visibility.Collapsed;
            Visibility actualVisibility = Control<Border>(page, "spectatorSection").Visibility;

            Assert.AreEqual(expectedVisibility, actualVisibility);
        }

        VerifyCatalogScreen(VerifyGuestSection, guest: true);
    }

    [TestMethod]
    public void Catalog_Guest_DoesNotQueryObservableMatches()
    {
        void VerifyGuestQueries(AvailableMatchesPage _, ObservableGameplayServiceStub service)
        {
            int expectedQueryCount = 0;
            int actualQueryCount = service.ListCalls;

            Assert.AreEqual(expectedQueryCount, actualQueryCount);
        }

        VerifyCatalogScreen(VerifyGuestQueries, guest: true);
    }

    [TestMethod]
    [DataRow("en-US", "There are no matches in progress.")]
    [DataRow("es-MX", "No hay partidas en curso.")]
    public void Catalog_EmptyObservableReply_ShowsLocalizedEmptyMessage(
        string cultureName, string expectedMessage)
    {
        void ConfigureEmptyCatalog(ObservableGameplayServiceStub service)
        {
            service.Matches = Array.Empty<Proxy.MatchInformation>();
        }

        void VerifyEmptyMessage(AvailableMatchesPage page, ObservableGameplayServiceStub _)
        {
            LocalizationManager.Instance.CultureName = cultureName;
            TextBlock message = Control<TextBlock>(page, "emptyObservableMatchesTextBlock");
            PumpUntil(() => message.Text == expectedMessage);
            string actualMessage = message.Text;

            Assert.AreEqual(expectedMessage, actualMessage);
        }

        VerifyCatalogScreen(VerifyEmptyMessage, configure: ConfigureEmptyCatalog);
    }

    [TestMethod]
    public void Catalog_Callback_RemovesUnavailableJoinableMatch()
    {
        void VerifyAvailableChanges(
            AvailableMatchesPage page, ObservableGameplayServiceStub service)
        {
            ItemsControl matches = Control<ItemsControl>(page, "availableMatchesItemsControl");
            PumpUntil(() => matches.Items.Count == 1);
            service.AvailableMatches = Array.Empty<Proxy.AvailableMatch>();
            int expectedMatchCount = 0;

            service.PublishCatalogChanges();
            PumpUntil(() => matches.Items.Count == expectedMatchCount);
            int actualMatchCount = matches.Items.Count;

            Assert.AreEqual(expectedMatchCount, actualMatchCount);
        }

        VerifyCatalogScreen(VerifyAvailableChanges);
    }

    [TestMethod]
    public void Catalog_Callback_RefreshesObservableMatches()
    {
        void VerifyObservableChanges(
            AvailableMatchesPage page, ObservableGameplayServiceStub service)
        {
            ItemsControl matches = Control<ItemsControl>(page, "spectatableMatchesItemsControl");
            PumpUntil(() => matches.Items.Count == 2);
            service.Matches = new[] { service.Matches[0] };
            int expectedMatchCount = 1;

            service.PublishCatalogChanges();
            PumpUntil(() => matches.Items.Count == expectedMatchCount);
            int actualMatchCount = matches.Items.Count;

            Assert.AreEqual(expectedMatchCount, actualMatchCount);
        }

        VerifyCatalogScreen(VerifyObservableChanges);
    }

    [TestMethod]
    public void Catalog_PendingObservableRefresh_ShowsLoadingMessage()
    {
        void VerifyLoadingMessage(AvailableMatchesPage page, ObservableGameplayServiceStub service)
        {
            ItemsControl matches = Control<ItemsControl>(page, "spectatableMatchesItemsControl");
            PumpUntil(() => matches.Items.Count == 2);
            string actualLoadingMessage = string.Empty;
            string expectedLoadingMessage =
                LocalizationManager.Instance["ObservableMatches_Updating"];

            void CaptureLoadingMessage()
            {
                actualLoadingMessage =
                    Control<ContentControl>(page, "observableLoadingIndicator").Content.ToString()
                    ?? string.Empty;
            }

            service.BeforeListResponse = () => page.Dispatcher.Invoke(CaptureLoadingMessage);
            service.PublishCatalogChanges();
            PumpUntil(() => actualLoadingMessage.Length > 0);

            Assert.AreEqual(expectedLoadingMessage, actualLoadingMessage);
        }

        VerifyCatalogScreen(VerifyLoadingMessage);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Catalog_PendingRefresh_ShowsSharedLoadingIndicator(bool observing)
    {
        void VerifyIndicator(AvailableMatchesPage page, ObservableGameplayServiceStub service)
        {
            string indicatorName = observing
                ? "observableLoadingIndicator" : "joinableLoadingIndicator";
            bool indicatorWasVisible = false;
            PumpUntil(() => Control<ItemsControl>(page, "spectatableMatchesItemsControl")
                .Items.Count == 2);
            void CaptureIndicator()
            {
                indicatorWasVisible =
                    Control<ContentControl>(page, indicatorName).Visibility == Visibility.Visible;
            }
            void InspectPendingQuery()
            {
                page.Dispatcher.Invoke(CaptureIndicator);
            }
            if (observing)
            {
                service.BeforeListResponse = InspectPendingQuery;
            }
            else
            {
                service.BeforeAvailableListResponse = InspectPendingQuery;
            }

            service.PublishCatalogChanges();
            PumpUntil(() => indicatorWasVisible);

            Assert.IsTrue(indicatorWasVisible);
        }
        VerifyCatalogScreen(VerifyIndicator);
    }

    [TestMethod]
    public void Catalog_PageUnloadedWhileOpening_UnsubscribesAfterConfirmation()
    {
        void UnloadCatalogWindow()
        {
            Window window = Application.Current.Windows.OfType<Window>().Single(candidate =>
                candidate.Content is Frame frame && frame.Content is AvailableMatchesPage);
            window.Content = null;
        }

        void ConfigurePendingOpening(ObservableGameplayServiceStub service)
        {
            service.BeforeCatalogOpenResponse = () =>
                Application.Current.Dispatcher.Invoke(UnloadCatalogWindow);
        }

        void VerifyUnsubscription(AvailableMatchesPage _, ObservableGameplayServiceStub service)
        {
            PumpUntil(() => service.CatalogCloseCalls > 0);
            bool actualHasUnsubscribed = service.CatalogCloseCalls > 0;

            Assert.IsTrue(actualHasUnsubscribed);
        }

        VerifyCatalogScreen(VerifyUnsubscription, configure: ConfigurePendingOpening);
    }

    [TestMethod]
    public void Catalog_PageUnloadedDuringAvailableQuery_EndsSubscription()
    {
        void VerifyClosedChannel(AvailableMatchesPage page, ObservableGameplayServiceStub service)
        {
            void UnloadPage()
            {
                Window window = Window.GetWindow(page)
                    ?? throw new InvalidOperationException("The catalog window is unavailable.");
                window.Content = null;
            }

            service.BeforeAvailableListResponse = () => page.Dispatcher.Invoke(UnloadPage);

            service.PublishCatalogChanges();
            PumpUntil(() => service.CatalogCloseCalls > 0 || !service.IsCatalogChannelOpen);
            bool actualHasReleasedSubscription =
                service.CatalogCloseCalls > 0 || !service.IsCatalogChannelOpen;

            Assert.IsTrue(actualHasReleasedSubscription);
        }

        VerifyCatalogScreen(VerifyClosedChannel);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Catalog_FailedRefresh_ShowsRetainedDataWarning(bool observing)
    {
        string expectedMessage =
            LocalizationManager.Instance["AvailableMatches_PreviousMatchesFailureMessage"];
        VerifyFailedCatalogRefresh(observing, (_, dialogs) =>
            Assert.AreEqual(expectedMessage, dialogs.LastMessage));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Catalog_FailedRefresh_ShowsOneAlert(bool observing)
    {
        VerifyFailedCatalogRefresh(observing, (_, dialogs) =>
            Assert.AreEqual(1, dialogs.MessageCount));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Catalog_FailedRefresh_RemovesLoadingIndicator(bool observing)
    {
        VerifyFailedCatalogRefresh(observing, (indicator, _) =>
            Assert.IsFalse(Equals(true, indicator.Tag)));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Catalog_InitialQueryFailures_ShowOneAlert(bool failBothQueries)
    {
        VerifyFailedCatalogOpening(failBothQueries, (_, dialogs) =>
            Assert.AreEqual(1, dialogs.MessageCount));
    }

    [TestMethod]
    [DataRow(false, "AvailableMatches_JoinableLoadFailureMessage")]
    [DataRow(true, "AvailableMatches_CatalogLoadFailureMessage")]
    public void Catalog_InitialQueryFailures_DescribeAffectedLists(
        bool failBothQueries, string messageKey)
    {
        VerifyFailedCatalogOpening(failBothQueries, (_, dialogs) =>
            Assert.AreEqual(LocalizationManager.Instance[messageKey], dialogs.LastMessage));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Catalog_InitialQueryFailure_DoesNotRepeatAlertInPanel(bool failBothQueries)
    {
        void VerifyState(AvailableMatchesPage page, ModalDialogDriver _)
        {
            Assert.IsNull(page.FindName("joinableStatusTextBlock"));
        }
        VerifyFailedCatalogOpening(failBothQueries, VerifyState);
    }

    private static void VerifyFailedCatalogRefresh(bool observing,
        Action<ContentControl, ModalDialogDriver> verify)
    {
        void VerifyRefresh(AvailableMatchesPage page, ObservableGameplayServiceStub service)
        {
            string indicatorName = observing
                ? "observableLoadingIndicator" : "joinableLoadingIndicator";
            ContentControl indicator = Control<ContentControl>(page, indicatorName);
            PumpUntil(() => Control<ItemsControl>(page, "spectatableMatchesItemsControl")
                .Items.Count == 2);
            if (observing)
            {
                service.BeforeListResponse = RejectCatalogQuery;
            }
            else
            {
                service.BeforeAvailableListResponse = RejectCatalogQuery;
            }
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());

            dialogs.Perform(service.PublishCatalogChanges,
                () => dialogs.MessageCount > 0);

            verify(indicator, dialogs);
        }
        VerifyCatalogScreen(VerifyRefresh);
    }

    private static void VerifyFailedCatalogOpening(bool failBothQueries,
        Action<AvailableMatchesPage, ModalDialogDriver> verify)
    {
        void VerifyOpening()
        {
            ClientRuntime.CurrentSession.StartAuthenticated(new AuthenticatedAccountSession(
                ObserverSessionToken, CatalogAccountId, "Observer", "observer@example.test",
                "en-US",
                DateTime.UtcNow.Add(ReplaySessionLifetime)));
            using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
            service.BeforeAvailableListResponse = RejectCatalogQuery;
            if (failBothQueries)
            {
                service.BeforeListResponse = RejectCatalogQuery;
            }
            AvailableMatchesPage page = new AvailableMatchesPage(service.Catalog, null);
            Window window = CreateScreenWindow(page);
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            try
            {
                dialogs.Perform(window.Show, () => page.IsLoaded && page.IsEnabled);

                verify(page, dialogs);
            }
            finally
            {
                CloseScreenWindow(window, page);
                ClientRuntime.CurrentSession.Clear();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyOpening);
    }

    private static void RejectCatalogQuery()
    {
        throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
    }

    private static void VerifyCatalogScreen(
        Action<AvailableMatchesPage, ObservableGameplayServiceStub> verification,
        bool guest = false,
        Action<ObservableGameplayServiceStub>? configure = null)
    {
        void VerifyCatalog()
        {
            string previousCulture = LocalizationManager.Instance.CultureName;
            ClientRuntime.CurrentSession.Clear();
            string? guestName = null;
            if (guest)
            {
                guestName = CatalogGuestName;
                ClientRuntime.CurrentSession.StartGuest(new GuestAccountSession(
                    ObserverSessionToken, guestName, DateTime.UtcNow.Add(ReplaySessionLifetime)));
            }
            else
            {
                ClientRuntime.CurrentSession.StartAuthenticated(new AuthenticatedAccountSession(
                    ObserverSessionToken, CatalogAccountId, "Observer", "observer@example.test",
                    "en-US",
                    DateTime.UtcNow.Add(ReplaySessionLifetime)));
            }

            using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
            service.AvailableMatches = new[]
            {
                new Proxy.AvailableMatch
                {
                    MatchCode = CatalogMatchCode,
                    CreatorDisplayName = "Creator",
                    TurnDurationSeconds = CatalogTurnDurationSeconds
                }
            };
            configure?.Invoke(service);
            AvailableMatchesPage page = new AvailableMatchesPage(service.Catalog, guestName);
            Window window = CreateScreenWindow(page);
            try
            {
                window.Show();
                PumpUntil(() => service.CatalogOpenCalls > 0
                    && (!page.IsLoaded || page.IsEnabled && service.AvailableListCalls > 0));
                verification(page, service);
            }
            finally
            {
                CloseScreenWindow(window, page);
                ClientRuntime.CurrentSession.Clear();
                LocalizationManager.Instance.CultureName = previousCulture;
            }
        }

        WpfTestApplication.Current.VerifyScreen(VerifyCatalog);
    }


}
