using System;
using System.IO;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Accounts;
using ReversiGameSystem.Features.AccountCreation;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Validation;
using ReversiGameSystem.Views.Controls;

namespace ReversiGameSystem.Views;

public partial class AccountCreationPage : Page
{
    private readonly DialogService _dialogService = new DialogService(LocalizationManager.Instance);
    private readonly ProfileImageSelectionService _profileImageSelectionService;
    private readonly AccountCreationViewModel _viewModel;
    private ProfileImageSelection? _pendingProfileImage;

    public AccountCreationPage()
        : this(new AccountCreationViewModel(ClientRuntime.AccountService))
    {
    }

    internal AccountCreationPage(AccountCreationViewModel viewModel)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        Unloaded += OnPageUnloaded;
        _profileImageSelectionService = new ProfileImageSelectionService(
            LocalizationManager.Instance, _dialogService);
    }

    private void OnProfilePictureClick(object sender, RoutedEventArgs e)
    {
        ProfileImageSelection? selection = _profileImageSelectionService.Select(
            this, "AccountCreation");
        if (selection == null)
        {
            return;
        }

        _pendingProfileImage = selection;
        profilePictureButton.Background = new ImageBrush(selection.Preview)
        {
            Stretch = Stretch.UniformToFill
        };
    }

    private async void OnCreateAccountClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.IsSubmitting)
        {
            return;
        }
        IsEnabled = false;
        try
        {
            CopyFormToViewModel();
            if (_pendingProfileImage != null)
            {
                try
                {
                    _viewModel.ProfileImage = await PlayerImageService.ReadImageFile(
                        _pendingProfileImage.FilePath);
                }
                catch (Exception exception) when (exception is IOException
                    or UnauthorizedAccessException or NotSupportedException)
                {
                    _dialogService.ShowWarning(this, "AccountCreation_ImageNotSupportedTitle",
                        "AccountCreation_ImageNotSupportedMessage");
                    return;
                }
            }
            Task<AccountStatus> request = _viewModel.RequestRegistrationCode();
            await ConfirmRegistration(request);
        }
        finally
        {
            registrationProgressIndicator.Tag = false;
            _viewModel.ClearRegistration();
            IsEnabled = true;
        }
    }

    private async Task ConfirmRegistration(Task<AccountStatus> request)
    {
        string operationPrefix = "AccountCreation_RequestCode";
        try
        {
            TextInputDialogOptions options = new TextInputDialogOptions(
                "AccountCreation_VerificationCodeDialogTitle",
                "AccountCreation_VerificationCodeDialogMessage",
                "AccountCreation_VerificationCodeDialogLabel")
            {
                RequireText = true,
                CodeKind = CodeKind.Verification,
                MessageArguments = new object[] { _viewModel.EmailAddress },
                ReadIssuedCode = () => _viewModel.IssuedCode,
                ReadEmailDeliveryStatus = _viewModel.GetEmailDeliveryStatus
            };
            while (IsLoaded)
            {
                TextInputDialogWindow dialog = new TextInputDialogWindow(
                    options, LocalizationManager.Instance)
                {
                    Owner = Window.GetWindow(this)
                };
                bool? confirmed = await dialog.ShowDuringRequest(request, AccountStatus.Success);
                AccountStatus requested = await request;
                if (!IsLoaded || requested == AccountStatus.OperationDiscarded)
                {
                    return;
                }
                if (requested != AccountStatus.Success)
                {
                    ShowRegistrationStatus(requested, _viewModel.EmailAddress, operationPrefix);
                    return;
                }
                if (confirmed != true)
                {
                    return;
                }
                string verificationCode = dialog.EnteredText;
                operationPrefix = "AccountCreation_CompleteRegistration";
                registrationProgressIndicator.Tag = true;
                AccountStatus status = await _viewModel.CompleteRegistration(verificationCode);
                registrationProgressIndicator.Tag = false;
                if (!IsLoaded || status == AccountStatus.OperationDiscarded)
                {
                    return;
                }
                ShowRegistrationStatus(status, _viewModel.EmailAddress, operationPrefix);
                if (status != AccountStatus.InvalidVerificationCode)
                {
                    return;
                }
            }
        }
        catch (FaultException<ServerProxy.ServiceFault> exception)
        {
            ShowRegistrationFailure(exception, operationPrefix);
        }
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        _viewModel.ClearRegistration();
        passwordInput.ClearPassword();
        confirmationPasswordInput.ClearPassword();
    }

    private void CopyFormToViewModel()
    {
        _viewModel.Username = usernameTextBox.Text;
        _viewModel.EmailAddress = emailTextBox.Text;
        _viewModel.Password = passwordInput.Password;
        _viewModel.PasswordConfirmation = confirmationPasswordInput.Password;
        _viewModel.LocaleCode = LocalizationManager.Instance.CultureName;
    }

    private void ShowRegistrationStatus(
        AccountStatus status, string email, string operationPrefix)
    {
        switch (status)
        {
            case AccountStatus.Success:
                _dialogService.ShowInformation(
                    this,
                    "AccountCreation_SuccessTitle",
                    "AccountCreation_SuccessMessage");
                NavigationService?.Navigate(new LoginScreenPage(email));
                break;
            case AccountStatus.MissingRequiredInformation:
                ShowValidationWarning("MissingRequiredInformation");
                break;
            case AccountStatus.UsernameUnavailable:
                _dialogService.ShowWarning(
                    this,
                    "AccountCreation_UsernameAlreadyTakenTitle",
                    "AccountCreation_UsernameAlreadyTakenMessage");
                break;
            case AccountStatus.EmailUnavailable:
                _dialogService.ShowWarning(
                    this,
                    "AccountCreation_EmailAlreadyTakenTitle",
                    "AccountCreation_EmailAlreadyTakenMessage");
                break;
            case AccountStatus.InvalidUsername:
                ShowValidationWarning("InvalidUsernameFormat");
                break;
            case AccountStatus.EmailTooLong:
                ShowEmailValidationWarning("AccountCreation_EmailTooLongMessage");
                break;
            case AccountStatus.InvalidEmailLocalPart:
                ShowEmailValidationWarning("AccountCreation_InvalidEmailNameMessage");
                break;
            case AccountStatus.InvalidEmailDomain:
                ShowEmailValidationWarning("AccountCreation_InvalidEmailDomainMessage");
                break;
            case AccountStatus.InvalidEmailFormat:
                ShowEmailValidationWarning("AccountCreation_InvalidEmailFormatMessage");
                break;
            case AccountStatus.PasswordMismatch:
                ShowValidationWarning("PasswordMismatch");
                break;
            case AccountStatus.InvalidProfileImage:
                _dialogService.ShowWarning(this, "AccountCreation_ImageNotSupportedTitle",
                    "AccountCreation_ImageNotSupportedMessage");
                break;
            case AccountStatus.PasswordTooShort:
                ShowPasswordValidationWarning("AccountCreation_PasswordTooShortMessage");
                break;
            case AccountStatus.PasswordTooLong:
                ShowPasswordValidationWarning("AccountCreation_PasswordTooLongMessage");
                break;
            case AccountStatus.PasswordMissingUppercase:
                ShowPasswordValidationWarning("AccountCreation_PasswordMissingUppercaseMessage");
                break;
            case AccountStatus.PasswordMissingLowercase:
                ShowPasswordValidationWarning("AccountCreation_PasswordMissingLowercaseMessage");
                break;
            case AccountStatus.PasswordMissingDigit:
                ShowPasswordValidationWarning("AccountCreation_PasswordMissingDigitMessage");
                break;
            case AccountStatus.PasswordMissingSymbol:
                ShowPasswordValidationWarning("AccountCreation_PasswordMissingSymbolMessage");
                break;
            case AccountStatus.PasswordUnsupportedCharacters:
                ShowPasswordValidationWarning(
                    "AccountCreation_PasswordUnsupportedCharactersMessage");
                break;
            case AccountStatus.InvalidVerificationCode:
                ShowValidationWarning("InvalidConfirmationCode");
                break;
            case AccountStatus.ExpiredVerificationCode:
                ShowValidationWarning("ExpiredConfirmationCode");
                break;
            case AccountStatus.InvalidPassword:
                _dialogService.ShowWarning(this, "AccountCreation_InvalidPasswordFormatTitle",
                    "AccountCreation_InvalidPasswordMessage",
                    PasswordPolicy.MinimumLength, PasswordPolicy.MaximumLength);
                break;
            case AccountStatus.InvalidLocale:
                _dialogService.ShowWarning(this,
                    "LanguageSettings_NotAvailableTitle", "LanguageSettings_NotAvailableMessage");
                break;
            case AccountStatus.SubmissionInProgress:
                break;
            case AccountStatus.ServiceUnavailable:
                _dialogService.ShowError(this, operationPrefix + "Title",
                    operationPrefix + "ConnectionMessage");
                break;
            default:
                _dialogService.ShowError(
                    this,
                    operationPrefix + "Title",
                    operationPrefix + "Message");
                break;
        }
    }

    private void ShowRegistrationFailure(
        FaultException<ServerProxy.ServiceFault> exception, string operationPrefix)
    {
        registrationProgressIndicator.Tag = false;
        ClientRuntime.Errors.RecordFailure(exception, operationPrefix, LogLevel.Error);
        if (IsLoaded)
        {
            _dialogService.ShowError(this, operationPrefix + "Title", operationPrefix + "Message");
        }
    }

    private void ShowValidationWarning(string alertName)
    {
        _dialogService.ShowWarning(
            this,
            $"AccountCreation_{alertName}Title",
            $"AccountCreation_{alertName}Message");
    }

    private void ShowEmailValidationWarning(string messageKey)
    {
        _dialogService.ShowWarning(this, "AccountCreation_InvalidEmailFormatTitle", messageKey);
    }

    private void ShowPasswordValidationWarning(string messageKey)
    {
        _dialogService.ShowWarning(this, "AccountCreation_InvalidPasswordFormatTitle", messageKey);
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        NavigationService?.Navigate(new LoginScreenPage());
    }

    private async void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        await LanguageChangeService.ConfirmSelection((ComboBox)sender);
    }
}
