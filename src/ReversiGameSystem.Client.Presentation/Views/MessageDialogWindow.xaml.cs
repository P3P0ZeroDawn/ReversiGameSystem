using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;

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
        Closing += OnClosing;
    }

    internal bool IsRequestPending { get; private set; }

    internal async Task<T> ShowDuringRequest<T>(Task<T> request)
    {
        if (request.IsCompleted)
        {
            Close();
            return await request;
        }
        IsRequestPending = true;
        closeButton.IsEnabled = false;
        closeButton.Visibility = Visibility.Collapsed;
        messageScrollViewer.Visibility = Visibility.Collapsed;
        requestProgressIndicator.ClearValue(VisibilityProperty);
        requestProgressIndicator.Tag = true;
        Task completion = CloseAfterResponse();
        ShowDialog();
        await completion;
        return await request;

        async Task CloseAfterResponse()
        {
            await Task.Yield();
            try
            {
                await request;
            }
            finally
            {
                IsRequestPending = false;
                requestProgressIndicator.Tag = false;
                if (IsVisible)
                {
                    Close();
                }
            }
        }
    }

    private void OnClosing(object? sender, CancelEventArgs arguments)
    {
        arguments.Cancel = IsRequestPending && !DialogService.IsSessionEnding(this);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!IsRequestPending)
        {
            closeButton.Focus();
        }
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
