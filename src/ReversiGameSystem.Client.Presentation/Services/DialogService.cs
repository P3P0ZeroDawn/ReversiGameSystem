using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ReversiGameSystem.Accounts;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Services;

internal sealed class DialogService
{
    private const string TitleSuffix = "Title";
    private const string MessageSuffix = "Message";
    private readonly LocalizationManager _localization;

    internal DialogService(LocalizationManager localization)
    {
        _localization = localization;
    }

    internal void ShowInformation(
        DependencyObject source,
        string titleKey,
        string messageKey,
        params object[] messageArguments)
    {
        Show(
            source,
            new LocalizedAlert(titleKey, messageKey, messageArguments));
    }

    internal static void ShowMessage(
        DependencyObject? source,
        string title,
        string message)
    {
        MessageDialogWindow dialog = new MessageDialogWindow(title, message);
        ConfigureDialogOwner(dialog, source);
        dialog.ShowDialog();
    }

    internal void ShowWarning(
        DependencyObject source,
        string titleKey,
        string messageKey,
        params object[] messageArguments)
    {
        Show(
            source,
            new LocalizedAlert(titleKey, messageKey, messageArguments));
    }

    internal void ShowError(
        DependencyObject source,
        string titleKey,
        string messageKey,
        params object[] messageArguments)
    {
        Show(
            source,
            new LocalizedAlert(titleKey, messageKey, messageArguments));
    }

    internal bool Confirm(DependencyObject source, string titleKey, string messageKey)
    {
        ConfirmationDialogOptions options = new ConfirmationDialogOptions(
            titleKey, messageKey, "Common_ConfirmButton", "Common_CancelButton");
        return Confirm(source, options);
    }

    internal bool Confirm(DependencyObject source, ConfirmationDialogOptions options)
    {
        ConfirmationDialogWindow dialog = new ConfirmationDialogWindow(options, _localization);
        ConfigureDialogOwner(dialog, source);

        return dialog.ShowDialog() == true;
    }

    internal Task<T> ShowRequestProgress<T>(DependencyObject source, Task<T> request,
        string titleKey)
    {
        if (request.IsCompleted)
        {
            return request;
        }
        MessageDialogWindow dialog = new MessageDialogWindow(_localization[titleKey], string.Empty);
        ConfigureDialogOwner(dialog, source);
        return dialog.ShowDuringRequest(request);
    }

    internal void ShowQueryFailure(TextBlock status, string messageKey)
    {
        status.SetBinding(TextBlock.TextProperty,
            new Binding("[" + messageKey + "]") { Source = _localization });
        status.Visibility = Visibility.Visible;
    }

    internal void ShowQueryLoading(ContentControl indicator, bool updating)
    {
        string messageKey = updating ? "Common_Updating" : "Common_Loading";
        indicator.SetBinding(ContentControl.ContentProperty,
            new Binding("[" + messageKey + "]") { Source = _localization });
        indicator.Tag = true;
    }

    internal ActionChoiceDialogResult Choose(
        DependencyObject source,
        ActionChoiceDialogOptions options)
    {
        ActionChoiceDialogWindow dialog = new ActionChoiceDialogWindow(
            options,
            _localization);
        ConfigureDialogOwner(dialog, source);

        dialog.ShowDialog();
        return dialog.SelectedAction;
    }

    internal void ShowFriendshipFailure(DependencyObject source, FriendshipStatus status)
    {
        if (status is FriendshipStatus.InvalidSession or FriendshipStatus.MissingSessionToken
            or FriendshipStatus.SubmissionInProgress)
        {
            return;
        }
        string resourcePrefix = status switch
        {
            FriendshipStatus.InactiveAccount => "Friendship_AccountInactive",
            FriendshipStatus.InvalidAccountId or FriendshipStatus.AccountUnavailable =>
                "FriendRequest_AccountNotAvailable",
            FriendshipStatus.CannotSendRequestToSelf => "FriendRequest_CannotAddYourself",
            FriendshipStatus.FriendshipAlreadyExists => "FriendRequest_FriendshipAlreadyExists",
            FriendshipStatus.RequestAlreadyPending => "FriendRequest_AlreadyPending",
            FriendshipStatus.MissingRequestId or FriendshipStatus.RequestUnavailable =>
                "FriendRequestResponse_AlreadyProcessed",
            FriendshipStatus.UnauthorizedRequest => "FriendRequestResponse_Unauthorized",
            FriendshipStatus.FriendshipNotFound => "FriendRemoval_NotFound",
            FriendshipStatus.ServiceUnavailable => "Friendship_ServiceUnavailable",
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };
        ShowWarning(source, resourcePrefix + TitleSuffix, resourcePrefix + MessageSuffix);
    }

