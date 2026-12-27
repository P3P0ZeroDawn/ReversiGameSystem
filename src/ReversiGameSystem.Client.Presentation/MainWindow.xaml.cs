using System;
using System.Linq;
using System.Windows;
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

    internal bool IsEndingSession { get; private set; }

    private void OnSessionInvalidated(bool isGuest)
    {
        IsEndingSession = true;
        try
        {
            CloseSessionDialogs(this);
            Navigate(new LoginScreenPage());
            LocalizationManager localization = LocalizationManager.Instance;
            string messageKey = isGuest
                ? "RemoteMatch_GuestUnavailable" : "Session_InvalidatedMessage";
            DialogService.ShowMessage(this, localization["Session_InvalidatedTitle"],
                localization[messageKey]);
        }
        finally
        {
            IsEndingSession = false;
        }
    }

    private static void CloseSessionDialogs(Window owner)
    {
        foreach (Window dialog in owner.OwnedWindows.Cast<Window>().ToArray())
        {
            CloseSessionDialogs(dialog);
            dialog.Close();
        }
    }

    private void OnNetworkLost()
    {
        Dispatcher.BeginInvoke(new Action(ShowConnectionLostNotice));
    }

    private void ShowConnectionLostNotice()
    {
        if (!IsLoaded || ClientRuntime.CurrentSession.SessionToken == null
            || Content is WaitingForOpponentPage or GamePage { IsShowingConclusion: true })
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
