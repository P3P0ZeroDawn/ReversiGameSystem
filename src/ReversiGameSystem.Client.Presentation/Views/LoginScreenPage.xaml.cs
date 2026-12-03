using System;
using Microsoft.Extensions.Logging;
using System.Threading.Tasks;
using System.ServiceModel;
using ReversiGameSystem.Features.Accounts;
using System.Windows;
using System.Windows.Controls;
using ReversiGameSystem.Features.Preferences;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Features.Authentication;
using ReversiGameSystem.Services;
using ReversiGameSystem.Validation;

namespace ReversiGameSystem.Views;

public partial class LoginScreenPage : Page
{
    private readonly DialogService _dialogService = new DialogService(LocalizationManager.Instance);
    private readonly SessionViewModel _viewModel;
    private readonly AccountViewModel _accountViewModel = new AccountViewModel(
        ClientRuntime.AccountService, ClientRuntime.CurrentSession);

    public LoginScreenPage() : this(new SessionViewModel(
        ClientRuntime.SessionService, ClientRuntime.CurrentSession))
    {
    }

    internal LoginScreenPage(SessionViewModel viewModel)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        Loaded += OnSessionPageLoaded;
        Unloaded += OnSessionPageUnloaded;
    }

    internal LoginScreenPage(string initialLogin) : this()
    {
        loginTextBox.Text = initialLogin;
    }

    private void OnSessionPageLoaded(object sender, RoutedEventArgs args)
    {
        _viewModel.StartSessionOperations();
        ClientRuntime.WarmUpSessionChannel();
    }

    private void OnSessionPageUnloaded(object sender, RoutedEventArgs args)
    {
        _viewModel.StopSessionOperations();
        _accountViewModel.ClearPasswordRecovery();
    }

    private void OnCreateAccountClick(object sender, RoutedEventArgs e)
    {
        NavigationService?.Navigate(new AccountCreationPage());
    }

    private async void OnLoginClick(object sender, RoutedEventArgs e)
    {
        string login = loginTextBox.Text.Trim();
        SetSessionActionsEnabled(false);
        try
        {
            Task<SessionStatus> request = _viewModel.RequestLoginCode(login, passwordBox.Password);
            await ConfirmLogin(login, request);
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            if (IsLoaded)
            {
                ClientRuntime.Errors.ReportOperationFailure(exception, nameof(LoginScreenPage));
            }
            else
            {
                ClientRuntime.Errors.RecordFailure(
                    exception, nameof(LoginScreenPage), LogLevel.Error);
            }
        }
        finally
        {
            SetSessionActionsEnabled(true);
        }
    }

    private async Task ConfirmLogin(string login, Task<SessionStatus> request)
    {
        TextInputDialogOptions options = new TextInputDialogOptions(
            "LoginScreen_VerificationCodeDialogTitle",
            "LoginScreen_VerificationCodeDialogMessage",
            "LoginScreen_VerificationCodeDialogLabel")
        {
            RequireText = true,
            ExactDigitCount = VerificationCodePolicy.Length
        };
        while (IsLoaded)
        {
            TextInputDialogWindow dialog = new TextInputDialogWindow(
                options, LocalizationManager.Instance)
            {
                Owner = Window.GetWindow(this)
            };
            bool? confirmed = await dialog.ShowDuringRequest(request, SessionStatus.Success);
            SessionStatus requested = await request;
            if (!IsLoaded)
            {
                return;
            }
            if (requested == SessionStatus.MissingCredentials)
            {
                _dialogService.ShowWarning(this, "LoginScreen_MissingCredentialsTitle",
                    "LoginScreen_MissingCredentialsMessage");
                return;
            }
            if (requested != SessionStatus.Success)
            {
                ShowSessionRejection(requested);
                return;
            }
            passwordBox.Clear();
            if (confirmed != true)
            {
                return;
            }
            string code = dialog.EnteredText;
            SessionStatus status = await _viewModel.CompleteLogin(login, code);
            if (!IsLoaded)
            {
                return;
            }
            if (status == SessionStatus.Success)
            {
                await OpenAuthenticatedMenu();
                return;
            }

            if (status == SessionStatus.InvalidVerificationCode)
            {
                ShowLoginError("LoginScreen_InvalidCodeTitle", "LoginScreen_InvalidCodeMessage");
                continue;
            }

            ShowSessionRejection(status);
            return;
        }
    }

    private async Task OpenAuthenticatedMenu()
    {
        string? sessionToken = ClientRuntime.CurrentSession.SessionToken;
        SettingsViewModel preferences = new SettingsViewModel(
            ClientRuntime.PreferencesService, ClientRuntime.CurrentSession);
        PreferencesStatus status = await preferences.LoadPreferences();
        if (!IsLoaded || ClientRuntime.CurrentSession.SessionToken != sessionToken)
        {
            return;
        }
        if (status != PreferencesStatus.Success)
        {
            ShowLoginError("Settings_PersistenceErrorTitle", "Settings_PersistenceErrorMessage");
        }
        NavigationService?.Navigate(new MainMenuPage());
    }

    private void ShowLoginError(string titleKey, string messageKey)
    {
        _dialogService.ShowError(this, titleKey, messageKey);
    }

    private async void OnContinueAsGuestClick(object sender, RoutedEventArgs e)
    {
        TextInputDialogOptions options = new TextInputDialogOptions(
            "LoginScreen_GuestDialogTitle", "LoginScreen_GuestDialogMessage",
            "LoginScreen_GuestDialogNameLabel")
        {
            ConfirmButtonKey = "LoginScreen_GuestDialogEnterButton",
            RequireText = true,
            MaximumLength = UsernamePolicy.MaximumLength
        };
        SetSessionActionsEnabled(false);
        try
        {
            while (IsLoaded)
            {
                TextInputDialogWindow dialog = new TextInputDialogWindow(
                    options, LocalizationManager.Instance)
                {
                    Owner = Window.GetWindow(this)
                };
                if (dialog.ShowDialog() != true)
                {
                    return;
                }
                string guestName = dialog.EnteredText;
                SessionStatus status = await _viewModel.OpenGuestSession(guestName);
                if (!IsLoaded)
                {
                    return;
                }
                if (status == SessionStatus.Success)
                {
                    string confirmedGuestName = ClientRuntime.CurrentSession.GuestName
                        ?? throw new InvalidOperationException("A guest session is required.");
                    NavigationService?.Navigate(new MainMenuPage(confirmedGuestName));
                    return;
                }
                ShowSessionRejection(status);
                options.InitialText = guestName;
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            if (IsLoaded)
            {
                ClientRuntime.Errors.ReportOperationFailure(exception, nameof(LoginScreenPage));
            }
            else
            {
                ClientRuntime.Errors.RecordFailure(
                    exception, nameof(LoginScreenPage), LogLevel.Error);
            }
        }
        finally
        {
            SetSessionActionsEnabled(true);
        }
    }

    private void SetSessionActionsEnabled(bool enabled)
    {
        loginButton.IsEnabled = enabled;
        loginAsGuestButton.IsEnabled = enabled;
        createAccountButton.IsEnabled = enabled;
        forgotPasswordButton.IsEnabled = enabled;
    }

    private void ShowSessionRejection(SessionStatus reason)
    {
        (string title, string message) = reason switch
        {
            SessionStatus.InvalidCredentials =>
                ("LoginScreen_InvalidCredentialsTitle", "LoginScreen_InvalidCredentialsMessage"),
            SessionStatus.InactiveAccount =>
                ("LoginScreen_AccountInactiveTitle", "LoginScreen_AccountInactiveMessage"),
            SessionStatus.InvalidVerificationCode =>
                ("LoginScreen_InvalidCodeTitle", "LoginScreen_InvalidCodeMessage"),
            SessionStatus.ExpiredVerificationCode =>
                ("LoginScreen_ExpiredCodeTitle", "LoginScreen_ExpiredCodeMessage"),
            SessionStatus.InvalidGuestName =>
                ("GuestAccess_InvalidNameTitle", "GuestAccess_InvalidNameMessage"),
            SessionStatus.GuestNameUnavailable =>
                ("GuestAccess_NameAlreadyInUseTitle", "GuestAccess_NameAlreadyInUseMessage"),
            _ => ("LoginScreen_ServiceUnavailableTitle", "LoginScreen_ServiceUnavailableMessage")
        };
        ShowLoginError(title, message);
    }
    private async void OnForgotPasswordClick(object sender, RoutedEventArgs e)
    {
        if (_accountViewModel.IsSubmitting)
        {
            return;
        }
        SetSessionActionsEnabled(false);
        try
        {
            string emailAddress = BeginPasswordRecovery();
            if (string.IsNullOrEmpty(emailAddress) || !IsLoaded)
            {
                return;
            }
            await CompletePasswordRecovery(emailAddress);
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            if (IsLoaded)
            {
                ClientRuntime.Errors.ReportOperationFailure(
                    exception, nameof(LoginScreenPage));
            }
            else
            {
                ClientRuntime.Errors.RecordFailure(
                    exception, nameof(LoginScreenPage), LogLevel.Error);
            }
        }
        finally
        {
            _accountViewModel.ClearPasswordRecovery();
            SetSessionActionsEnabled(true);
        }
    }

    private string BeginPasswordRecovery()
    {
        TextInputDialogOptions options = new TextInputDialogOptions(
            "PasswordReset_EmailDialogTitle", "PasswordReset_EmailDialogMessage",
            "Common_EmailLabel")
        {
            ConfirmButtonKey = "PasswordReset_ContinueButton",
            InitialText = loginTextBox.Text.Trim(),
            RequireText = true,
            MaximumLength = EmailPolicy.MaximumAddressLength
        };
        while (IsLoaded)
        {
            TextInputDialogWindow dialog = new TextInputDialogWindow(
                options, LocalizationManager.Instance)
            {
                Owner = Window.GetWindow(this)
            };
            if (dialog.ShowDialog() != true)
            {
                return string.Empty;
            }
            string emailAddress = dialog.EnteredText.Trim();
            AccountStatus status = EmailPolicy.Validate(emailAddress) == EmailValidationError.None
                ? AccountStatus.Success : AccountStatus.InvalidEmailFormat;
            if (!IsLoaded)
            {
                return string.Empty;
            }
            if (status == AccountStatus.Success)
            {
                return emailAddress;
            }
            _dialogService.ShowAccountFailure(this, status);
            options.InitialText = emailAddress;
        }
        return string.Empty;
    }

    private async Task CompletePasswordRecovery(string emailAddress)
    {
        TextInputDialogOptions options = new TextInputDialogOptions(
            "PasswordReset_CodeDialogTitle", "PasswordReset_CodeDialogMessage",
            "PasswordReset_CodeDialogLabel")
        {
            RequireText = true,
            ExactDigitCount = VerificationCodePolicy.Length,
            MessageArguments = new object[] { emailAddress }
        };
        Task<AccountStatus> request = _accountViewModel.RequestPasswordResetCode(emailAddress);
        while (IsLoaded)
        {
            TextInputDialogWindow codeDialog = new TextInputDialogWindow(
                options, LocalizationManager.Instance)
            {
                Owner = Window.GetWindow(this)
            };
            bool? confirmed = await codeDialog.ShowDuringRequest(request, AccountStatus.Success);
            AccountStatus requested = await request;
            if (!CanContinuePasswordRecovery(requested))
            {
                return;
            }
            if (requested != AccountStatus.Success)
            {
                _dialogService.ShowAccountFailure(this, requested);
                return;
            }
            if (confirmed != true)
            {
                return;
            }
            NewPasswordDialogWindow passwordDialog = new NewPasswordDialogWindow(
                LocalizationManager.Instance, _dialogService)
            {
                Owner = Window.GetWindow(this)
            };
            if (passwordDialog.ShowDialog() != true)
            {
                return;
            }
            AccountStatus status = await _accountViewModel.ResetPassword(
                codeDialog.EnteredText, passwordDialog.NewPassword);
            if (!CanContinuePasswordRecovery(status))
            {
                return;
            }
            if (status == AccountStatus.Success)
            {
                _dialogService.ShowInformation(
                    this, "PasswordReset_SuccessTitle", "PasswordReset_SuccessMessage");
                loginTextBox.Text = emailAddress;
                passwordBox.Clear();
                return;
            }
            _dialogService.ShowAccountFailure(this, status);
            if (status != AccountStatus.InvalidVerificationCode)
            {
                return;
            }
        }
    }

    private bool CanContinuePasswordRecovery(AccountStatus status)
    {
        return IsLoaded && status != AccountStatus.OperationDiscarded;
    }

    private async void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        await LanguageChangeService.ConfirmSelection((ComboBox)sender);
    }
}
