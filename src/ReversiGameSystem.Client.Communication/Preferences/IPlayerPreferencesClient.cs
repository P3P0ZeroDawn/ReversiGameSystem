using System.Threading.Tasks;
using ReversiGameSystem.Profiles;

namespace ReversiGameSystem.Preferences;

internal interface IPlayerPreferencesClient
{
    public bool HasPreferences { get; }
    public bool HasBoardBackground { get; }
    public Task<PreferencesStatus> LoadPreferences(string sessionToken);
    public PlayerPreferences ReadPreferences();
    public Task<PreferencesStatus> UpdatePreferences(
        string sessionToken, PlayerPreferences preferences);
    public Task<PreferencesStatus> LoadBoardBackground(string sessionToken);
    public PlayerImageContent ReadBoardBackground();
    public Task<PreferencesStatus> ChangeBoardBackground(
        string sessionToken, PlayerImageContent image);
    public Task<PreferencesStatus> ChangeLanguage(string sessionToken, string localeCode);
    public void DiscardSession();
}
