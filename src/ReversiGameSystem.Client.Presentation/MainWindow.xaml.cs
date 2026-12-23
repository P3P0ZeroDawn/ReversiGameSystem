using System;
using System.Windows.Navigation;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem;

public partial class MainWindow : NavigationWindow
{
    public MainWindow()
    {
        InitializeComponent();
        ClientRuntime.SessionInvalidated += OnSessionInvalidated;
        ClientRuntime.NetworkLost += OnNetworkLost;
        Closed += OnClosed;
    }

    private void OnSessionInvalidated(bool isGuest)
    {
        Navigate(new LoginScreenPage());
        LocalizationManager localization = LocalizationManager.Instance;
        string messageKey = isGuest ? "RemoteMatch_GuestUnavailable" : "Session_InvalidatedMessage";
        DialogService.ShowMessage(this, localization["Session_InvalidatedTitle"],
            localization[messageKey]);
    }

    private void OnNetworkLost()
    {
        Dispatcher.BeginInvoke(new Action(ShowConnectionLostNotice));
    }

    private void ShowConnectionLostNotice()
    {
        if (!IsLoaded || Content is GamePage { IsShowingConclusion: true })
        {
            return;
        }

        LocalizationManager localization = LocalizationManager.Instance;
        DialogService.ShowMessage(
            this,
            localization["Client_ConnectionLostTitle"],
            localization["Client_ConnectionLostMessage"]);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        ClientRuntime.SessionInvalidated -= OnSessionInvalidated;
        ClientRuntime.NetworkLost -= OnNetworkLost;
    }

    private void OnNavigating(object sender, NavigatingCancelEventArgs e)
    {
        if (e.NavigationMode == NavigationMode.Back
            || e.NavigationMode == NavigationMode.Forward)
        {
            e.Cancel = true;
        }
    }
}
