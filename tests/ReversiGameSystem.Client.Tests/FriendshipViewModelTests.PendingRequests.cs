using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Friendships;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class FriendshipViewModelTests
{
    [TestMethod]
    public void Constructor_ConfirmedRequests_RestoresIncomingRequests()
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            PendingRequests = new[] { CreateRequest("incoming", OtherId, CallerId) }
        };
        int expectedCount = 1;

        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());

        Assert.AreEqual(expectedCount, viewModel.IncomingRequests.Length);
    }

    [TestMethod]
    public async Task LoadPendingRequests_Unavailable_PreservesConfirmedRequests()
    {
        FriendshipClientStub client = new FriendshipClientStub
        {
            PendingRequests = new[] { CreateRequest("incoming", OtherId, CallerId) }
        };
        FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());
        await viewModel.LoadPendingRequests();
        FriendRequestItem[] expectedRequests = viewModel.IncomingRequests;
        client.PendingRequests = Array.Empty<PendingFriendRequest>();
        client.RequestsStatus = FriendshipStatus.ServiceUnavailable;

        await viewModel.LoadPendingRequests();

        Assert.AreSame(expectedRequests, viewModel.IncomingRequests);
    }

    [TestMethod]
    public void PendingRequestsIndicator_ConfirmedRequests_ShowsCount()
    {
        void VerifyCount()
        {
            FriendshipClientStub client = new FriendshipClientStub
            {
                PendingRequests = new[] { CreateRequest("incoming", OtherId, CallerId) }
            };
            MainMenuPage page = new MainMenuPage(
                new FriendshipViewModel(client, CreateSession()));
            TextBlock count = (TextBlock)page.FindName("pendingRequestsCountTextBlock");

            page.Measure(new Size(SocialPageWidth, SocialPageHeight));
            page.Arrange(new Rect(0, 0, SocialPageWidth, SocialPageHeight));
            page.UpdateLayout();

            Assert.AreEqual("1", count.Text);
        }
        WpfTestApplication.Current.VerifyScreen(VerifyCount);
    }

    [TestMethod]
    public void PendingRequestsIndicator_ConfirmedEmptyResponse_HidesBadge()
    {
        void VerifyEmptyResponse()
        {
            FriendshipClientStub client = new FriendshipClientStub
            {
                PendingRequests = new[] { CreateRequest("incoming", OtherId, CallerId) }
            };
            FriendshipViewModel viewModel = new FriendshipViewModel(client, CreateSession());
            MainMenuPage page = new MainMenuPage(viewModel);
            Border badge = (Border)page.FindName("pendingRequestsBorder");
            client.PendingRequests = Array.Empty<PendingFriendRequest>();

            viewModel.LoadPendingRequests().GetAwaiter().GetResult();
            page.Measure(new Size(SocialPageWidth, SocialPageHeight));
            page.Arrange(new Rect(0, 0, SocialPageWidth, SocialPageHeight));
            page.UpdateLayout();

            Assert.AreEqual(Visibility.Collapsed, badge.Visibility);
        }
        WpfTestApplication.Current.VerifyScreen(VerifyEmptyResponse);
    }
}
