using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ReversiGameSystem.Views;
using ReversiGameSystem.Views.Controls;

namespace ReversiGameSystem.Client.Tests;

internal sealed class ModalDialogDriver : IDisposable
{
    private const int InspectionIntervalMilliseconds = 10;
    private static readonly TimeSpan InteractionTimeout = TimeSpan.FromSeconds(8);
    private readonly Action<TextInputDialogWindow> _respondToCode;
    private readonly HashSet<Window> _visitedDialogs = new HashSet<Window>();
    private readonly DispatcherTimer _timer;
    private readonly DispatcherFrame _frame = new DispatcherFrame();
    private readonly Stopwatch _duration = new Stopwatch();
    private Func<bool> _completed = null!;
    private bool _timedOut;

    internal ModalDialogDriver(Action<TextInputDialogWindow> respondToCode)
    {
        _respondToCode = respondToCode ?? throw new ArgumentNullException(nameof(respondToCode));
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(InspectionIntervalMilliseconds)
        };
        _timer.Tick += InspectDialogs;
    }

    internal Action<MessageDialogWindow>? RespondToProgress { get; set; }

    internal Action<MessageDialogWindow>? ObserveMessage { get; set; }

    internal Action<Window> RespondToChoice { get; set; } = dialog => dialog.Close();

    internal string LastMessage { get; private set; } = string.Empty;
    internal int MessageCount { get; private set; }

    internal void Submit(Button button, Func<bool> completed)
    {
        Perform(() => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)), completed);
    }

    internal void Perform(Action operation, Func<bool> completed)
    {
        _completed = completed;
        _duration.Start();
        _timer.Start();
        try
        {
            operation();
            if (!_completed() && !_timedOut)
            {
                Dispatcher.PushFrame(_frame);
            }
        }
        finally
        {
            _timer.Stop();
        }
        if (_timedOut)
        {
            throw new TimeoutException("The authentication screen did not finish its operation.");
        }
    }

    internal static void ConfirmVerificationCode(TextInputDialogWindow dialog)
    {
        const string VerificationCode = "123456";
        ((CodeInput)dialog.FindName("codeInput")).ReplaceCode(VerificationCode);
        ((Button)dialog.FindName("confirmButton"))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private void InspectDialogs(object? sender, EventArgs arguments)
    {
        if (_duration.Elapsed >= InteractionTimeout)
        {
            _timedOut = true;
            _frame.Continue = false;
            CloseAuthenticationDialogs();
            return;
        }
        foreach (TextInputDialogWindow dialog in Application.Current.Windows
            .OfType<TextInputDialogWindow>().Where(window => window.IsVisible).ToArray())
        {
            if (_visitedDialogs.Add(dialog))
            {
                _respondToCode(dialog);
            }
        }
        RespondToChoices();
        foreach (MessageDialogWindow dialog in Application.Current.Windows
            .OfType<MessageDialogWindow>().Where(window => window.IsVisible).ToArray())
        {
            if (dialog.IsRequestPending)
            {
                if (_visitedDialogs.Add(dialog))
                {
                    RespondToProgress?.Invoke(dialog);
                }
                continue;
            }
            ObserveMessage?.Invoke(dialog);
            LastMessage = ((TextBlock)dialog.FindName("dialogMessageTextBlock")).Text;
            MessageCount++;
            dialog.Close();
        }
        if (_completed())
        {
            _frame.Continue = false;
        }
    }

    private void RespondToChoices()
    {
        foreach (Window dialog in Application.Current.Windows.Cast<Window>()
            .Where(window => window.IsVisible
                && (window is ActionChoiceDialogWindow or ConfirmationDialogWindow
                    or MatchSettingsDialogWindow or NewPasswordDialogWindow
                    or PasswordModificationDialogWindow or CurrentPasswordDialogWindow)).ToArray())
        {
            if (_visitedDialogs.Add(dialog))
            {
                RespondToChoice(dialog);
            }
        }
    }

    private static void CloseAuthenticationDialogs()
    {
        foreach (Window dialog in Application.Current.Windows.Cast<Window>()
            .Where(window => window.IsVisible
                && (window is TextInputDialogWindow or MessageDialogWindow
                    or ActionChoiceDialogWindow or ConfirmationDialogWindow
                    or MatchSettingsDialogWindow or NewPasswordDialogWindow
                    or PasswordModificationDialogWindow or CurrentPasswordDialogWindow)).ToArray())
        {
            dialog.Close();
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= InspectDialogs;
    }
}
