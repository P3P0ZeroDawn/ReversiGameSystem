using System.Data;
using System.Data.Entity;
using System.Linq;
using ReversiGameSystem.Server.Application.Preferences;
using ReversiGameSystem.Server.Persistence.Model;

namespace ReversiGameSystem.Server.Persistence.Preferences;

public sealed class PreferencesRepository : IPreferencesRepository
{
    private const string ActiveAccountStatus = "ACTIVE";
    private const string DefaultLocale = "en-US";
    private const string DefaultPieceStyle = "STANDARD";

    public PreferencesAccess ReadPreferences(long accountId)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        PlayerPreferences? preferences = context.Account
            .AsNoTracking()
            .Where(account => account.accountId == accountId
                && account.statusCode == ActiveAccountStatus)
            .Select(account => new PlayerPreferences
            {
                PreferredLocaleCode = account.AccountSettings.preferredLocaleCode ?? DefaultLocale,
                TimeZoneId = account.AccountSettings.timeZoneId,
                PieceStyleCode = account.AccountSettings.pieceStyleCode ?? DefaultPieceStyle,
                UseCustomBoardBackground = account.AccountSettings != null
                    && account.AccountSettings.useCustomBoardBackground,
                BoardBackgroundReference = account.AccountSettings == null
                    ? string.Empty
                    : account.AccountSettings.boardBackgroundUri ?? string.Empty
            }).SingleOrDefault();
        PreferencesAccess access;
        if (preferences == null)
        {
            access = new PreferencesAccess(PreferencesStatus.InactiveAccount);
        }
        else
        {
            access = new PreferencesAccess(preferences);
        }
        return access;
    }

    public PreferencesStatus SavePreferences(long accountId, PlayerPreferences preferences)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        using DbContextTransaction transaction = context.Database.BeginTransaction(
            IsolationLevel.Serializable);
        PreferencesStatus status = PreferencesStatus.InactiveAccount;
        if (IsActive(context, accountId))
        {
            AccountSettings settings = EnsureSettings(context, accountId);
            settings.preferredLocaleCode = preferences.PreferredLocaleCode;
            settings.timeZoneId = preferences.TimeZoneId;
            settings.pieceStyleCode = preferences.PieceStyleCode;
            settings.useCustomBoardBackground = preferences.UseCustomBoardBackground;
            context.SaveChanges();
            transaction.Commit();
            status = PreferencesStatus.Success;
        }
        return status;
    }

    public PreferencesStatus SetBoardBackground(long accountId, string imageReference)
    {
        using ReversiGameSystemEntities context = new ReversiGameSystemEntities();
        using DbContextTransaction transaction = context.Database.BeginTransaction(
            IsolationLevel.Serializable);
        PreferencesStatus status = PreferencesStatus.InactiveAccount;
        if (IsActive(context, accountId))
        {
            AccountSettings settings = EnsureSettings(context, accountId);
            settings.boardBackgroundUri = imageReference;
            settings.useCustomBoardBackground = true;
            context.SaveChanges();
            transaction.Commit();
            status = PreferencesStatus.Success;
        }
        return status;
    }

    private static bool IsActive(ReversiGameSystemEntities context, long accountId)
    {
        return context.Account.Any(account =>
            account.accountId == accountId && account.statusCode == ActiveAccountStatus);
    }

    private static AccountSettings EnsureSettings(
        ReversiGameSystemEntities context,
        long accountId)
    {
        AccountSettings? settings = context.AccountSettings
            .SingleOrDefault(candidate => candidate.accountId == accountId);
        if (settings == null)
        {
            settings = new AccountSettings
            {
                accountId = accountId,
                preferredLocaleCode = DefaultLocale,
                pieceStyleCode = DefaultPieceStyle,
                useCustomBoardBackground = false
            };
            context.AccountSettings.Add(settings);
        }
        return settings;
    }
}
