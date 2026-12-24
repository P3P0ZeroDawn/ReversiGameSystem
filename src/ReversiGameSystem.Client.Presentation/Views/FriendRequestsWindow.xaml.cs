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
    private bool _queryFailureShown;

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
        await LoadRequests(showAlert: true);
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

    private async Task LoadRequests(bool showAlert = false)
    {
        _dialogService.ShowQueryLoading(requestsLoadingIndicator,
            _viewModel.IncomingRequests.Length > 0);
        emptyRequestsTextBlock.Visibility = Visibility.Collapsed;
        try
        {
            FriendshipStatus status = await _viewModel.LoadPendingRequests();
            requestsLoadingIndicator.Tag = _viewModel.IsLoadingRequests || _viewModel.IsSubmitting;
            RenderRequestQueryResult(status, showAlert);
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            if (IsLoaded && _viewModel.IsCurrentSession())
            {
                ShowRequestQueryFailure(showAlert, false);
            }
            ClientRuntime.Errors.RecordFailure(
                exception, nameof(FriendshipViewModel.LoadPendingRequests), LogLevel.Error);
        }
        finally
        {
            requestsLoadingIndicator.Tag = _viewModel.IsLoadingRequests || _viewModel.IsSubmitting;
        }
    }

    private void RenderRequestQueryResult(FriendshipStatus status, bool showAlert)
    {
        if (!IsLoaded || !_viewModel.IsCurrentSession()
            || status is FriendshipStatus.SubmissionInProgress
                or FriendshipStatus.InvalidSession or FriendshipStatus.MissingSessionToken)
        {
            return;
        }
        if (status == FriendshipStatus.Success)
        {
            _queryFailureShown = false;
            emptyRequestsTextBlock.Visibility = _viewModel.IncomingRequests.Length == 0
                ? Visibility.Visible : Visibility.Collapsed;
        }
        else if (status == FriendshipStatus.ServiceUnavailable)
        {
            ShowRequestQueryFailure(showAlert, true);
        }
        else if (showAlert)
        {
            _dialogService.ShowFriendshipFailure(this, status);
        }
        else
        {
            ShowRequestQueryFailure(false, false);
        }
    }

    private void ShowRequestQueryFailure(bool showAlert, bool connectionFailed)
    {
        requestsLoadingIndicator.Tag = _viewModel.IsSubmitting;
        if (_queryFailureShown && !showAlert)
        {
            return;
        }
        _queryFailureShown = true;
        string messageKey = connectionFailed
            ? "Friends_RequestsFailureMessageConnection" : "Friends_RequestsFailureMessage";
        _dialogService.ShowError(this, "FriendRequests_LoadFailureTitle", messageKey);
    }

    private void ShowRequestResponse(FriendRequestItem item,
        bool accepted, FriendshipStatus status)
    {
        if (status == FriendshipStatus.Success)
        {
            string prefix = accepted ? "FriendRequestResponse_Accepted"
                : "FriendRequestResponse_Rejected";
            _dialogService.ShowInformation(this, prefix + "Title", prefix + "Message",
                item.Request.Sender.Username);
        }
        else if (status != FriendshipStatus.SubmissionInProgress)
        {
            _dialogService.ShowFriendshipFailure(this, status);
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
        requestsLoadingIndicator.SetBinding(ContentControl.ContentProperty,
            new Binding("[Common_Saving]") { Source = LocalizationManager.Instance });
        requestsLoadingIndicator.Tag = true;
        try
        {
            FriendshipStatus status = await _viewModel.RespondToFriendRequest(item.Request, accept);
            requestsLoadingIndicator.Tag = _viewModel.IsLoadingRequests;
            if (!IsLoaded)
            {
                return;
            }
            ShowRequestResponse(item, accept, status);
            if (status is FriendshipStatus.Success or FriendshipStatus.RequestUnavailable)
            {
                await LoadRequests();
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            requestsLoadingIndicator.Tag = _viewModel.IsLoadingRequests;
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
            requestsLoadingIndicator.Tag = _viewModel.IsLoadingRequests;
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
