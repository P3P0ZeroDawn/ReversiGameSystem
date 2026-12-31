using System;
using System.ComponentModel;
using System.IO;
using System.Security;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Accounts;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Features.Friendships;
using ReversiGameSystem.Features.Profiles;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Profiles;
using ReversiGameSystem.Services;
using ReversiGameSystem.Validation;

namespace ReversiGameSystem.Views;

internal enum AccountInformationReturnTarget
{
    MainMenu,
    AddFriends,
    Friends
}

public partial class AccountInformationPage : Page
{
    private PlayerProfileViewModel? _profileViewModel;
    private readonly Brush? _defaultProfileBackground;
    private readonly DialogService _dialogService = new DialogService(LocalizationManager.Instance);
    private readonly ProfileImageSelectionService _profileImageSelectionService;
    private readonly AccountViewModel _accountViewModel = new AccountViewModel(
        ClientRuntime.AccountService, ClientRuntime.CurrentSession);
    private readonly AccountInformationReturnTarget _returnTarget;
    private readonly string _profileUsername;
    private readonly bool _isOwnProfile;
    private readonly long? _profileAccountId;
    private readonly FriendshipViewModel _friendshipsViewModel = new FriendshipViewModel(
        ClientRuntime.FriendshipService, ClientRuntime.CurrentSession);

    public AccountInformationPage()
        : this(null, AccountInformationReturnTarget.MainMenu, true)
    {
    }

    internal AccountInformationPage(PlayerProfileViewModel profileViewModel,
        AccountViewModel accountViewModel) : this()
    {
        _profileViewModel = profileViewModel
            ?? throw new ArgumentNullException(nameof(profileViewModel));
        _accountViewModel = accountViewModel
            ?? throw new ArgumentNullException(nameof(accountViewModel));
    }

    internal AccountInformationPage(PlayerProfileViewModel profileViewModel,
        AccountViewModel accountViewModel, ProfileImageSelectionService imageSelectionService)
        : this(profileViewModel, accountViewModel)
    {
        _profileImageSelectionService = imageSelectionService
            ?? throw new ArgumentNullException(nameof(imageSelectionService));
    }

    internal AccountInformationPage(PlayerAccount account,
        AccountInformationReturnTarget returnTarget)
        : this(account, returnTarget, false)
    {
    }

    internal AccountInformationPage(PlayerAccount account,
        AccountInformationReturnTarget returnTarget, PlayerProfileViewModel profileViewModel,
        FriendshipViewModel friendshipsViewModel) : this(account, returnTarget)
    {
        _profileViewModel = profileViewModel
            ?? throw new ArgumentNullException(nameof(profileViewModel));
        _friendshipsViewModel = friendshipsViewModel
            ?? throw new ArgumentNullException(nameof(friendshipsViewModel));
    }

    private AccountInformationPage(
        PlayerAccount? profileAccount,
        AccountInformationReturnTarget returnTarget,
        bool ownProfileRequested)
    {
        InitializeComponent();
        playerStatisticsControl.StatisticsRequested += OnStatisticsRequested;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        _returnTarget = returnTarget;
        string currentUsername = ClientRuntime.CurrentSession.Username
            ?? LocalizationManager.Instance["Game_DefaultPlayerName"];
        _profileUsername = profileAccount?.Username ?? currentUsername;
        _profileAccountId = profileAccount?.AccountId;
        _isOwnProfile = ownProfileRequested
            || _profileAccountId == ClientRuntime.CurrentSession.AccountId;
        _profileImageSelectionService = new ProfileImageSelectionService(
            LocalizationManager.Instance, _dialogService);
        usernameTextBlock.Text = _profileUsername;
        _defaultProfileBackground = profilePictureButton.Background;
        if (!_isOwnProfile)
        {
            ConfigurePublicProfile();
            return;
        }

        if (ClientRuntime.CurrentSession.Username != null)
        {
            usernameTextBlock.Text = ClientRuntime.CurrentSession.Username;
        }

        if (ClientRuntime.CurrentSession.Email != null)
        {
            emailTextBlock.Text = ClientRuntime.CurrentSession.Email;
        }

        if (ClientRuntime.CurrentSession.ProfilePicture != null)
        {
            profilePictureButton.Background = new ImageBrush(
                ClientRuntime.CurrentSession.ProfilePicture)
            {
                Stretch = Stretch.UniformToFill
            };
        }
    }