    internal void ShowFriendshipChangeFailure(DependencyObject source, FriendshipStatus status,
        string operationPrefix, params object[] messageArguments)
    {
        if (status is FriendshipStatus.InvalidSession or FriendshipStatus.MissingSessionToken
            or FriendshipStatus.SubmissionInProgress)
        {
            return;
        }
        string prefix = status switch
        {
            FriendshipStatus.ServiceUnavailable => operationPrefix + "_ServerConnectionFailed",
            FriendshipStatus.InvalidAccountId => operationPrefix + "_InvalidPlayer",
            FriendshipStatus.AccountUnavailable => operationPrefix == "FriendRequest"
                ? "FriendRequest_AccountNotAvailable" : "FriendRequestResponse_AccountNotAvailable",
            _ => string.Empty
        };
        if (prefix.Length == 0)
        {
            ShowFriendshipFailure(source, status);
            return;
        }
        ShowWarning(source, prefix + TitleSuffix, prefix + MessageSuffix, messageArguments);
    }

    internal void ShowAccountFailure(DependencyObject source, AccountStatus status)
    {
        string resourcePrefix = status switch
        {
            AccountStatus.MissingRequiredInformation =>
                "PasswordModification_MissingRequiredInformation",
            AccountStatus.PasswordMismatch => "PasswordModification_PasswordMismatch",
            AccountStatus.InvalidPassword => "Account_InvalidPassword",
            AccountStatus.IncorrectCurrentPassword =>
                "PasswordModification_CurrentPasswordIncorrect",
            AccountStatus.InvalidEmailFormat => "PasswordReset_InvalidEmail",
            AccountStatus.InvalidVerificationCode => "LoginScreen_InvalidCode",
            AccountStatus.ExpiredVerificationCode => "LoginScreen_ExpiredCode",
            AccountStatus.ActiveMatchInProgress => "AccountDeactivation_ActiveMatch",
            AccountStatus.InactiveAccount => "LoginScreen_AccountInactive",
            AccountStatus.MissingSessionToken or AccountStatus.InvalidSession =>
                "Account_SessionExpired",
            AccountStatus.ServiceUnavailable => "Account_ServiceUnavailable",
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };
        ShowWarning(source, resourcePrefix + TitleSuffix, resourcePrefix + MessageSuffix);
    }

    internal void ShowAccountChangeFailure(DependencyObject source, AccountStatus status,
        string operationPrefix)
    {
        if (status is AccountStatus.InvalidSession or AccountStatus.MissingSessionToken
            or AccountStatus.OperationDiscarded or AccountStatus.SubmissionInProgress)
        {
            return;
        }
        string messagePrefix = MapAccountChangePrefix(status, operationPrefix);
        if (messagePrefix.Length == 0)
        {
            ShowAccountFailure(source, status);
            return;
        }
        ShowWarning(source, messagePrefix + TitleSuffix, messagePrefix + MessageSuffix);
    }

    private static string MapAccountChangePrefix(AccountStatus status, string operationPrefix)
    {
        string messagePrefix = status switch
        {
            AccountStatus.MissingRequiredInformation =>
                operationPrefix + "_MissingRequiredInformation",
            AccountStatus.IncorrectCurrentPassword => operationPrefix + "_CurrentPasswordIncorrect",
            AccountStatus.ServiceUnavailable => operationPrefix + "_ServerConnectionFailed",
            AccountStatus.InactiveAccount => operationPrefix + "_AccountInactive",
            AccountStatus.InvalidPassword => "PasswordModification_InvalidPassword",
            _ => string.Empty
        };
        return messagePrefix;
    }

    internal void ShowJoinFailure(DependencyObject source, MatchStatus status, bool listedMatch)
    {
        bool unavailable = status is MatchStatus.InvalidMatchCode
            or MatchStatus.MatchCodeUnavailable or MatchStatus.MatchNotFound
            or MatchStatus.MatchNotWaiting or MatchStatus.InvalidMatchId;
        if (listedMatch && unavailable)
        {
            ShowWarning(source, "JoinMatch_NoLongerAvailableTitle",
                "JoinMatch_NoLongerAvailableMessage");
        }
        else
        {
            ShowLobbyFailure(source, status, "JoinMatch");
        }
    }

