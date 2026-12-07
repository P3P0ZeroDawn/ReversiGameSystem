using System;
using System.Windows;
using System.Windows.Input;
using ReversiGameSystem.Localization;

namespace ReversiGameSystem.Views;

internal partial class MessageDialogWindow : Window
{
    private const double WorkAreaMargin = 32;

    internal MessageDialogWindow(string title, string message)
    {
        InitializeComponent();

        Title = title;
        dialogTitleTextBlock.Text = title;
        dialogMessageTextBlock.Text = message;
        closeButton.Content = LocalizationManager.Instance["Common_CloseButton"];
        MaxWidth = Math.Max(WorkAreaMargin, SystemParameters.WorkArea.Width - WorkAreaMargin);
        MaxHeight = Math.Max(WorkAreaMargin, SystemParameters.WorkArea.Height - WorkAreaMargin);
        Width = Math.Min(Width, MaxWidth);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        closeButton.Focus();
    }

    private void OnTitleMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
