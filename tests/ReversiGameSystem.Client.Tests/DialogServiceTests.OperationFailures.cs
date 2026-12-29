using System;
using System.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Accounts;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class DialogServiceTests
{
    private const string AffectedPlayer = "Opponent";

    [TestMethod]
    [DataRow("es-MX", "PasswordModification")]
    [DataRow("en-US", "PasswordModification")]
    [DataRow("es-MX", "AccountDeactivation")]
    [DataRow("en-US", "AccountDeactivation")]
    public void ShowAccountChangeFailure_ConnectionLost_IdentifiesOperation(
        string cultureName, string operationPrefix)
    {
        void ShowFailure(DialogService service, Window owner)
        {
            service.ShowAccountChangeFailure(owner, AccountStatus.ServiceUnavailable,
                operationPrefix);
        }
        VerifyOperationFailure(cultureName, operationPrefix, ShowFailure);
    }

    [TestMethod]
    [DataRow("es-MX", "FriendRequest")]
    [DataRow("en-US", "FriendRequest")]
    [DataRow("es-MX", "FriendRequestResponse")]
    [DataRow("en-US", "FriendRequestResponse")]
    [DataRow("es-MX", "FriendRemoval")]
    [DataRow("en-US", "FriendRemoval")]
    public void ShowFriendshipChangeFailure_ConnectionLost_IdentifiesOperation(
        string cultureName, string operationPrefix)
    {
        void ShowFailure(DialogService service, Window owner)
        {
            service.ShowFriendshipChangeFailure(owner, FriendshipStatus.ServiceUnavailable,
                operationPrefix, AffectedPlayer);
        }
        VerifyOperationFailure(cultureName, operationPrefix, ShowFailure);
    }

    private static void VerifyOperationFailure(string cultureName, string operationPrefix,
        Action<DialogService, Window> showFailure)
    {
        void VerifyMessage()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            localization.TrySetCulture(cultureName);
            DialogService service = new DialogService(localization);
            Window owner = new Window();
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            try
            {
                void ShowFailure()
                {
                    showFailure(service, owner);
                }
                dialogs.Perform(ShowFailure, () => dialogs.MessageCount == 1);

                string expected = string.Format(
                    localization[operationPrefix + "_ServerConnectionFailedMessage"],
                    AffectedPlayer);
                Assert.AreEqual(expected, dialogs.LastMessage);
            }
            finally
            {
                owner.Close();
                localization.TrySetCulture(previousCulture);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyMessage);
    }
}
