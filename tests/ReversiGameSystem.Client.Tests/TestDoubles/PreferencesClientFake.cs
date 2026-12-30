using System;
using System.Threading.Tasks;
using ReversiGameSystem.Preferences;
using ReversiGameSystem.Profiles;

namespace ReversiGameSystem.Client.Tests.TestDoubles;

internal sealed class PreferencesClientFake : IPlayerPreferencesClient
{
    public bool HasPreferences { get; internal set; }
    internal PlayerPreferences Preferences { get; set; } = new PlayerPreferences();

    internal PreferencesStatus WriteStatus { get; set; } = PreferencesStatus.Success;
    internal PreferencesStatus BackgroundStatus { get; set; } = PreferencesStatus.Success;

    internal Task<PreferencesStatus>? PendingLoad { get; set; }

    internal Task<PreferencesStatus>? PendingWrite { get; set; }

    internal PlayerImageContent? UploadReadback { get; set; }

    internal PlayerImageContent? Background { get; set; }

    internal Exception? BackgroundFailure { get; set; }

    internal int BackgroundLoadCalls { get; private set; }

    internal Exception? WriteFailure { get; set; }

    internal bool ThrowOnWrite { get; set; }

    internal int Calls { get; set; }

    internal int WriteCalls { get; set; }

    internal int ReadCalls { get; set; }

    public bool HasBoardBackground
    {
        get
        {
            return Background != null;
        }
    }

    public async Task<PreferencesStatus> LoadPreferences(string sessionToken)
    {
        Calls++;
        PreferencesStatus status = await (PendingLoad
            ?? Task.FromResult(PreferencesStatus.Success));
        if (status == PreferencesStatus.Success)
        {
            HasPreferences = true;
        }
        return status;
    }

    public PlayerPreferences ReadPreferences()
    {
        ReadCalls++;
        return new PlayerPreferences
        {
            PreferredLocaleCode = Preferences.PreferredLocaleCode,
            TimeZoneId = Preferences.TimeZoneId,
            PieceStyleCode = Preferences.PieceStyleCode,
            UseCustomBoardBackground = Preferences.UseCustomBoardBackground
        };
    }

    public Task<PreferencesStatus> UpdatePreferences(string sessionToken,
        PlayerPreferences preferences)
    {
        Calls++;
        WriteCalls++;
        if (ThrowOnWrite)
        {
            throw new InvalidOperationException("Unexpected write failure.");
        }
        if (WriteFailure != null)
        {
            return Task.FromException<PreferencesStatus>(WriteFailure);
        }
        if (WriteStatus == PreferencesStatus.Success)
        {
            Preferences = preferences;
        }
        return PendingWrite ?? Task.FromResult(WriteStatus);
    }

    public Task<PreferencesStatus> LoadBoardBackground(string sessionToken)
    {
        Calls++;
        BackgroundLoadCalls++;
        return BackgroundFailure == null ? Task.FromResult(BackgroundStatus)
            : Task.FromException<PreferencesStatus>(BackgroundFailure);
    }

    public PlayerImageContent ReadBoardBackground()
    {
        ReadCalls++;
        return Background ?? throw new InvalidOperationException("No confirmed background.");
    }

    public Task<PreferencesStatus> ChangeBoardBackground(string sessionToken,
        PlayerImageContent image)
    {
        Calls++;
        WriteCalls++;
        if (WriteFailure != null)
        {
            return Task.FromException<PreferencesStatus>(WriteFailure);
        }
        if (WriteStatus == PreferencesStatus.Success)
        {
            Background = UploadReadback ?? image;
            Preferences.UseCustomBoardBackground = true;
        }
        return Task.FromResult(WriteStatus);
    }

    public Task<PreferencesStatus> ChangeLanguage(string sessionToken, string localeCode)
    {
        Calls++;
        WriteCalls++;
        if (WriteFailure != null)
        {
            return Task.FromException<PreferencesStatus>(WriteFailure);
        }
        if (WriteStatus == PreferencesStatus.Success)
        {
            Preferences.PreferredLocaleCode = localeCode;
        }
        return Task.FromResult(WriteStatus);
    }

    public void DiscardSession()
    {
        HasPreferences = false;
        Background = null;
        Preferences = new PlayerPreferences();
    }
}
