using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Features.Preferences;
using ReversiGameSystem.Preferences;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class SettingsViewModelTests
{
    [TestMethod]
    public async Task SaveLocalTimeZone_MissingStoredZone_SavesComputerZone()
    {
        PreferencesClientFake client = new PreferencesClientFake();
        SettingsViewModel model = new SettingsViewModel(client, CreateSession());
        await model.LoadPreferences();

        await model.SaveLocalTimeZone();

        Assert.AreEqual(TimeZoneInfo.Local.Id, client.Preferences.TimeZoneId);
    }

    [TestMethod]
    public async Task SaveLocalTimeZone_StoredZoneMatches_SkipsWrite()
    {
        PreferencesClientFake client = new PreferencesClientFake();
        client.Preferences.TimeZoneId = TimeZoneInfo.Local.Id;
        SettingsViewModel model = new SettingsViewModel(client, CreateSession());
        await model.LoadPreferences();

        await model.SaveLocalTimeZone();

        Assert.AreEqual(0, client.WriteCalls);
    }

    [TestMethod]
    public async Task SaveLocalTimeZone_ChangedZone_PreservesOtherPreferences()
    {
        PreferencesClientFake client = new PreferencesClientFake();
        client.Preferences.PreferredLocaleCode = "es-MX";
        client.Preferences.PieceStyleCode = PlayerPreferences.ProfilePicturesPieceStyle;
        client.Preferences.UseCustomBoardBackground = true;
        SettingsViewModel model = new SettingsViewModel(client, CreateSession());
        await model.LoadPreferences();

        await model.SaveLocalTimeZone();

        Assert.AreEqual((Locale: "es-MX", Style: PlayerPreferences.ProfilePicturesPieceStyle,
                CustomBackground: true),
            (Locale: client.Preferences.PreferredLocaleCode,
                Style: client.Preferences.PieceStyleCode,
                CustomBackground: client.Preferences.UseCustomBoardBackground));
    }

    [TestMethod]
    public async Task SaveLocalTimeZone_SaveUnavailable_KeepsConfirmedZone()
    {
        PreferencesClientFake client = new PreferencesClientFake
        {
            WriteStatus = PreferencesStatus.ServiceUnavailable
        };
        SettingsViewModel model = new SettingsViewModel(client, CreateSession());
        await model.LoadPreferences();
        string? originalZone = client.Preferences.TimeZoneId;

        await model.SaveLocalTimeZone();

        Assert.AreEqual(originalZone, client.Preferences.TimeZoneId);
    }

    [TestMethod]
    public async Task SaveLocalTimeZone_RetryAfterUnavailable_SavesComputerZone()
    {
        PreferencesClientFake client = new PreferencesClientFake
        {
            WriteStatus = PreferencesStatus.ServiceUnavailable
        };
        SettingsViewModel model = new SettingsViewModel(client, CreateSession());
        await model.LoadPreferences();
        await model.SaveLocalTimeZone();
        client.WriteStatus = PreferencesStatus.Success;

        await model.SaveLocalTimeZone();

        Assert.AreEqual(TimeZoneInfo.Local.Id, client.Preferences.TimeZoneId);
    }
}
