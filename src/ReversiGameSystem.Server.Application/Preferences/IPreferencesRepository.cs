namespace ReversiGameSystem.Server.Application.Preferences;

public interface IPreferencesRepository
{
    public PreferencesAccess ReadPreferences(long accountId);
    public PreferencesStatus SavePreferences(long accountId, PlayerPreferences preferences);
    public PreferencesStatus SetBoardBackground(long accountId, string imageReference);
}
