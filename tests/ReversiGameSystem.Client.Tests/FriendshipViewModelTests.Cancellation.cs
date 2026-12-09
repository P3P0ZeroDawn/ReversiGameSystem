using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Friendships;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class FriendshipViewModelTests
{
    private const double SocialPageWidth = 1280;
    private const double SocialPageHeight = 900;

    [TestMethod]
    public void RespondToFriendRequest_CancelledDialog_DoesNotCallServer()
    {
        CancelFriendRequest((calls, expectedItem, actualItem) => Assert.AreEqual(0, calls));
    }

    [TestMethod]
    public void RespondToFriendRequest_CancelledDialog_PreservesDisplayedRequest()
    {
        CancelFriendRequest((calls, expectedItem, actualItem) =>
            Assert.AreEqual(expectedItem.Request.RequestId, actualItem.Request.RequestId));
    }

    [TestMethod]
    public void RemoveFriend_CancelledDialog_DoesNotCallServer()
    {
        CancelFriendRemoval((calls, expectedItem, actualItem) => Assert.AreEqual(0, calls));
    }

    [TestMethod]
    public void RemoveFriend_CancelledDialog_PreservesDisplayedFriend()
    {
        CancelFriendRemoval((calls, expectedItem, actualItem) =>
            Assert.AreSame(expectedItem, actualItem));
    }

    private static void CancelFriendRequest(
        Action<int, FriendRequestItem, FriendRequestItem> verify)
    {
        void VerifyCancellation()
        {
            FriendshipClientStub client = new FriendshipClientStub
            {
                PendingRequests = new[] { CreateRequest("incoming", OtherId, CallerId) }
            };
            FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());
            viewModel.LoadPendingRequests().GetAwaiter().GetResult();
            FriendRequestItem expectedItem = viewModel.IncomingRequests.Single();
            FriendRequestsWindow requestsWindow = new FriendRequestsWindow(viewModel);
            FrameworkElement page = (FrameworkElement)requestsWindow.Content;
            ItemsControl items = (ItemsControl)requestsWindow.FindName("requestsItemsControl");
            Button review = RenderSocialButton(page, items, "FriendRequests_ReviewButton");
            page.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Cancel));

            review.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            FriendRequestItem actualItem = items.Items.Cast<FriendRequestItem>().Single();
            verify(client.ResponseCalls, expectedItem, actualItem);

            void Cancel()
            {
                ActionChoiceDialogWindow dialog = Application.Current.Windows
                    .OfType<ActionChoiceDialogWindow>().Single();
                ((Button)dialog.FindName("cancelButton"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyCancellation);
    }

    private static void CancelFriendRemoval(Action<int, FriendItem, FriendItem> verify)
    {
        void VerifyCancellation()
        {
            FriendshipClientStub client = new FriendshipClientStub
            {
                Friends = new[] { new FriendSummary(OtherId, "Bob", false, true) }
            };
            FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());
            viewModel.LoadFriends().GetAwaiter().GetResult();
            FriendItem expectedItem = viewModel.Friends.Single();
            MainMenuPage page = new MainMenuPage(viewModel);
            ItemsControl items = (ItemsControl)page.FindName("friendsItemsControl");
            Button remove = RenderSocialButton(page, items, "MainMenu_RemoveFriendButton");
            page.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Cancel));

            remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            FriendItem actualItem = items.Items.Cast<FriendItem>().Single();
            verify(client.RemovalCalls, expectedItem, actualItem);

            void Cancel()
            {
                ConfirmationDialogWindow dialog = Application.Current.Windows
                    .OfType<ConfirmationDialogWindow>().Single();
                ((Button)dialog.FindName("cancelButton"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyCancellation);
    }

    private static Button RenderSocialButton(
        FrameworkElement page, ItemsControl items, string contentKey)
    {
        Size size = new Size(SocialPageWidth, SocialPageHeight);
        page.Measure(size);
        page.Arrange(new Rect(size));
        page.UpdateLayout();
        if (page.IsLoaded)
        {
            throw new InvalidOperationException("Social cancellation requires an unloaded page.");
        }
        string content = LocalizationManager.Instance[contentKey];
        return SocialVisualChildren(items).OfType<Button>()
            .Single(button => Equals(button.Content, content));
    }

    internal static IEnumerable<DependencyObject> SocialVisualChildren(DependencyObject parent)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (DependencyObject descendant in SocialVisualChildren(child))
            {
                yield return descendant;
            }
        }
    }
}
