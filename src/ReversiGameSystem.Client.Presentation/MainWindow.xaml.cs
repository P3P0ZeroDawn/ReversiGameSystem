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
        Closed += OnClosed;
    }

    private void OnSessionInvalidated()
    {
        Navigate(new LoginScreenPage());
        LocalizationManager localization = LocalizationManager.Instance;
        DialogService.ShowMessage(this, localization["Session_InvalidatedTitle"],
            localization["Session_InvalidatedMessage"]);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        ClientRuntime.SessionInvalidated -= OnSessionInvalidated;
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
