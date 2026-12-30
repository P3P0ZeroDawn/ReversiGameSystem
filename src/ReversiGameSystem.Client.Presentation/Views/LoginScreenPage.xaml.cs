using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Accounts;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Features.Authentication;
using ReversiGameSystem.Features.Preferences;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Preferences;
using ReversiGameSystem.Services;
using ReversiGameSystem.Validation;
using ReversiGameSystem.Views.Controls;

namespace ReversiGameSystem.Views;

public partial class LoginScreenPage : Page
{
    private const string AlertTitleSuffix = "Title";
    private const string AlertMessageSuffix = "Message";
    private const string ConnectionMessageSuffix = "ConnectionMessage";

    private readonly DialogService _dialogService = new DialogService(LocalizationManager.Instance);
    private readonly SessionViewModel _viewModel;
    private readonly AccountViewModel _accountViewModel;
    private readonly Func<SettingsViewModel> _preferencesFactory;

    public LoginScreenPage() : this(new SessionViewModel(
        ClientRuntime.SessionService, ClientRuntime.CurrentSession))
    {
    }

    internal LoginScreenPage(SessionViewModel viewModel) : this(viewModel,
        new AccountViewModel(ClientRuntime.AccountService, ClientRuntime.CurrentSession))
    {
    }

    internal LoginScreenPage(SessionViewModel viewModel, AccountViewModel accountViewModel)
        : this(viewModel, accountViewModel, CreateSettingsViewModel)
    {
    }

