using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Preferences;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.PreferencesApplicationServiceTests;

[TestClass]
[TestCategory("Unit")]
public sealed class StoredLocaleTests : PreferencesApplicationServiceTestBase
{
    [TestMethod]
    [DataRow(null, "en-US")]
    [DataRow("", "en-US")]
    [DataRow(" ", "en-US")]
    [DataRow("fr-FR", "en-US")]
    [DataRow("en-US", "en-US")]
    [DataRow("es-MX", "es-MX")]
    public void GetPreferences_StoredLocale_ReturnsEffectiveLocale(
        string? storedLocale, string expectedLocale)
    {
        Repository.StoredPreferences.PreferredLocaleCode = storedLocale!;

        PreferencesAccess access = Service.GetPreferences(Session.SessionToken);

        Assert.AreEqual(expectedLocale, access.Preferences.PreferredLocaleCode);
    }

    [TestMethod]
    public void GetPreferences_UnsupportedLocale_DoesNotChangeStoredLocale()
    {
        const string storedLocale = "fr-FR";
        Repository.StoredPreferences.PreferredLocaleCode = storedLocale;

        Service.GetPreferences(Session.SessionToken);

        Assert.AreEqual(storedLocale, Repository.StoredPreferences.PreferredLocaleCode);
    }

    [TestMethod]
    public void GetPreferences_UnsupportedLocale_DoesNotSavePreferences()
    {
        const int expectedWriteCount = 0;
        Repository.StoredPreferences.PreferredLocaleCode = "fr-FR";

        Service.GetPreferences(Session.SessionToken);

        Assert.AreEqual(expectedWriteCount, Repository.WriteCount);
    }

    [TestMethod]
    public void GetPreferences_UnsupportedLocale_PreservesOtherPreferences()
    {
        PlayerPreferences storedPreferences = Repository.StoredPreferences;
        storedPreferences.PreferredLocaleCode = "fr-FR";
        storedPreferences.PieceStyleCode = "PROFILE_PICTURES";
        storedPreferences.TimeZoneId = "UTC";
        storedPreferences.UseCustomBoardBackground = true;
        storedPreferences.BoardBackgroundReference = "background.jpg";

        PlayerPreferences effectivePreferences =
            Service.GetPreferences(Session.SessionToken).Preferences;

        Assert.AreEqual(storedPreferences.PieceStyleCode, effectivePreferences.PieceStyleCode);
        Assert.AreEqual(storedPreferences.TimeZoneId, effectivePreferences.TimeZoneId);
        Assert.AreEqual(storedPreferences.UseCustomBoardBackground,
            effectivePreferences.UseCustomBoardBackground);
        Assert.AreEqual(storedPreferences.BoardBackgroundReference,
            effectivePreferences.BoardBackgroundReference);
    }

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("es-MX")]
    public void UpdatePreferences_AfterLocaleFallback_PersistsConfirmedLocale(
        string confirmedLocale)
    {
        Repository.StoredPreferences.PreferredLocaleCode = "fr-FR";
        PreferencesAccess access = Service.GetPreferences(Session.SessionToken);
        access.Preferences.PreferredLocaleCode = confirmedLocale;

        Service.UpdatePreferences(Session.SessionToken, access.Preferences);

        Assert.AreEqual(confirmedLocale, Repository.StoredPreferences.PreferredLocaleCode);
    }

    [TestMethod]
    public void GetPreferences_UnsupportedLocale_LogsSafeAccountDiagnostic()
    {
        RecordingLogger<PreferencesApplicationService> logger =
            new RecordingLogger<PreferencesApplicationService>();
        PreferencesApplicationService service =
            new PreferencesApplicationService(Sessions, Repository, Images, logger);
        Repository.StoredPreferences.PreferredLocaleCode = "invalid-private-value";
        string expectedMessage =
            "The stored preferences language is unsupported. AccountId: " + Session.AccountId
                + ". Field: PreferredLocaleCode. EffectiveLocale: en-US.";

        service.GetPreferences(Session.SessionToken);

        Assert.AreEqual(expectedMessage, logger.Entries[0].Message);
    }
}
