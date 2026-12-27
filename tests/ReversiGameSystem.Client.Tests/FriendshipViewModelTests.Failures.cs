using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Friendships;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class FriendshipViewModelTests
{
    [TestMethod]
    [DataRow("FriendRequest")]
    [DataRow("FriendRequestAcceptance")]
    [DataRow("FriendRequestRejection")]
    [DataRow("FriendRemoval")]
    public void FriendshipOperation_InvalidSession_DoesNotAddLocalAlert(string operationPrefix)
    {
        void VerifyAlert()
        {
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            DialogService service = new DialogService(LocalizationManager.Instance);

            dialogs.Perform(ShowFailure, () => true);

            Assert.AreEqual(0, dialogs.MessageCount);

            void ShowFailure()
            {
                service.ShowFriendshipChangeFailure(new Button(), FriendshipStatus.InvalidSession,
                    operationPrefix, "Bob");
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyAlert);
    }

    [TestMethod]
    [DataRow("es-MX")]
    [DataRow("en-US")]
    public void SearchWindow_InvalidReply_ShowsSendFailureWithoutReference(string cultureName)
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            Operation = Task.FromException<FriendshipStatus>(
                new InvalidDataException("Invalid remote reply."))
        };
        void VerifyMessage(AddFriendsWindow window)
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            try
            {
                localization.CultureName = cultureName;

                dialogs.Submit(FindSendRequestButton(window), () => window.IsEnabled);

                Assert.AreEqual(localization["FriendRequest_PersistenceErrorMessage"],
                    dialogs.LastMessage);
            }
            finally
            {
                localization.CultureName = previousCulture;
            }
        }
        VerifySearchWindow(client, VerifyMessage);
    }

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(false, false)]
    [DataRow(true, true)]
    [DataRow(false, true)]
    public void RequestsWindow_ConfirmedDecisionThenQueryFailure_KeepsDecisionSuccess(
        bool accept, bool malformedReply)
    {
        void VerifyMessages()
        {
            FriendshipClientStub client = new FriendshipClientStub
            {
                PendingRequests = new[] { CreateRequest("incoming", OtherId, CallerId) }
            };
            client.BeforeResponse = FailNextQuery;
            FriendRequestsWindow window = new FriendRequestsWindow(
                new FriendshipViewModel(client, CreateSession()));
            List<string> alerts = new List<string>();
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close())
            {
                RespondToChoice = ChooseResponse,
                ObserveMessage = CaptureMessage
            };
            try
            {
                using (ModalDialogDriver loading = new ModalDialogDriver(input => input.Close()))
                {
                    loading.Perform(window.Show, () => window.IsLoaded);
                }
                window.UpdateLayout();
                ItemsControl rows = (ItemsControl)window.FindName("requestsItemsControl");
                string caption = LocalizationManager.Instance["FriendRequests_ReviewButton"];
                Button review = SocialVisualChildren(rows).OfType<Button>()
                    .Single(button => Equals(button.Content, caption));
                string successKey = accept ? "FriendRequestResponse_AcceptedMessage"
                    : "FriendRequestResponse_RejectedMessage";
                string failureKey = malformedReply ? "Friends_RequestsFailureMessage"
                    : "Friends_RequestsFailureMessageConnection";
                string[] expected =
                {
                    string.Format(LocalizationManager.Instance[successKey], "Sender"),
                    LocalizationManager.Instance[failureKey]
                };

                dialogs.Submit(review, () => alerts.Count == expected.Length);

                Assert.AreSequenceEqual(expected, alerts);
            }
            finally
            {
                window.Close();
            }

            void FailNextQuery()
            {
                if (malformedReply)
                {
                    client.RequestsDelay = Task.FromException<FriendshipStatus>(
                        new InvalidDataException("Invalid pending request response."));
                }
                else
                {
                    client.RequestsStatus = FriendshipStatus.ServiceUnavailable;
                }
            }

            void ChooseResponse(Window dialog)
            {
                string buttonName = accept ? "primaryButton" : "alternateButton";
                ((Button)dialog.FindName(buttonName))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }

            void CaptureMessage(MessageDialogWindow dialog)
            {
                alerts.Add(((TextBlock)dialog.FindName("dialogMessageTextBlock")).Text);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyMessages);
    }
}
