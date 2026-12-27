using System;
using System.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class DialogServiceTests
{
    [TestMethod]
    [DataRow("es-MX", "MatchCreation")]
    [DataRow("en-US", "MatchCreation")]
    [DataRow("es-MX", "JoinMatch")]
    [DataRow("en-US", "JoinMatch")]
    [DataRow("es-MX", "MatchSettings")]
    [DataRow("en-US", "MatchSettings")]
    [DataRow("es-MX", "MatchCancellation")]
    [DataRow("en-US", "MatchCancellation")]
    [DataRow("es-MX", "SystemMatch")]
    [DataRow("en-US", "SystemMatch")]
    [DataRow("es-MX", "InviteMatch")]
    [DataRow("en-US", "InviteMatch")]
    public void ShowLobbyFailure_ConnectionFailure_UsesTheAffectedOperation(
        string cultureName, string operationPrefix)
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
                dialogs.Perform(ShowFailure, () => dialogs.MessageCount == 1);

                Assert.AreEqual(localization[operationPrefix + "_ServerConnectionFailedMessage"],
                    dialogs.LastMessage);
            }
            finally
            {
                owner.Close();
                localization.TrySetCulture(previousCulture);
            }
            void ShowFailure()
            {
                service.ShowLobbyFailure(owner, MatchStatus.ServiceUnavailable,
                    operationPrefix);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyMessage);
    }

    [TestMethod]
    [DataRow(nameof(MatchStatus.InvalidSession))]
    [DataRow(nameof(MatchStatus.SubmissionInProgress))]
    public void ShowLobbyFailure_SessionOrSubmissionHandledElsewhere_DoesNotOpenAnAlert(
        string statusName)
    {
        void VerifyNoAlert()
        {
            DialogService service = new DialogService(LocalizationManager.Instance);
            MatchStatus status = (MatchStatus)Enum.Parse(typeof(MatchStatus), statusName);
            Window owner = new Window();
            int previousWindows = Application.Current.Windows.Count;
            try
            {
                service.ShowLobbyFailure(owner, status, "MatchSettings");

                Assert.AreEqual(previousWindows, Application.Current.Windows.Count);
            }
            finally
            {
                owner.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyNoAlert);
    }
}
