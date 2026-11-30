using System.Windows.Navigation;

namespace ReversiGameSystem;

public partial class MainWindow : NavigationWindow
{
    public MainWindow()
    {
        InitializeComponent();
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