    private PlayerProfileViewModel ProfileViewModel
    {
        get
        {
            return _profileViewModel
                ?? throw new InvalidOperationException("The profile page has not been activated.");
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _friendshipsViewModel.IsActive = false;
        if (_profileViewModel != null)
        {
            _profileViewModel.PropertyChanged -= OnProfileChanged;
            _profileViewModel.CloseProfile();
            _profileViewModel = null;
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        _friendshipsViewModel.IsActive = true;
        if (ClientRuntime.CurrentSession.IsGuest
            || string.IsNullOrWhiteSpace(ClientRuntime.CurrentSession.SessionToken))
        {
            return;
        }
        PlayerProfileViewModel viewModel = _profileViewModel ?? new PlayerProfileViewModel(
            ClientRuntime.ProfileService, ClientRuntime.CurrentSession, _profileAccountId);
        _profileViewModel = viewModel;
        viewModel.PropertyChanged += OnProfileChanged;
        usernameTextBlock.SetBinding(TextBlock.TextProperty,
            new Binding(nameof(PlayerProfileViewModel.Username)) { Source = viewModel });
        emailTextBlock.SetBinding(TextBlock.TextProperty,
            new Binding(nameof(PlayerProfileViewModel.Email)) { Source = viewModel });
        await LoadProfile(viewModel);
    }

    private async Task LoadProfile(
        PlayerProfileViewModel viewModel, bool statisticsRequested = false)
    {
        ContentControl indicator = statisticsRequested
            ? playerStatisticsControl.ProgressIndicator : profileLoadingIndicator;
        _dialogService.ShowQueryLoading(indicator, viewModel.IsReady);
        try
        {
            ProfileStatus status = await viewModel.LoadProfile();
            indicator.Tag = false;
            RenderProfileQueryResult(viewModel, status, statisticsRequested);
        }
        catch (Exception exception) when (RemoteCall.IsDeclaredFault(exception)
            || exception is IOException or NotSupportedException or FormatException)
        {
            indicator.Tag = false;
            if (RemoteCall.IsDeclaredFault(exception))
            {
                ShowProfileLoadError(viewModel, statisticsRequested, false);
            }
            else if (IsLoaded && viewModel.IsCurrentSession())
            {
                ShowProfilePictureFailure(viewModel,
                    "AccountInformation_PictureDisplayFailureMessage");
            }
            string operation = statisticsRequested
                ? nameof(OnStatisticsRequested) : nameof(PlayerProfileViewModel.LoadProfile);
            if (viewModel.IsPictureUnavailable)
            {
                operation = nameof(PlayerProfileClient.LoadProfileImage);
            }
            ClientRuntime.Errors.RecordFailure(exception, operation, LogLevel.Error);
        }
        finally
        {
            indicator.Tag = false;
        }
    }

    private void RenderProfileQueryResult(PlayerProfileViewModel viewModel,
        ProfileStatus status, bool statisticsRequested)
    {
        if (!IsLoaded || !viewModel.IsCurrentSession()
            || status is ProfileStatus.SubmissionInProgress or ProfileStatus.InvalidSession)
        {
            return;
        }
        if (status != ProfileStatus.Success)
        {
            ShowProfileLoadError(viewModel, statisticsRequested,
                status == ProfileStatus.ServiceUnavailable);
        }
        else if (viewModel.HasExcludedMatches)
        {
            _dialogService.ShowWarning(this, "PlayerStatistics_ExcludedMatchesTitle",
                "PlayerStatistics_ExcludedMatchesMessage");
        }
    }

    private async void OnStatisticsRequested(object? sender, EventArgs e)
    {
        PlayerProfileViewModel? viewModel = _profileViewModel;
        if (viewModel == null || viewModel.IsBusy || !viewModel.IsCurrentSession())
        {
            return;
        }
        await LoadProfile(viewModel, statisticsRequested: true);
    }

    private void OnProfileChanged(object? sender, PropertyChangedEventArgs e)
    {
        PlayerProfileViewModel viewModel = ProfileViewModel;
        if (!viewModel.IsBusy)
        {
            profileLoadingIndicator.Tag = false;
            playerStatisticsControl.ProgressIndicator.Tag = false;
        }
        else if (profileLoadingIndicator.Tag is not true
            && playerStatisticsControl.ProgressIndicator.Tag is not true)
        {
            profileLoadingIndicator.SetBinding(ContentControl.ContentProperty,
                new Binding("[Common_Saving]") { Source = LocalizationManager.Instance });
            profileLoadingIndicator.Tag = true;
        }
        modifyUsernameButton.IsEnabled = viewModel.CanEdit;
        profilePictureButton.IsEnabled = viewModel.CanEdit;
        playerStatisticsControl.IsEnabled = !viewModel.IsBusy;
        deactivateAccountButton.IsEnabled = viewModel.IsOwnProfile && viewModel.IsCurrentSession()
            && !viewModel.IsBusy && !_accountViewModel.IsSubmitting;
        profilePictureButton.Background = viewModel.Picture == null
            ? _defaultProfileBackground
            : new ImageBrush(viewModel.Picture) { Stretch = Stretch.UniformToFill };
        if (viewModel.IsReady)
        {
            playerStatisticsControl.SetStatistics(viewModel.Statistics);
        }
        else
        {
            playerStatisticsControl.ClearStatistics();
        }
    }

    private void ShowUsernameChangeFailure(Exception exception, PlayerProfileViewModel viewModel)
    {
        ClientRuntime.Errors.RecordFailure(exception,
            nameof(PlayerProfileViewModel.ChangeUsername), LogLevel.Error);
        if (IsLoaded && ReferenceEquals(viewModel, _profileViewModel)
            && viewModel.IsCurrentSession())
        {
            _dialogService.ShowError(this, "UsernameModification_PersistenceErrorTitle",
                "UsernameModification_PersistenceErrorMessage");
        }
    }

    private void ShowProfileLoadError(
        PlayerProfileViewModel viewModel, bool statisticsRequested, bool connectionFailed)
    {
        if (!IsLoaded || !ReferenceEquals(viewModel, _profileViewModel)
            || !viewModel.IsCurrentSession())
        {
            return;
        }
        if (viewModel.IsPictureUnavailable)
        {
            string pictureMessageKey = connectionFailed
                ? "AccountInformation_PictureLoadFailureMessageConnection"
                : "AccountInformation_PictureLoadFailureMessage";
            ShowProfilePictureFailure(viewModel, pictureMessageKey);
            return;
        }
        if (statisticsRequested)
        {
            ShowStatisticsQueryFailure(viewModel.IsOwnProfile, connectionFailed);
        }
        else
        {
            string messageKey = connectionFailed
                ? "AccountInformation_LoadFailureMessageConnection"
                : "AccountInformation_LoadFailureMessage";
            _dialogService.ShowError(this, "AccountInformation_LoadFailureTitle", messageKey);
        }
    }

    private void ShowProfilePictureFailure(PlayerProfileViewModel viewModel, string messageKey)
    {
        if (viewModel.HasExcludedMatches)
        {
            _dialogService.ShowError(this, "AccountInformation_PartialProfileTitle",
                "AccountInformation_PictureAndStatisticsFailureMessage",
                LocalizationManager.Instance[messageKey]);
        }
        else
        {
            _dialogService.ShowError(this,
                "AccountInformation_PictureLoadFailureTitle", messageKey);
        }
    }

    private void ShowStatisticsQueryFailure(bool ownProfile, bool connectionFailed)
    {
        string messageKey = ownProfile
            ? "PlayerStatistics_OwnRetrievalErrorMessage"
            : "PlayerStatistics_RetrievalErrorMessage";
        if (connectionFailed)
        {
            messageKey += "Connection";
        }
        _dialogService.ShowError(this, "PlayerStatistics_RetrievalErrorTitle", messageKey);
    }

    private void ConfigurePublicProfile()
    {
        privateAccountPanel.Visibility = Visibility.Collapsed;
        modifyUsernameButton.Visibility = Visibility.Collapsed;
        profilePictureButton.IsEnabled = false;
        deactivateAccountButton.Visibility = Visibility.Collapsed;
        sendFriendRequestButton.Visibility = _returnTarget ==
            AccountInformationReturnTarget.Friends
                ? Visibility.Collapsed
                : Visibility.Visible;
        UpdatePublicProfileText();
    }

    private void UpdatePublicProfileText()
    {
        if (_isOwnProfile)
        {
            return;
        }

        profileTitleTextBlock.Text = LocalizationManager.Instance[
            "AccountInformation_PublicProfileTitle"];
        if (_returnTarget == AccountInformationReturnTarget.AddFriends)
        {
            backToMenuButton.Content = LocalizationManager.Instance[
                "AccountInformation_BackToFriendsButton"];
        }
    }

    private async void OnModifyUsernameClick(object sender, RoutedEventArgs e)
    {
        PlayerProfileViewModel viewModel = ProfileViewModel;
        if (!viewModel.CanEdit)
        {
            return;
        }
        string currentUsername = viewModel.Username;
        TextInputDialogOptions options = new TextInputDialogOptions(
            "UsernameModification_DialogTitle", "UsernameModification_DialogMessage",
            "UsernameModification_DialogLabel")
        {
            ConfirmButtonKey = "UsernameModification_ConfirmButton",
            MessageArguments = new object[] { currentUsername },
            RequireText = false,
            MaximumLength = UsernamePolicy.MaximumLength
        };
        while (true)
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
            string enteredUsername = dialog.EnteredText;
            try
            {
                ProfileStatus status = await viewModel.ChangeUsername(enteredUsername);
                if (!IsLoaded || !viewModel.IsCurrentSession())
                {
                    return;
                }
                if (status == ProfileStatus.InvalidUsername)
                {
                    ShowUsernameValidationWarning(viewModel.UsernameValidation);
                    options.InitialText = enteredUsername;
                    continue;
                }
                if (status == ProfileStatus.UsernameUnavailable)
                {
                    _dialogService.ShowWarning(this, "UsernameModification_AlreadyTakenTitle",
                        "UsernameModification_AlreadyTakenMessage");
                    options.InitialText = enteredUsername;
                    continue;
                }
                else if (status == ProfileStatus.Success)
                {
                    _dialogService.ShowInformation(this, "UsernameModification_SuccessTitle",
                        "UsernameModification_SuccessMessage");
                }
                else
                {
                    ShowUsernameChangeError(status);
                }
            }
            catch (CommunicationException exception) when (RemoteCall.IsDeclaredFault(exception))
            {
                ShowUsernameChangeFailure(exception, viewModel);
            }
            return;
        }
    }

    private void ShowUsernameValidationWarning(UsernameValidationError validationError)
    {
        string resourcePrefix = validationError switch
        {
            UsernameValidationError.Missing => "UsernameModification_Missing",
            UsernameValidationError.Unchanged => "UsernameModification_Unchanged",
            _ => "UsernameModification_InvalidFormat"
        };
        _dialogService.ShowWarning(
            this,
            resourcePrefix + "Title",
            resourcePrefix + "Message");
    }

    private void ShowUsernameChangeError(ProfileStatus status)
    {
        if (status is ProfileStatus.InvalidSession or ProfileStatus.SubmissionInProgress)
        {
            return;
        }
        (string Title, string Message) errorKeys = status switch
        {
            ProfileStatus.ServiceUnavailable => ("UsernameModification_ServerConnectionFailedTitle",
                "UsernameModification_ServerConnectionFailedMessage"),
            ProfileStatus.InactiveAccount or ProfileStatus.AccountNotFound =>
                ("UsernameModification_AccountNotAvailableTitle",
                    "UsernameModification_AccountNotAvailableMessage"),
            _ => ("UsernameModification_PersistenceErrorTitle",
                "UsernameModification_PersistenceErrorMessage")
        };
        _dialogService.ShowError(this, errorKeys.Title, errorKeys.Message);
    }

    private void OnChangePasswordClick(object sender, RoutedEventArgs e)
    {
        if (_dialogService.TryChangePassword(this))
        {
            _dialogService.ShowInformation(
                this,
                "PasswordModification_SuccessTitle",
                "PasswordModification_SuccessMessage");
        }
    }

    private async void OnProfilePictureClick(object sender, RoutedEventArgs e)
    {
        PlayerProfileViewModel viewModel = ProfileViewModel;
        if (!viewModel.CanEdit)
        {
            return;
        }
        ProfileImageSelection? selection = _profileImageSelectionService.Select(
            this, "AccountInformation");
        if (selection == null)
        {
            return;
        }
        try
        {
            ProfileStatus status = await viewModel.UpdateProfileImage(selection.FilePath);
            if (!IsLoaded || !viewModel.IsCurrentSession())
            {
                return;
            }
            ShowProfileImageUpdateStatus(viewModel, status);
        }
        catch (Exception exception) when (RemoteCall.IsDeclaredFault(exception)
            || exception is IOException or UnauthorizedAccessException or SecurityException
                or NotSupportedException or FormatException)
        {
            ShowProfileImageFailure(viewModel, exception);
        }
    }

    private void ShowProfileImageFailure(PlayerProfileViewModel viewModel, Exception exception)
    {
        bool remoteFailure = RemoteCall.IsDeclaredFault(exception);
        string operation = nameof(PlayerImageService.ReadImageFile);
        if (viewModel.IsProfileImageSaved)
        {
            operation = nameof(PlayerProfileViewModel.UpdateProfileImage)
                + "." + nameof(PlayerProfileClient.LoadProfileImage);
        }
        else if (remoteFailure)
        {
            operation = nameof(PlayerProfileViewModel.UpdateProfileImage);
        }
        ClientRuntime.Errors.RecordFailure(exception, operation, LogLevel.Error);
        if (!IsLoaded || !viewModel.IsCurrentSession())
        {
            return;
        }
        string prefix;
        if (viewModel.IsProfileImageSaved)
        {
            prefix = remoteFailure ? "ProfileImageModification_SavedLoadFailure"
                : "ProfileImageModification_SavedDisplayFailure";
        }
        else
        {
            prefix = remoteFailure ? "ProfileImageModification_PersistenceError"
                : "ProfileImageModification_FileReadFailure";
        }
        _dialogService.ShowError(this, prefix + "Title", prefix + "Message");
    }

    private void ShowProfileImageUpdateStatus(
        PlayerProfileViewModel viewModel, ProfileStatus status)
    {
        if (status is ProfileStatus.InvalidSession or ProfileStatus.SubmissionInProgress)
        {
            return;
        }
        if (status == ProfileStatus.Success)
        {
            _dialogService.ShowInformation(this, "ProfileImageModification_SuccessTitle",
                "ProfileImageModification_SuccessMessage");
            return;
        }
        string prefix;
        if (viewModel.IsProfileImageSaved)
        {
            prefix = status == ProfileStatus.ServiceUnavailable
                ? "ProfileImageModification_SavedConnectionFailed"
                : "ProfileImageModification_SavedLoadFailure";
        }
        else
        {
            prefix = status switch
            {
                ProfileStatus.ServiceUnavailable =>
                    "ProfileImageModification_ServerConnectionFailed",
                ProfileStatus.InvalidImage => "ProfileImageModification_InvalidImage",
                _ => "ProfileImageModification_PersistenceError"
            };
        }
        _dialogService.ShowError(this, prefix + "Title", prefix + "Message");
    }

    private void OnBackToMenuClick(object sender, RoutedEventArgs e)
    {
        NavigationService?.Navigate(new MainMenuPage());
    }

    private async void OnSendFriendRequestClick(object sender, RoutedEventArgs e)
    {
        if (!_profileAccountId.HasValue || _isOwnProfile || _friendshipsViewModel.IsSubmitting)
        {
            return;
        }
        IsEnabled = false;
        profileLoadingIndicator.SetBinding(ContentControl.ContentProperty,
            new Binding("[Common_Saving]") { Source = LocalizationManager.Instance });
        profileLoadingIndicator.Tag = true;
        try
        {
            FriendshipStatus status = await _friendshipsViewModel.SendFriendRequest(
                _profileAccountId.Value);
            profileLoadingIndicator.Tag = false;
            if (!IsLoaded || !_friendshipsViewModel.IsCurrentSession())
            {
                return;
            }
            if (status == FriendshipStatus.Success)
            {
                _dialogService.ShowInformation(this, "FriendRequest_SentTitle",
                    "FriendRequest_SentMessage", _profileUsername);
            }
            else if (status != FriendshipStatus.SubmissionInProgress)
            {
                _dialogService.ShowFriendshipChangeFailure(
                    this, status, "FriendRequest", _profileUsername);
            }
        }
        catch (Exception exception) when (RemoteCall.IsServiceResponseFailure(exception))
        {
            profileLoadingIndicator.Tag = false;
            ClientRuntime.Errors.RecordFailure(exception,
                nameof(FriendshipViewModel.SendFriendRequest), LogLevel.Error);
            if (IsLoaded && _friendshipsViewModel.IsCurrentSession())
            {
                _dialogService.ShowError(this, "FriendRequest_PersistenceErrorTitle",
                    "FriendRequest_PersistenceErrorMessage", _profileUsername);
            }
        }
        finally
        {
            profileLoadingIndicator.Tag = false;
            IsEnabled = true;
        }
    }

    private async void OnDeactivateAccountClick(object sender, RoutedEventArgs e)
    {
        if (_accountViewModel.IsSubmitting || !_isOwnProfile)
        {
            return;
        }
        if (!_dialogService.Confirm(this, "AccountDeactivation_ConfirmationTitle",
            "AccountDeactivation_ConfirmationMessage"))
        {
            return;
        }
        CurrentPasswordDialogWindow passwordDialog = new CurrentPasswordDialogWindow(
            LocalizationManager.Instance)
        { Owner = Window.GetWindow(this) };
        if (passwordDialog.ShowDialog() != true)
        {
            return;
        }
        IsEnabled = false;
        profileLoadingIndicator.SetBinding(ContentControl.ContentProperty,
            new Binding("[Common_Saving]") { Source = LocalizationManager.Instance });
        profileLoadingIndicator.Tag = true;
        try
        {
            AccountStatus status = await _accountViewModel.DeactivateAccount(
                passwordDialog.CurrentPassword);
            profileLoadingIndicator.Tag = false;
            if (!IsLoaded)
            {
                return;
            }
            if (status == AccountStatus.Success)
            {
                _dialogService.ShowInformation(this, "AccountDeactivation_SuccessTitle",
                    "AccountDeactivation_SuccessMessage");
                NavigationService?.Navigate(new LoginScreenPage());
            }
            else
            {
                _dialogService.ShowAccountChangeFailure(this, status, "AccountDeactivation");
            }
        }
        catch (CommunicationException exception) when (RemoteCall.IsDeclaredFault(exception))
        {
            profileLoadingIndicator.Tag = false;
            ClientRuntime.Errors.RecordFailure(exception,
                nameof(AccountViewModel.DeactivateAccount), LogLevel.Error);
            if (IsLoaded)
            {
                _dialogService.ShowError(this, "AccountDeactivation_PersistenceErrorTitle",
                    "AccountDeactivation_PersistenceErrorMessage");
            }
        }
        finally
        {
            profileLoadingIndicator.Tag = false;
            passwordDialog.ClearPassword();
            IsEnabled = true;
        }
    }

    private async void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        string previousCulture = LocalizationManager.Instance.CultureName;
        await LanguageChangeService.ConfirmSelection((ComboBox)sender);
        if (LocalizationManager.Instance.CultureName != previousCulture)
        {
            UpdatePublicProfileText();
        }
    }
}