    internal void ShowLobbyFailure(DependencyObject source, MatchStatus status,
        string operationPrefix)
    {
        if (status is MatchStatus.InvalidSession or MatchStatus.SubmissionInProgress)
        {
            return;
        }
        string prefix = MapLobbyFailurePrefix(status, operationPrefix);
        ShowWarning(source, prefix + TitleSuffix, prefix + MessageSuffix);
    }

    private static string MapLobbyFailurePrefix(MatchStatus status, string operationPrefix)
    {
        string prefix = status switch
        {
            MatchStatus.ServiceUnavailable => operationPrefix + "_ServerConnectionFailed",
            MatchStatus.InvalidTurnDuration => "MatchCreation_InvalidTurnTime",
            MatchStatus.InvalidConfiguration => "Lobby_InvalidConfiguration",
            MatchStatus.InvalidMatchCode => "JoinMatch_InvalidMatchCode",
            MatchStatus.MatchCodeUnavailable => "JoinMatch_MatchCodeNotAvailable",
            MatchStatus.CannotJoinOwnMatch => "JoinMatch_CannotJoinOwnMatch",
            MatchStatus.MatchNotFound => "Lobby_MatchUnavailable",
            MatchStatus.InvalidMatchId => "Lobby_InvalidMatch",
            MatchStatus.MatchNotWaiting => operationPrefix + "_NotWaiting",
            MatchStatus.Unauthorized => operationPrefix + "_Unauthorized",
            MatchStatus.InactiveAccount => "Lobby_AccountInactive",
            MatchStatus.AccountUnavailable => "InviteMatch_AccountUnavailable",
            MatchStatus.FriendshipNotFound => "InviteMatch_FriendshipNotFound",
            MatchStatus.InvalidAccountId => "InviteMatch_InvalidAccountId",
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };
        return prefix;
    }

    internal bool TryChangePassword(DependencyObject source)
    {
        PasswordModificationDialogWindow dialog = new PasswordModificationDialogWindow(
            _localization,
            this,
            new AccountViewModel(ClientRuntime.AccountService, ClientRuntime.CurrentSession));
        ConfigureDialogOwner(dialog, source);

        return dialog.ShowDialog() == true;
    }

    internal bool TrySelectTurnDuration(DependencyObject source, int currentTurnTimeSeconds,
        out int selectedTurnTimeSeconds)
    {
        MatchSettingsDialogWindow dialog = new MatchSettingsDialogWindow(
            _localization,
            this,
            currentTurnTimeSeconds);
        ConfigureDialogOwner(dialog, source);

        bool confirmed = dialog.ShowDialog() == true;
        selectedTurnTimeSeconds = dialog.SelectedTurnTimeSeconds;
        return confirmed;
    }

    private void Show(DependencyObject source, LocalizedAlert alert)
    {
        ShowMessage(source, _localization[alert.TitleKey], alert.GetMessage(_localization));
    }

    internal static bool IsSessionEnding(Window dialog)
    {
        Window? owner = dialog;
        while (owner != null)
        {
            if (owner is MainWindow mainWindow)
            {
                return mainWindow.IsEndingSession;
            }
            owner = owner.Owner;
        }
        return false;
    }

    private static void ConfigureDialogOwner(Window dialog, DependencyObject? source)
    {
        Window? owner = source == null
            ? Application.Current?.MainWindow : Window.GetWindow(source);
        if (owner != null && owner.IsVisible && !ReferenceEquals(owner, dialog))
        {
            dialog.Owner = owner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
    }

    private readonly struct LocalizedAlert
    {
        internal LocalizedAlert(
            string titleKey,
            string messageKey,
            object[]? messageArguments = null)
        {
            TitleKey = titleKey;
            MessageKey = messageKey;
            MessageArguments = messageArguments ?? System.Array.Empty<object>();
        }

        internal string TitleKey { get; }

        internal string MessageKey { get; }

        internal object[] MessageArguments { get; }

        internal string GetMessage(LocalizationManager localization)
        {
            string message = localization[MessageKey];
            return MessageArguments.Length == 0
                ? message
                : string.Format(message, MessageArguments);
        }
    }
}
