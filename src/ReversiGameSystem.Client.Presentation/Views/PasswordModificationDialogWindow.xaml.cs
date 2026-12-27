using System;
using System.ServiceModel;
using System.Windows;
using System.Windows.Input;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Accounts;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Views;

internal partial class PasswordModificationDialogWindow : Window
{
    private readonly DialogService _dialogService;
    private readonly AccountViewModel _viewModel;

    internal PasswordModificationDialogWindow(
        LocalizationManager localization,
        DialogService dialogService,
        AccountViewModel viewModel)
    {
        InitializeComponent();
        _dialogService = dialogService;
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        Closing += OnDialogClosing;

        Title = localization["PasswordModification_DialogTitle"];
        dialogTitleTextBlock.Text = Title;
        dialogMessageTextBlock.Text = localization["PasswordModification_DialogMessage"];
        currentPasswordLabel.Content = localization["PasswordModification_CurrentPasswordLabel"];
        newPasswordLabel.Content = localization["PasswordModification_NewPasswordLabel"];
        confirmationLabel.Content = localization["PasswordModification_ConfirmationLabel"];
        passwordHintTextBlock.Text = localization["PasswordModification_PasswordHint"];
        cancelButton.Content = localization["Common_CancelButton"];
        confirmButton.Content = localization["PasswordModification_ConfirmButton"];
        Loaded += OnDialogLoaded;
    }

    private void OnDialogLoaded(object sender, RoutedEventArgs e)
    {
        currentPasswordInput.FocusPassword();
    }

    private void OnTitleMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private async void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.IsSubmitting)
        {
            return;
        }
        IsEnabled = false;
        passwordProgressIndicator.Tag = true;
        try
        {
            AccountStatus status = await _viewModel.ChangePassword(
                currentPasswordInput.Password, newPasswordInput.Password,
                confirmationPasswordInput.Password);
            passwordProgressIndicator.Tag = false;
            if (!IsVisible)
            {
                return;
            }
            if (status == AccountStatus.Success)
            {
                DialogResult = true;
            }
            else
            {
                _dialogService.ShowAccountChangeFailure(this, status, "PasswordModification");
                currentPasswordInput.ClearPassword();
            }
        }
        catch (CommunicationException exception) when (RemoteCall.IsDeclaredFault(exception))
        {
            passwordProgressIndicator.Tag = false;
            ClientRuntime.Errors.RecordFailure(exception,
                nameof(AccountViewModel.ChangePassword), LogLevel.Error);
            if (IsVisible)
            {
                _dialogService.ShowError(this, "PasswordModification_PersistenceErrorTitle",
                    "PasswordModification_PersistenceErrorMessage");
            }
        }
        finally
        {
            passwordProgressIndicator.Tag = false;
            currentPasswordInput.ClearPassword();
            newPasswordInput.ClearPassword();
            confirmationPasswordInput.ClearPassword();
            IsEnabled = true;
        }
    }

    private void OnDialogClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        e.Cancel = _viewModel.IsSubmitting && !DialogService.IsSessionEnding(this);
        if (!e.Cancel)
        {
            currentPasswordInput.ClearPassword();
            newPasswordInput.ClearPassword();
            confirmationPasswordInput.ClearPassword();
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
