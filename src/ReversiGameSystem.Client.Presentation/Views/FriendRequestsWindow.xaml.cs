using System;
using System.ComponentModel;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Features.Friendships;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Views;

internal partial class FriendRequestsWindow : Window
{
    private readonly DialogService _dialogService = new DialogService(LocalizationManager.Instance);
    private readonly FriendshipViewModel _viewModel;
    private bool _subscribed;

    internal FriendRequestsWindow() : this(new FriendshipViewModel(
        ClientRuntime.FriendshipService, ClientRuntime.CurrentSession))
    {
    }

    internal FriendRequestsWindow(FriendshipViewModel viewModel)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        requestsItemsControl.SetBinding(ItemsControl.ItemsSourceProperty,
            new Binding(nameof(FriendshipViewModel.IncomingRequests)) { Source = _viewModel });
        Loaded += OnLoaded;
        Closed += OnClosed;
        Closing += OnClosing;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        _viewModel.IsActive = true;
        if (!_subscribed)
        {
            ClientRuntime.FriendshipService.RequestsChanged += OnRequestsChanged;
            _subscribed = true;
        }
        await LoadRequests();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _viewModel.IsActive = false;
        ClientRuntime.FriendshipService.RequestsChanged -= OnRequestsChanged;
        _subscribed = false;
    }

    private void OnRequestsChanged()
    {
        Dispatcher.BeginInvoke(new Action(OnRequestsInvalidated));
    }

    private async void OnRequestsInvalidated()
    {
        if (IsLoaded && _subscribed)
        {
            await LoadRequests();
        }
    }

    private async Task LoadRequests()
    {
        emptyRequestsTextBlock.Visibility = Visibility.Collapsed;
        try
        {
            FriendshipStatus status = await _viewModel.LoadPendingRequests();
            if (!IsLoaded)
            {
                return;
            }
            if (status == FriendshipStatus.Success)
            {
                emptyRequestsTextBlock.Visibility = _viewModel.IncomingRequests.Length == 0
                    ? Visibility.Visible : Visibility.Collapsed;
            }
            else if (status != FriendshipStatus.SubmissionInProgress)
            {
                _dialogService.ShowFriendshipFailure(this, status);
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            if (IsLoaded && _viewModel.IsCurrentSession())
            {
                ClientRuntime.Errors.ReportOperationFailure(exception,
                    nameof(FriendshipViewModel.LoadPendingRequests),
                    "Friends_RequestsFailureMessage");
            }
            else
            {
                ClientRuntime.Errors.RecordFailure(
                    exception, nameof(FriendshipViewModel.LoadPendingRequests), LogLevel.Error);
            }
        }
    }

    private async void OnReviewRequestClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not FriendRequestItem item
            || _viewModel.IsSubmitting)
        {
            return;
        }
        ActionChoiceDialogOptions options = new ActionChoiceDialogOptions(
            "FriendRequestResponse_Title", "FriendRequestResponse_Message",
            "FriendRequestResponse_AcceptButton", "FriendRequestResponse_RejectButton",
            "Common_CancelButton")
        {
            MessageArguments = new object[] { item.Request.Sender.Username, item.ReceivedAtText }
        };
        ActionChoiceDialogResult choice = _dialogService.Choose(this, options);
        if (choice == ActionChoiceDialogResult.Cancel)
        {
            return;
        }
        bool accept = choice == ActionChoiceDialogResult.Primary;
        IsEnabled = false;
        try
        {
            FriendshipStatus status = await _viewModel.RespondToFriendRequest(item.Request, accept);
            if (!IsLoaded)
            {
                return;
            }
            if (status == FriendshipStatus.Success)
            {
                string prefix = accept ? "FriendRequestResponse_Accepted"
                    : "FriendRequestResponse_Rejected";
                _dialogService.ShowInformation(this, prefix + "Title", prefix + "Message",
                    item.Request.Sender.Username);
            }
            else if (status != FriendshipStatus.SubmissionInProgress)
            {
                _dialogService.ShowFriendshipFailure(this, status);
            }
            if (status is FriendshipStatus.Success or FriendshipStatus.RequestUnavailable)
            {
                await LoadRequests();
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            if (IsLoaded)
            {
                ClientRuntime.Errors.ReportOperationFailure(
                    exception, nameof(FriendRequestsWindow));
            }
            else
            {
                ClientRuntime.Errors.RecordFailure(
                    exception, nameof(FriendRequestsWindow), LogLevel.Error);
            }
        }
        finally
        {
            IsEnabled = true;
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        e.Cancel = _viewModel.IsSubmitting;
    }

    private void OnTitleMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }
}
