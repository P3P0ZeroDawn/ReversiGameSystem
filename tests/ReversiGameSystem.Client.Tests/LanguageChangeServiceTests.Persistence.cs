using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Preferences;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class LanguageChangeServiceTests
{
    private const long LanguageAccountId = 1;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ConfirmSelection_SaveFails_AppliesSelectedLanguageLocally(bool serverFailure)
    {
        VerifyLocalLanguageChange(serverFailure, (localization, _) =>
            Assert.AreEqual("es-MX", localization.CultureName));
    }

    [TestMethod]
    [DataRow(false, "LanguageSettings_LocalOnlyConnectionMessage")]
    [DataRow(true, "LanguageSettings_LocalOnlyMessage")]
    public void ConfirmSelection_SaveFails_ExplainsLanguageMayNotBeRemembered(
        bool serverFailure, string messageKey)
    {
        VerifyLocalLanguageChange(serverFailure, (localization, message) =>
            Assert.AreEqual(localization[messageKey], message));
    }

    private static void VerifyLocalLanguageChange(bool serverFailure,
        Action<LocalizationManager, string> verify)
    {
        void VerifyScreen()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            ClientSession session = ClientRuntime.CurrentSession;
            session.StartAuthenticated(new AuthenticatedAccountSession(
                "language-local-test", LanguageAccountId, "Player", "player@example.test", "en-US",
                DateTime.MaxValue));
            try
            {
                localization.CultureName = "en-US";
                ComboBox selector = new ComboBox();
                selector.Items.Add("en-US");
                selector.Items.Add("es-MX");
                selector.SelectedItem = "es-MX";
                Task? operation = null;
                using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close())
                {
                    RespondToChoice = ConfirmChange
                };
                void ChangeLanguage()
                {
                    operation = LanguageChangeService.ConfirmSelection(selector, SaveLanguage);
                }

                dialogs.Perform(ChangeLanguage, () => operation?.IsCompleted == true);
                operation?.GetAwaiter().GetResult();

                verify(localization, dialogs.LastMessage);
            }
            finally
            {
                session.Clear();
                localization.CultureName = previousCulture;
            }
        }
        Task<PreferencesStatus> SaveLanguage(string _)
        {
            if (serverFailure)
            {
                return Task.FromException<PreferencesStatus>(
                    new FaultException<ServerProxy.ServiceFault>(new ServerProxy.ServiceFault()));
            }
            return Task.FromResult(PreferencesStatus.ServiceUnavailable);
        }
        void ConfirmChange(Window dialog)
        {
            ((Button)dialog.FindName("confirmButton"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        WpfTestApplication.Current.VerifyScreen(VerifyScreen);
    }
}