    internal LoginScreenPage(SessionViewModel viewModel, AccountViewModel accountViewModel,
        Func<SettingsViewModel> preferencesFactory)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _accountViewModel = accountViewModel
            ?? throw new ArgumentNullException(nameof(accountViewModel));
        _preferencesFactory = preferencesFactory
            ?? throw new ArgumentNullException(nameof(preferencesFactory));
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
            Task<SessionStatus> request = _viewModel.RequestLoginCode(
                login, passwordInput.Password);
            SessionStatus status = await _dialogService.ShowRequestProgress(
                this, request, "LoginScreen_CheckingAccessTitle");
            if (!IsLoaded)
            {
                return;
            }
            if (status == SessionStatus.MissingCredentials)
            {
                _dialogService.ShowWarning(this, "LoginScreen_MissingCredentialsTitle",
                    "LoginScreen_MissingCredentialsMessage");
                return;
            }
            if (status != SessionStatus.Success)
            {
                ShowSessionRejection(status, "LoginScreen_RequestCode");
                return;
            }
            passwordInput.ClearPassword();
            await ConfirmLogin(login);
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            ShowAuthenticationFailure(exception, "LoginScreen_RequestCode");
        }
        finally
        {
            loginProgressIndicator.Tag = false;
            SetSessionActionsEnabled(true);
        }
    }

    private async Task ConfirmLogin(string login)
    {
        try
        {
            TextInputDialogOptions options = new TextInputDialogOptions(
                "LoginScreen_VerificationCodeDialogTitle",
                "LoginScreen_VerificationCodeDialogMessage",
                "LoginScreen_VerificationCodeDialogLabel")
            {
                RequireText = true,
                CodeKind = CodeKind.Verification,
                ReadIssuedCode = () => _viewModel.IssuedCode,
                ReadEmailDeliveryStatus = _accountViewModel.GetEmailDeliveryStatus
            };
            while (IsLoaded)
            {
                TextInputDialogWindow dialog = new TextInputDialogWindow(
                    options, LocalizationManager.Instance)
                {
                    Owner = Window.GetWindow(this)
                };
                bool? confirmed = dialog.ShowDialog();
                if (!IsLoaded)
                {
                    return;
                }
                if (confirmed != true)
                {
                    return;
                }
                string code = dialog.EnteredText;
                loginProgressIndicator.Tag = true;
                SessionStatus status = await _viewModel.CompleteLogin(login, code);
                loginProgressIndicator.Tag = false;
                if (!IsLoaded)
                {
                    return;
                }
                if (status == SessionStatus.Success)
                {
                    ShowSavedLanguageWarning();
                    await OpenAuthenticatedMenu();
                    return;
                }

                if (status == SessionStatus.InvalidVerificationCode)
                {
                    ShowLoginError("LoginScreen_InvalidCodeTitle",
                        "LoginScreen_InvalidCodeMessage");
                    continue;
                }

                ShowSessionRejection(status, "LoginScreen_CompleteLogin");
                return;
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            ShowAuthenticationFailure(exception, "LoginScreen_CompleteLogin");
        }
        finally
        {
            loginProgressIndicator.Tag = false;
        }
    }

    private void ShowSavedLanguageWarning()
    {
        LanguageChangeResult status = _viewModel.SavedLanguageStatus;
        if (status == LanguageChangeResult.Success)
        {
            return;
        }
        LocalizationManager localization = LocalizationManager.Instance;
        ClientRuntime.RecordLoginLanguageFallback(status);
        string messageKey = status == LanguageChangeResult.NotAvailable
            ? "LoginScreen_SavedLanguageUnavailableMessage"
            : "LoginScreen_SavedLanguageResourcesMessage";
        string languageKey = localization.CultureName == "es-MX"
            ? "Language_Spanish" : "Language_English";
        _dialogService.ShowWarning(this, "LoginScreen_SavedLanguageTitle", messageKey,
            localization[languageKey]);
    }

    private static SettingsViewModel CreateSettingsViewModel()
    {
        return new SettingsViewModel(
            ClientRuntime.PreferencesService, ClientRuntime.CurrentSession);
    }

    private async Task OpenAuthenticatedMenu()
    {
        string? sessionToken = ClientRuntime.CurrentSession.SessionToken;
        SettingsViewModel preferences = _preferencesFactory();
        PreferencesStatus status;
        try
        {
            loginProgressIndicator.Tag = true;
            status = await preferences.LoadPreferences();
            loginProgressIndicator.Tag = false;
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            loginProgressIndicator.Tag = false;
            string resourcePrefix = GetPreferencesLoadPrefix(preferences);
            string operation = preferences.IsBackgroundUnavailable
                ? nameof(IPlayerPreferencesClient.LoadBoardBackground) : resourcePrefix;
            ShowAuthenticationFailure(exception, resourcePrefix, operation);
            if (IsLoginSessionCurrent(sessionToken))
            {
                NavigationService?.Navigate(new MainMenuPage());
            }
            return;
        }
        if (!IsLoginSessionCurrent(sessionToken))
        {
            return;
        }
        if (status != PreferencesStatus.Success)
        {
            string resourcePrefix = GetPreferencesLoadPrefix(preferences);
            string messageKey = resourcePrefix + (status == PreferencesStatus.ServiceUnavailable
                ? "ConnectionMessage" : "Message");
            ShowLoginError(resourcePrefix + "Title", messageKey);
        }
        else
        {
            await SaveLoginTimeZone(preferences);
        }
        if (IsLoginSessionCurrent(sessionToken))
        {
            NavigationService?.Navigate(new MainMenuPage());
        }
    }

    private static string GetPreferencesLoadPrefix(SettingsViewModel preferences)
    {
        return preferences.IsBackgroundUnavailable
            ? "BoardBackground_Load" : "LoginScreen_LoadPreferences";
    }

    private async Task SaveLoginTimeZone(SettingsViewModel preferences)
    {
        string? sessionToken = ClientRuntime.CurrentSession.SessionToken;
        try
        {
            loginProgressIndicator.Tag = true;
            PreferencesStatus status = await preferences.SaveLocalTimeZone();
            if (status is PreferencesStatus.InvalidSession or PreferencesStatus.InactiveAccount)
            {
                return;
            }
            if (status != PreferencesStatus.Success && IsLoginSessionCurrent(sessionToken))
            {
                string messageKey = status == PreferencesStatus.ServiceUnavailable
                    ? "LoginScreen_SaveTimeZoneConnectionMessage"
                    : "LoginScreen_SaveTimeZoneMessage";
                ShowLoginError("LoginScreen_SaveTimeZoneTitle", messageKey);
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            if (IsLoginSessionCurrent(sessionToken))
            {
                ShowAuthenticationFailure(exception, "LoginScreen_SaveTimeZone");
            }
        }
        finally
        {
            loginProgressIndicator.Tag = false;
        }
    }

    private bool IsLoginSessionCurrent(string? sessionToken)
    {
        return IsLoaded && ClientRuntime.CurrentSession.SessionToken == sessionToken;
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
                loginProgressIndicator.Tag = true;
                SessionStatus status = await _viewModel.OpenGuestSession(guestName);
                loginProgressIndicator.Tag = false;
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
                ShowSessionRejection(status, "GuestAccess_OpenSession");
                options.InitialText = guestName;
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            ShowAuthenticationFailure(exception, "GuestAccess_OpenSession");
        }
        finally
        {
            loginProgressIndicator.Tag = false;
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

    private void ShowSessionRejection(SessionStatus reason, string operationPrefix)
    {
        (string Title, string Message) errorKeys = reason switch
        {
            SessionStatus.InvalidCredentials =>
                ("LoginScreen_InvalidCredentialsTitle", "LoginScreen_InvalidCredentialsMessage"),
            SessionStatus.InactiveAccount =>
                ("LoginScreen_AccountInactiveTitle", "LoginScreen_AccountInactiveMessage"),
            SessionStatus.InvalidVerificationCode =>
                ("LoginScreen_InvalidCodeTitle", "LoginScreen_InvalidCodeMessage"),
            SessionStatus.ExpiredVerificationCode =>
                ("LoginScreen_ExpiredCodeTitle", "LoginScreen_ExpiredCodeMessage"),
            SessionStatus.RateLimitExceeded =>
                ("LoginScreen_RateLimitTitle", "LoginScreen_RateLimitMessage"),
            SessionStatus.InvalidGuestName =>
                ("GuestAccess_InvalidNameTitle", "GuestAccess_InvalidNameMessage"),
            SessionStatus.GuestNameUnavailable =>
                ("GuestAccess_NameAlreadyInUseTitle", "GuestAccess_NameAlreadyInUseMessage"),
            SessionStatus.ServiceUnavailable =>
                (operationPrefix + AlertTitleSuffix, operationPrefix + ConnectionMessageSuffix),
            _ => (operationPrefix + AlertTitleSuffix, operationPrefix + AlertMessageSuffix)
        };
        ShowLoginError(errorKeys.Title, errorKeys.Message);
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
        finally
        {
            _accountViewModel.ClearPasswordRecovery();
            loginProgressIndicator.Tag = false;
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
        string operationPrefix = "PasswordReset_RequestCode";
        try
        {
            Task<AccountStatus> request = _accountViewModel.RequestPasswordResetCode(emailAddress);
            AccountStatus requested = await _dialogService.ShowRequestProgress(
                this, request, "PasswordReset_RequestCodeProgressTitle");
            if (!CanContinuePasswordRecovery(requested))
            {
                return;
            }
            if (requested != AccountStatus.Success)
            {
                ShowRecoveryRejection(requested, "PasswordReset_RequestCode");
                return;
            }
            while (IsLoaded)
            {
                NewPasswordDialogWindow passwordDialog = new NewPasswordDialogWindow(
                    LocalizationManager.Instance, _dialogService)
                {
                    Owner = Window.GetWindow(this)
                };
                if (passwordDialog.ShowDialog() != true)
                {
                    return;
                }
                operationPrefix = "PasswordReset_ChangePassword";
                loginProgressIndicator.Tag = true;
                AccountStatus status = await _accountViewModel.ResetPassword(
                    passwordDialog.VerificationCode, passwordDialog.NewPassword);
                loginProgressIndicator.Tag = false;
                if (!CanContinuePasswordRecovery(status))
                {
                    return;
                }
                if (status == AccountStatus.Success)
                {
                    _dialogService.ShowInformation(
                        this, "PasswordReset_SuccessTitle", "PasswordReset_SuccessMessage");
                    loginTextBox.Text = emailAddress;
                    passwordInput.ClearPassword();
                    return;
                }
                ShowRecoveryRejection(status, "PasswordReset_ChangePassword");
                if (status != AccountStatus.InvalidVerificationCode)
                {
                    return;
                }
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            ShowAuthenticationFailure(exception, operationPrefix);
        }
        finally
        {
            loginProgressIndicator.Tag = false;
        }
    }

    private void ShowAuthenticationFailure(
        FaultException<ServerProxy.ServiceFault> exception, string operationPrefix,
        string? operation = null)
    {
        loginProgressIndicator.Tag = false;
        ClientRuntime.Errors.RecordFailure(exception, operation ?? operationPrefix, LogLevel.Error);
        if (IsLoaded)
        {
            _dialogService.ShowError(this, operationPrefix + AlertTitleSuffix,
                operationPrefix + AlertMessageSuffix);
        }
    }

    private void ShowRecoveryRejection(AccountStatus status, string operationPrefix)
    {
        string resourcePrefix = status switch
        {
            AccountStatus.ServiceUnavailable => operationPrefix,
            AccountStatus.ExpiredVerificationCode => "PasswordReset_ExpiredCode",
            _ => string.Empty
        };
        if (string.IsNullOrEmpty(resourcePrefix))
        {
            _dialogService.ShowAccountFailure(this, status);
            return;
        }
        string messageKey = status == AccountStatus.ServiceUnavailable
            ? resourcePrefix + ConnectionMessageSuffix : resourcePrefix + AlertMessageSuffix;
        _dialogService.ShowError(this, resourcePrefix + AlertTitleSuffix, messageKey);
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
