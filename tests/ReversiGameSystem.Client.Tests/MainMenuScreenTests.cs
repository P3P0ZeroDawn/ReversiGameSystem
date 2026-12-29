using System;
using System.Globalization;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Features.Authentication;
using ReversiGameSystem.Features.Friendships;
using ReversiGameSystem.Features.Leaderboards;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using FriendshipStub = ReversiGameSystem.Client.Tests.FriendshipViewModelTests.FriendshipClientStub;
using LeaderboardHost = ReversiGameSystem.Client.Tests.LeaderboardViewModelTests.LeaderboardHost;
using SessionStub = ReversiGameSystem.Client.Tests.LoginScreenTests.SessionClientStub;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed class MainMenuScreenTests
{
    private const double TextMeasurementTolerance = 1;
    private const long AccountId = 1;
    private const long FriendAccountId = 2;
    private const string FriendName = "Bob";

    [TestMethod]
    public void MainMenu_ConfirmedFriends_DisplaysFriend()
    {
        FriendshipStub friends = CreateFriends();
        void VerifyFriends(MainMenuPage page)
        {
            ItemsControl rows = (ItemsControl)page.FindName("friendsItemsControl");

            Assert.AreEqual(FriendName, ((FriendItem)rows.Items[0]).Username);
        }
        VerifyMenu(friends, VerifyFriends);
    }

    [TestMethod]
    public void MainMenu_ConfirmedEmptyFriends_ShowsEmptyMessage()
    {
        FriendshipStub friends = new FriendshipStub();
        void VerifyEmpty(MainMenuPage page)
        {
            TextBlock empty = (TextBlock)page.FindName("friendsEmptyTextBlock");

            Assert.AreEqual(Visibility.Visible, empty.Visibility);
        }
        VerifyMenu(friends, VerifyEmpty);
    }

    [TestMethod]
    public void MainMenu_NoGlobalSession_KeepsDefaultFriendPicture()
    {
        ClientRuntime.CurrentSession.Clear();
        FriendshipStub friends = new FriendshipStub
        {
            Friends = new[] { new FriendSummary(FriendAccountId, FriendName, true, true) }
        };
        void VerifyPicture(MainMenuPage page)
        {
            ItemsControl rows = (ItemsControl)page.FindName("friendsItemsControl");

            Assert.IsNull(((FriendItem)rows.Items[0]).Picture);
        }
        VerifyMenu(friends, VerifyPicture);
    }

    [TestMethod]
    [DataRow((int)FriendshipStatus.ServiceUnavailable,
        "Friends_LoadFailureMessageConnection")]
    [DataRow((int)FriendshipStatus.InvalidSession, "Friends_SessionUnavailable")]
    [DataRow((int)FriendshipStatus.InactiveAccount, "Friends_SessionUnavailable")]
    public void MainMenu_FriendsUnavailable_ShowsSpecificStatus(int statusCode, string resourceKey)
    {
        FriendshipStub friends = CreateFriends();
        friends.FriendsStatus = (FriendshipStatus)statusCode;
        friends.IsConnected = false;
        void VerifyUnavailable(MainMenuPage page)
        {
            TextBlock status = (TextBlock)page.FindName("friendsStatusTextBlock");

            string expectedMessage = LocalizationManager.Instance[resourceKey];
            Assert.AreEqual(expectedMessage, status.Text);
        }
        VerifyMenu(friends, VerifyUnavailable);
    }

    [TestMethod]
    public void MainMenu_RefreshWithoutConnection_PreservesFriends()
    {
        FriendshipStub friends = CreateFriends();
        void VerifyRetainedRows(MainMenuPage page)
        {
            friends.FriendsStatus = FriendshipStatus.ServiceUnavailable;
            friends.IsConnected = false;
            Button refresh = (Button)page.FindName("refreshFriendsButton");
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());

            dialogs.Submit(refresh, () => refresh.IsEnabled);

            Assert.AreEqual(1, ((ItemsControl)page.FindName("friendsItemsControl")).Items.Count);
        }
        VerifyMenu(friends, VerifyRetainedRows);
    }

    [TestMethod]
    [DataRow((int)FriendshipStatus.Success, "FriendRemoval_SuccessMessage")]
    [DataRow((int)FriendshipStatus.FriendshipNotFound, "FriendRemoval_NotFoundMessage")]
    [DataRow((int)FriendshipStatus.ServiceUnavailable,
        "FriendRemoval_ServerConnectionFailedMessage")]
    public void MainMenu_RemoveFriend_ShowsConfirmedOutcome(int statusCode, string messageKey)
    {
        FriendshipStub friends = CreateFriends();
        friends.Operation = Task.FromResult((FriendshipStatus)statusCode);
        void VerifyRemoval(MainMenuPage page)
        {
            Button remove = FindFriendButton(page, "MainMenu_RemoveFriendButton");
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close())
            {
                RespondToChoice = ConfirmChoice
            };
            string expectedMessage = string.Format(LocalizationManager.Instance[messageKey],
                FriendName);

            dialogs.Submit(remove, () => page.IsEnabled);

            Assert.AreEqual(expectedMessage, dialogs.LastMessage);
        }
        VerifyMenu(friends, VerifyRemoval);
    }

    [TestMethod]
    public void MainMenu_Instructions_ShowsRules()
    {
        void VerifyInstructions(MainMenuPage page)
        {
            Button instructions = (Button)page.FindName("instructionsButton");
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            InstructionsService service = new InstructionsService(
                key => LocalizationManager.Instance[key]);
            string expectedMessage = service.LoadGeneral().Message;

            dialogs.Submit(instructions, () => instructions.IsEnabled);

            Assert.AreEqual(expectedMessage, dialogs.LastMessage);
        }
        VerifyMenu(CreateFriends(), VerifyInstructions);
    }

    [TestMethod]
    public void MainMenu_LogoutServerFailure_ShowsSpecificMessage()
    {
        void VerifyFailure(MainMenuPage page)
        {
            Button logout = (Button)page.FindName("logoutButton");
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());

            dialogs.Submit(logout, () => page.IsEnabled);

            Assert.AreEqual(LocalizationManager.Instance["Session_CloseServerFailureMessage"],
                dialogs.LastMessage);
        }
        Exception failure = new FaultException<ServerProxy.ServiceFault>(
            new ServerProxy.ServiceFault());
        VerifyMenu(CreateFriends(), VerifyFailure, closeFailure: failure);
    }

    [TestMethod]
    public void MainMenu_InstructionsResourceMissing_ShowsSpecificMessage()
    {
        void VerifyFailure(MainMenuPage page)
        {
            Button instructions = (Button)page.FindName("instructionsButton");
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());

            dialogs.Submit(instructions, () => instructions.IsEnabled);

            Assert.AreEqual(LocalizationManager.Instance["Instructions_UnavailableMessage"],
                dialogs.LastMessage);
        }
        InstructionsService instructions = new InstructionsService(_ => string.Empty);
        VerifyMenu(CreateFriends(), VerifyFailure, instructionsService: instructions);
    }

    [TestMethod]
    public void MainMenu_LogoutUnavailable_ShowsRetryMessage()
    {
        void VerifySession(MainMenuPage page)
        {
            Button logout = (Button)page.FindName("logoutButton");
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());

            dialogs.Submit(logout, () => page.IsEnabled);

            Assert.AreEqual(LocalizationManager.Instance["Session_CloseFailedMessage"],
                dialogs.LastMessage);
        }
        VerifyMenu(CreateFriends(), VerifySession, SessionStatus.ServiceUnavailable);
    }

    [TestMethod]
    public void MainMenu_CreateMatch_OpensConfiguration()
    {
        void VerifyNavigation(MainMenuPage page)
        {
            ClientRuntime.CurrentSession.StartAuthenticated(new AuthenticatedAccountSession(
                "navigation-test-session", AccountId, "Alice", "alice@example.test", "en-US",
                DateTime.MaxValue));
            try
            {
                Frame navigation = (Frame)Window.GetWindow(page).Content;
                Button create = (Button)page.FindName("createGameButton");
                using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());

                dialogs.Submit(create, () => navigation.Content is MatchCreationPage);

                Assert.IsInstanceOfType<MatchCreationPage>(navigation.Content);
            }
            finally
            {
                ClientRuntime.CurrentSession.Clear();
            }
        }
        VerifyMenu(CreateFriends(), VerifyNavigation);
    }

    [TestMethod]
    public void MainMenu_CreateMatchWithInvalidDuration_ShowsValidation()
    {
        void VerifyDuration(MainMenuPage page)
        {
            ClientRuntime.CurrentSession.StartAuthenticated(new AuthenticatedAccountSession(
                "duration-test-session", AccountId, "Alice", "alice@example.test", "en-US",
                DateTime.MaxValue));
            try
            {
                Frame navigation = (Frame)Window.GetWindow(page).Content;
                ((Button)page.FindName("createGameButton"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                MatchScreenTests.PumpUntil(() =>
                    navigation.Content is MatchCreationPage creation && creation.IsLoaded);
                MatchCreationPage creationPage = (MatchCreationPage)navigation.Content;
                ((TextBox)creationPage.FindName("turnTimeTextBox")).Text = "0";
                using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
                Button create = (Button)creationPage.FindName("createMatchButton");

                dialogs.Submit(create, () => creationPage.IsEnabled);

                string expectedMessage =
                    LocalizationManager.Instance["MatchCreation_InvalidTurnTimeMessage"];
                Assert.AreEqual(expectedMessage, dialogs.LastMessage);
            }
            finally
            {
                ClientRuntime.CurrentSession.Clear();
            }
        }
        VerifyMenu(CreateFriends(), VerifyDuration);
    }

    [TestMethod]
    public void MainMenu_Guest_HidesFriends()
    {
        void VerifyGuest()
        {
            MainMenuPage page = new MainMenuPage("GuestOne");

            Assert.AreEqual(Visibility.Collapsed,
                ((Border)page.FindName("friendsCardBorder")).Visibility);
        }
        WpfTestApplication.Current.VerifyScreen(VerifyGuest);
    }

    [TestMethod]
    public void MainMenu_RefreshTechnicalFault_ShowsFriendsStatus()
    {
        FriendshipStub friends = CreateFriends();
        void VerifyDiagnostic(MainMenuPage page)
        {
            friends.FriendsFailure = new FaultException<ServerProxy.ServiceFault>(
                new ServerProxy.ServiceFault());
            friends.RequestsStatus = FriendshipStatus.ServiceUnavailable;
            Button refresh = (Button)page.FindName("refreshFriendsButton");
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            string expectedMessage = LocalizationManager.Instance["Friends_LoadFailureMessage"];

            dialogs.Submit(refresh, () => refresh.IsEnabled);

            Assert.AreEqual(expectedMessage,
                ((TextBlock)page.FindName("friendsStatusTextBlock")).Text);
        }
        VerifyMenu(friends, VerifyDiagnostic);
    }

    [TestMethod]
    public void MainMenu_ConfirmedLanguageChange_UpdatesSectionText()
    {
        void VerifyLanguage(MainMenuPage page)
        {
            string previousCulture = LocalizationManager.Instance.CultureName;
            string targetCulture = previousCulture == "en-US" ? "es-MX" : "en-US";
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close())
            {
                RespondToChoice = ConfirmChoice
            };
            ComboBox language = (ComboBox)page.FindName("languageComboBox");
            try
            {
                dialogs.Perform(() => language.SelectedValue = targetCulture,
                    () => LocalizationManager.Instance.CultureName == targetCulture);

                string expectedTitle = LocalizationManager.Instance["MainMenu_FriendsTitle"];
                TextBlock title = (TextBlock)page.FindName("friendsTitleTextBlock");
                MatchScreenTests.PumpUntil(() => title.Text == expectedTitle);
                Assert.AreEqual(expectedTitle, title.Text);
            }
            finally
            {
                LocalizationManager.Instance.TrySetCulture(previousCulture);
            }
        }
        VerifyMenu(CreateFriends(), VerifyLanguage);
    }

    private static void ConfirmChoice(Window dialog)
    {
        ((Button)dialog.FindName("confirmButton"))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static Button FindFriendButton(MainMenuPage page, string resourceKey)
    {
        page.UpdateLayout();
        ItemsControl rows = (ItemsControl)page.FindName("friendsItemsControl");
        string caption = LocalizationManager.Instance[resourceKey];
        return FriendshipViewModelTests.SocialVisualChildren(rows).OfType<Button>()
            .Single(button => Equals(button.Content, caption));
    }

    [TestMethod]
    [DataRow("friendsTitleTextBlock", "es-MX")]
    [DataRow("friendsTitleTextBlock", "en-US")]
    [DataRow("topWinnersTitleTextBlock", "es-MX")]
    [DataRow("topWinnersTitleTextBlock", "en-US")]
    public void MainMenu_ProgressHeader_DoesNotClipLocalizedTitle(
        string controlName, string cultureName)
    {
        void VerifyTitle(MainMenuPage page)
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            try
            {
                localization.CultureName = cultureName;
                page.UpdateLayout();
                TextBlock title = (TextBlock)page.FindName(controlName);
                FormattedText text = new FormattedText(title.Text,
                    CultureInfo.GetCultureInfo(cultureName), title.FlowDirection,
                    new Typeface(title.FontFamily, title.FontStyle,
                        title.FontWeight, title.FontStretch), title.FontSize, Brushes.Black,
                    VisualTreeHelper.GetDpi(title).PixelsPerDip)
                {
                    MaxTextWidth = title.ActualWidth
                };

                Assert.IsGreaterThanOrEqualTo(text.Height,
                    title.ActualHeight + TextMeasurementTolerance);
            }
            finally
            {
                localization.CultureName = previousCulture;
            }
        }
        VerifyMenu(CreateFriends(), VerifyTitle);
    }

    private static FriendshipStub CreateFriends()
    {
        return new FriendshipStub
        {
            Friends = new[] { new FriendSummary(FriendAccountId, FriendName, false, true) }
        };
    }

    [TestMethod]
    [DataRow(true, "Friends_UpdatesUnavailableConnection")]
    [DataRow(false, "Friends_UpdatesUnavailable")]
    public void MainMenu_RequestRefreshFails_ShowsCauseInSinglePanelMessage(
        bool connectionFailed, string messageKey)
    {
        FriendshipStub friends = CreateFriends();
        friends.RequestsStatus = connectionFailed
            ? FriendshipStatus.ServiceUnavailable : FriendshipStatus.Success;
        if (!connectionFailed)
        {
            friends.RequestsDelay = Task.FromException<FriendshipStatus>(
                new FaultException<ServerProxy.ServiceFault>(new ServerProxy.ServiceFault()));
        }
        void VerifyFailure(MainMenuPage page)
        {
            Button refresh = (Button)page.FindName("refreshFriendsButton");
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());

            dialogs.Submit(refresh, () => friends.RequestReads > 0);

            Assert.AreEqual(LocalizationManager.Instance[messageKey],
                ((TextBlock)page.FindName("friendsStatusTextBlock")).Text);
        }
        VerifyMenu(friends, VerifyFailure);
    }

    private static void VerifyMenu(FriendshipStub friends, Action<MainMenuPage> verification,
        SessionStatus closeStatus = SessionStatus.Success, Exception? closeFailure = null,
        InstructionsService? instructionsService = null)
    {
        using LeaderboardHost host = new LeaderboardHost();
        ClientSession session = new ClientSession();
        session.StartAuthenticated(new AuthenticatedAccountSession("menu-test-session", AccountId,
            "Alice", "alice@example.test", "en-US", DateTime.MaxValue));
        SessionStub sessions = new SessionStub(Task.FromResult(SessionStatus.Success))
        {
            CloseStatus = closeStatus,
            CloseFailure = closeFailure
        };
        ClientErrorHandler errors = new ClientErrorHandler(
            NullLogger<ClientErrorHandler>.Instance, (title, message) => Assert.Fail(message));
        LeaderboardViewModel leaderboard = new LeaderboardViewModel(host.CreateClient(), errors);
        MainMenuPage? page = null;
        void VerifyLoadedMenu(FrameworkElement control, Window window)
        {
            MatchScreenTests.PumpUntil(() => page!.IsLoaded && leaderboard.IsLoaded);
            verification(page!);
        }
        FrameworkElement CreateMenuFrame()
        {
            page = new MainMenuPage(new FriendshipViewModel(friends, session), leaderboard,
                new SessionViewModel(sessions, session), instructionsService);
            return new Frame { Content = page };
        }
        WpfTestApplication.Current.VerifyLoadedControl(CreateMenuFrame, VerifyLoadedMenu);
    }
}
