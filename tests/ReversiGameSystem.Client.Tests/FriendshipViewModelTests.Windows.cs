using System;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Friendships;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class FriendshipViewModelTests
{
    [TestMethod]
    [DataRow((int)FriendshipStatus.Success, "FriendRequest_SentMessage")]
    [DataRow((int)FriendshipStatus.RequestAlreadyPending, "FriendRequest_AlreadyPendingMessage")]
    [DataRow((int)FriendshipStatus.ServiceUnavailable,
        "FriendRequest_ServerConnectionFailedMessage")]
    public void SearchWindow_SendRequest_ShowsSpecificOutcome(int statusCode, string messageKey)
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            Operation = Task.FromResult((FriendshipStatus)statusCode)
        };
        void VerifySend(AddFriendsWindow window)
        {
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            string expectedMessage = string.Format(LocalizationManager.Instance[messageKey], "Bob");

            dialogs.Submit(FindSendRequestButton(window), () => window.IsEnabled);

            Assert.AreEqual(expectedMessage, dialogs.LastMessage);
        }
        VerifySearchWindow(client, VerifySend);
    }

    [TestMethod]
    public void SearchWindow_SendTechnicalFault_RestoresWindow()
    {
        FaultException<ServerProxy.ServiceFault> failure =
            new FaultException<ServerProxy.ServiceFault>(new ServerProxy.ServiceFault());
        FriendshipClientStub client = new FriendshipClientStub
        {
            Operation = Task.FromException<FriendshipStatus>(failure)
        };
        void VerifyFailure(AddFriendsWindow window)
        {
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());

            dialogs.Submit(FindSendRequestButton(window), () => window.IsEnabled);

            Assert.IsTrue(window.IsEnabled);
        }
        VerifySearchWindow(client, VerifyFailure);
    }

    private static Button FindSendRequestButton(AddFriendsWindow window)
    {
        ItemsControl rows = (ItemsControl)window.FindName("resultsItemsControl");
        string caption = LocalizationManager.Instance["AddFriends_SendRequestButton"];
        return SocialVisualChildren(rows).OfType<Button>()
            .Single(button => Equals(button.Content, caption));
    }

    private static void VerifySearchWindow(FriendshipClientStub client,
        Action<AddFriendsWindow> verification)
    {
        void VerifySearch()
        {
            AddFriendsWindow window = new AddFriendsWindow(
                new FriendshipViewModel(client, CreateSession()));
            try
            {
                window.Show();
                ((TextBox)window.FindName("searchTextBox")).Text = "Bob";
                ItemsControl rows = (ItemsControl)window.FindName("resultsItemsControl");
                MatchScreenTests.PumpUntil(() => rows.Items.Count == 1);
                window.UpdateLayout();
                verification(window);
            }
            finally
            {
                window.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifySearch);
    }

    [TestMethod]
    [DataRow(false, "Friends_RequestsFailureMessage")]
    [DataRow(true, "Friends_RequestsFailureMessageConnection")]
    public void RequestsWindow_QueryFailure_DescribesKnownCause(
        bool connectionFailed, string messageKey)
    {
        void VerifyFailure()
        {
            FaultException<ServerProxy.ServiceFault> failure =
                new FaultException<ServerProxy.ServiceFault>(new ServerProxy.ServiceFault());
            FriendshipClientStub client = new FriendshipClientStub
            {
                RequestsStatus = connectionFailed
                    ? FriendshipStatus.ServiceUnavailable : FriendshipStatus.Success,
                RequestsDelay = connectionFailed
                    ? Task.FromResult(FriendshipStatus.ServiceUnavailable)
                    : Task.FromException<FriendshipStatus>(failure)
            };
            FriendRequestsWindow window = new FriendRequestsWindow(
                new FriendshipViewModel(client, CreateSession()));
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            string expectedMessage = LocalizationManager.Instance[messageKey];
            try
            {
                dialogs.Perform(window.Show, () => window.IsLoaded);

                Assert.AreEqual(expectedMessage, dialogs.LastMessage);
            }
            finally
            {
                window.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyFailure);
    }

    [TestMethod]
    public void RequestsWindow_ServiceUnavailable_DoesNotClaimEmptyList()
    {
        void VerifyUnavailable()
        {
            FriendshipClientStub client = new FriendshipClientStub
            {
                RequestsStatus = FriendshipStatus.ServiceUnavailable
            };
            FriendRequestsWindow window = new FriendRequestsWindow(
                new FriendshipViewModel(client, CreateSession()));
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            try
            {
                dialogs.Perform(window.Show, () => window.IsLoaded);

                Assert.AreEqual(Visibility.Collapsed,
                    ((TextBlock)window.FindName("emptyRequestsTextBlock")).Visibility);
            }
            finally
            {
                window.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyUnavailable);
    }

    [TestMethod]
    [DataRow((int)FriendshipStatus.RequestUnavailable,
        "FriendRequestResponse_AlreadyProcessedMessage")]
    [DataRow((int)FriendshipStatus.ServiceUnavailable,
        "FriendRequestAcceptance_ServerConnectionFailedMessage")]
    public void RequestsWindow_ResponseRejected_ShowsSpecificOutcome(int statusCode, string key)
    {
        void VerifyRejectedResponse()
        {
            FriendshipClientStub client = new FriendshipClientStub
            {
                PendingRequests = new[] { CreateRequest("incoming", OtherId, CallerId) },
                Operation = Task.FromResult((FriendshipStatus)statusCode)
            };
            FriendRequestsWindow window = new FriendRequestsWindow(
                new FriendshipViewModel(client, CreateSession()));
            try
            {
                window.Show();
                ItemsControl rows = (ItemsControl)window.FindName("requestsItemsControl");
                MatchScreenTests.PumpUntil(() => window.IsLoaded && rows.Items.Count == 1);
                window.UpdateLayout();
                string caption = LocalizationManager.Instance["FriendRequests_ReviewButton"];
                Button review = SocialVisualChildren(rows).OfType<Button>()
                    .Single(button => Equals(button.Content, caption));
                using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close())
                {
                    RespondToChoice = Accept
                };

                dialogs.Submit(review, () => window.IsEnabled);

                Assert.AreEqual(string.Format(LocalizationManager.Instance[key], "Sender"),
                    dialogs.LastMessage);
            }
            finally
            {
                window.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyRejectedResponse);

        void Accept(Window dialog)
        {
            ((Button)dialog.FindName("primaryButton"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
    }

    [TestMethod]
    [DataRow(true, "FriendRequestResponse_AcceptedMessage")]
    [DataRow(false, "FriendRequestResponse_RejectedMessage")]
    public void RequestsWindow_ConfirmedDecision_ShowsSpecificOutcome(
        bool accept, string messageKey)
    {
        void VerifyResponse()
        {
            FriendshipClientStub client = new FriendshipClientStub
            {
                PendingRequests = new[] { CreateRequest("incoming", OtherId, CallerId) }
            };
            FriendRequestsWindow window = new FriendRequestsWindow(
                new FriendshipViewModel(client, CreateSession()));
            try
            {
                window.Show();
                ItemsControl rows = (ItemsControl)window.FindName("requestsItemsControl");
                MatchScreenTests.PumpUntil(() => window.IsLoaded && rows.Items.Count == 1);
                window.UpdateLayout();
                string caption = LocalizationManager.Instance["FriendRequests_ReviewButton"];
                Button review = SocialVisualChildren(rows).OfType<Button>()
                    .Single(button => Equals(button.Content, caption));
                using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close())
                {
                    RespondToChoice = ChooseResponse
                };
                string expectedMessage = string.Format(LocalizationManager.Instance[messageKey],
                    "Sender");

                dialogs.Submit(review, () => window.IsEnabled);

                Assert.AreEqual(expectedMessage, dialogs.LastMessage);
            }
            finally
            {
                window.Close();
            }

            void ChooseResponse(Window dialog)
            {
                string buttonName = accept ? "primaryButton" : "alternateButton";
                ((Button)dialog.FindName(buttonName))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyResponse);
    }
}
