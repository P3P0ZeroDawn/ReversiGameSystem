using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Features.Friendships;
using ReversiGameSystem.Features.Profiles;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class PlayerProfileViewModelTests
{
    [TestMethod]
    [DataRow(false, "es-MX", "FriendRequest_ServerConnectionFailedMessage")]
    [DataRow(false, "en-US", "FriendRequest_ServerConnectionFailedMessage")]
    [DataRow(true, "es-MX", "FriendRequest_PersistenceErrorMessage")]
    [DataRow(true, "en-US", "FriendRequest_PersistenceErrorMessage")]
    public void PublicProfile_SendRequestFailure_ShowsSpecificMessage(
        bool invalidReply, string cultureName, string messageKey)
    {
        void VerifyRequest()
        {
            using ProfileHost host = new ProfileHost();
            ClientSession session = ClientRuntime.CurrentSession;
            session.StartAuthenticated(new AuthenticatedAccountSession(
                Token, OwnAccountId, "Local", "local@example.test", "en-US", DateTime.MaxValue));
            PlayerProfileViewModel profile = new PlayerProfileViewModel(
                host.Profiles, session, OtherAccountId);
            FriendshipViewModelTests.FriendshipClientStub client =
                new FriendshipViewModelTests.FriendshipClientStub
                {
                    Operation = invalidReply
                        ? Task.FromException<FriendshipStatus>(
                            new InvalidDataException("Invalid remote request response."))
                        : Task.FromResult(FriendshipStatus.ServiceUnavailable)
                };
            FriendshipViewModel friends = new FriendshipViewModel(client, session);
            AccountInformationPage page = new AccountInformationPage(
                new PlayerAccount(OtherAccountId, "Other", false),
                AccountInformationReturnTarget.AddFriends, profile, friends);
            Window window = new Window { Content = page, ShowInTaskbar = false };
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            try
            {
                localization.CultureName = cultureName;
                using (ModalDialogDriver loading = new ModalDialogDriver(input => input.Close()))
                {
                    loading.Perform(window.Show, () => profile.IsReady && !profile.IsBusy);
                }
                Button send = (Button)page.FindName("sendFriendRequestButton");

                dialogs.Submit(send, () => page.IsEnabled);

                Assert.AreEqual(localization[messageKey], dialogs.LastMessage);
            }
            finally
            {
                window.Close();
                profile.CloseProfile();
                session.Clear();
                localization.CultureName = previousCulture;
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyRequest);
    }
}
