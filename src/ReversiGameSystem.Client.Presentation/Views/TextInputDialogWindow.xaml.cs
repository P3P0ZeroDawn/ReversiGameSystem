using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Views;

internal partial class TextInputDialogWindow : Window
{
    private bool _requestPending;
    private readonly bool _requireText;
    private readonly bool _usesCodeInput;
    private readonly TextInputDialogOptions _options;
    private readonly TaskCompletionSource<bool> _codeRequestReady =
        new TaskCompletionSource<bool>();

    internal TextInputDialogWindow(TextInputDialogOptions options, LocalizationManager localization)
    {
        InitializeComponent();

        _options = options;

        _requireText = options.RequireText;
        _usesCodeInput = options.CodeKind.HasValue;

        Title = localization[options.TitleKey];
        dialogTitleTextBlock.Text = Title;
        dialogMessageTextBlock.Text = string.Format(
            localization[options.MessageKey], options.MessageArguments);
        inputLabel.Content = localization[options.LabelKey];
        cancelButton.Content = localization[options.CancelButtonKey];
        confirmButton.Content = localization[options.ConfirmButtonKey];
        inputTextBox.MaxLength = options.MaximumLength;
        inputTextBox.TextChanged += OnInputTextChanged;
        codeInput.CodeChanged += OnInputTextChanged;
        if (options.CodeKind.HasValue)
        {
            codeInput.Kind = options.CodeKind.Value;
            codeInput.Visibility = Visibility.Visible;
            inputTextBox.Visibility = Visibility.Collapsed;
            codeInput.ReplaceCode(options.InitialText);
            inputLabel.Target = codeInput;
            AutomationProperties.SetName(codeInput, localization[options.LabelKey]);
        }
        else
        {
            inputTextBox.Text = options.InitialText;
            AutomationProperties.SetName(inputTextBox, localization[options.LabelKey]);
        }
        UpdateConfirmButtonState();

        Loaded += OnDialogLoaded;
        Closed += OnEmailDialogClosed;
    }

    internal string EnteredText { get; private set; } = string.Empty;

    private string InputText
    {
        get
        {
            return _usesCodeInput ? codeInput.Code : inputTextBox.Text;
        }
    }

    internal async Task<bool?> ShowDuringRequest<TStatus>(
        Task<TStatus> request, TStatus acceptedStatus)
    {
        if (request.Status == TaskStatus.RanToCompletion)
        {
            TStatus status = await request;
            bool accepted = EqualityComparer<TStatus>.Default.Equals(status, acceptedStatus);
            return accepted ? ShowDialog() : false;
        }
        _requestPending = true;
        requestProgressIndicator.Tag = true;
        UpdateConfirmButtonState();
        dialogMessageTextBlock.Visibility = Visibility.Collapsed;
        Task preparation = PrepareConfirmation();
        bool? confirmed = ShowDialog();
        await preparation;
        return confirmed;

        async Task PrepareConfirmation()
        {
            await Task.Yield();
            bool accepted = false;
            try
            {
                TStatus status = await request;
                accepted = EqualityComparer<TStatus>.Default.Equals(status, acceptedStatus);
                if (accepted && IsVisible)
                {
                    _requestPending = false;
                    dialogMessageTextBlock.Visibility = Visibility.Visible;
                    UpdateConfirmButtonState();
                }
            }
            finally
            {
                _codeRequestReady.TrySetResult(accepted);
                requestProgressIndicator.Tag = false;
                if (!accepted && IsVisible)
                {
                    DialogResult = false;
                }
            }
        }
    }

    private async void OnDialogLoaded(object sender, RoutedEventArgs e)
    {
        if (_usesCodeInput)
        {
            codeInput.FocusCode();
        }
        else
        {
            inputTextBox.Focus();
            inputTextBox.SelectAll();
        }
        if (!_requestPending || await _codeRequestReady.Task)
        {
            await TrackEmailDelivery();
        }
    }

    private void OnTitleMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void OnInputTextChanged(object sender, RoutedEventArgs args)
    {
        UpdateConfirmButtonState();
    }

    private void UpdateConfirmButtonState()
    {
        bool hasRequiredText = !_requireText || !string.IsNullOrWhiteSpace(InputText);
        bool hasCompleteCode = !_usesCodeInput || codeInput.IsComplete;
        confirmButton.IsEnabled = !_requestPending && hasRequiredText && hasCompleteCode;
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        if (!confirmButton.IsEnabled)
        {
            return;
        }

        EnteredText = InputText;
        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
