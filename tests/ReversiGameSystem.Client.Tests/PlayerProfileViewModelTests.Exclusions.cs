using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Features.Profiles;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class PlayerProfileViewModelTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Profile_ExcludedMatches_ShowsOneAlert(bool imageFailure)
    {
        (int Notices, string Message) observed = ObserveProfileExclusion(imageFailure);

        Assert.AreEqual(1, observed.Notices);
    }

    [TestMethod]
    public void Profile_ExcludedMatchesAndImageFailure_IncludesStatisticsWarning()
    {
        CultureInfo culture = CultureInfo.GetCultureInfo("en-US");
        const string CombinedMessageKey =
            "AccountInformation_PictureAndStatisticsFailureMessage";
        string template = Properties.Resources.ResourceManager.GetString(
            CombinedMessageKey, culture)!;
        string imageMessage = Properties.Resources.ResourceManager.GetString(
            "AccountInformation_PictureLoadFailureMessage", culture)!;
        string expected = string.Format(culture, template, imageMessage);

        (int Notices, string Message) observed = ObserveProfileExclusion(imageFailure: true);

        Assert.AreEqual(expected, observed.Message);
    }

    [TestMethod]
    public async Task LoadProfile_PartialStatistics_ReportsExclusions()
    {
        using ProfileHost host = new ProfileHost();
        host.HasExcludedMatches = true;
        PlayerProfileViewModel model = new PlayerProfileViewModel(host.Profiles, CreateSession());
        try
        {
            await model.LoadProfile();

            Assert.IsTrue(model.HasExcludedMatches);
        }
        finally
        {
            model.CloseProfile();
        }
    }

    [TestMethod]
    public async Task LoadProfile_CleanResponseAfterPartial_ClearsExclusions()
    {
        using ProfileHost host = new ProfileHost();
        host.HasExcludedMatches = true;
        PlayerProfileViewModel model = new PlayerProfileViewModel(host.Profiles, CreateSession());
        try
        {
            await model.LoadProfile();
            host.HasExcludedMatches = false;

            await model.LoadProfile();

            Assert.IsFalse(model.HasExcludedMatches);
        }
        finally
        {
            model.CloseProfile();
        }
    }

    private static (int Notices, string Message) ObserveProfileExclusion(bool imageFailure)
    {
        (int Notices, string Message) observed = (0, string.Empty);
        void VerifyNotice()
        {
            string previousCulture = LocalizationManager.Instance.CultureName;
            LocalizationManager.Instance.TrySetCulture("en-US");
            using ProfileHost host = new ProfileHost
            {
                HasExcludedMatches = true,
                FailImage = imageFailure
            };
            if (imageFailure)
            {
                host.UpdateProfileImage(Token, new Proxy.ImageContent());
            }
            ClientSession session = ClientRuntime.CurrentSession;
            session.StartAuthenticated(new AuthenticatedAccountSession(Token, OwnAccountId,
                "Local", "local@example.test", "en-US", DateTime.MaxValue));
            PlayerProfileViewModel profile = new PlayerProfileViewModel(host.Profiles, session);
            AccountViewModel account = new AccountViewModel(ClientRuntime.AccountService, session);
            AccountInformationPage page = new AccountInformationPage(profile, account);
            Window window = new Window { Content = page, ShowInTaskbar = false };
            using ModalDialogDriver dialogs = new ModalDialogDriver(dialog => dialog.Close());
            try
            {
                dialogs.Perform(window.Show, () => !profile.IsBusy && dialogs.MessageCount > 0);
                observed = (dialogs.MessageCount, dialogs.LastMessage);
            }
            finally
            {
                window.Close();
                session.Clear();
                LocalizationManager.Instance.TrySetCulture(previousCulture);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyNotice);
        return observed;
    }
}
