using System.Data.Entity;
using System.Linq;
using ReversiGameSystem.Server.Domain.Accounts;

namespace ReversiGameSystem.Server.Persistence.Model;

public partial class ReversiGameSystemEntities
{
    private const string RequiredSpanishLocaleCode = "es-MX";
    private static readonly string[] RequiredModerationRules =
    {
        "OFFENSIVE_LANGUAGE",
        "HARASSMENT"
    };

    private static void ValidateStartupSchema(ReversiGameSystemEntities context)
    {
        CheckMappedRead(context.Account);
        CheckMappedRead(context.AccountSettings);
        CheckMappedRead(context.ChatMessage);
        CheckMappedRead(context.ChatMute);
        CheckMappedRead(context.ChatViolation);
        CheckMappedRead(context.Friendship);
        CheckMappedRead(context.GameMatch);
        CheckMappedRead(context.GameMove);
        CheckMappedRead(context.MatchParticipant);
        CheckMappedRead(context.ModerationPattern);
        CheckMappedRead(context.ModerationRule);
        CheckMappedRead(context.SupportedLocale);
        CheckMappedRead(context.VerificationCode);
    }

    private static void CheckMappedRead<TEntity>(DbSet<TEntity> entities) where TEntity : class
    {
        _ = entities.AsNoTracking().Take(1).ToList();
    }

    private static void ValidateStartupCatalogs(ReversiGameSystemEntities context)
    {
        string[] requiredLocales = { LocalePolicy.DefaultLocaleCode, RequiredSpanishLocaleCode };
        SupportedLocale[] locales = context.SupportedLocale.AsNoTracking()
            .Where(locale => locale.isEnabled && requiredLocales.Contains(locale.localeCode))
            .ToArray();
        ModerationRule[] rules = context.ModerationRule.AsNoTracking()
            .Where(rule => rule.isEnabled && RequiredModerationRules.Contains(rule.ruleCode))
            .ToArray();
        ModerationPattern[] patterns = context.ModerationPattern.AsNoTracking()
            .Where(pattern => pattern.isEnabled
                && RequiredModerationRules.Contains(pattern.ruleCode)
                && requiredLocales.Contains(pattern.localeCode))
            .ToArray();
        foreach (string localeCode in requiredLocales)
        {
            if (!locales.Any(locale => locale.localeCode == localeCode))
            {
                throw new DatabaseStartupCatalogException(
                    $"Startup requires an enabled language catalog entry. Locale: {localeCode}.");
            }

            ValidateModerationCatalogs(localeCode, rules, patterns);
        }
    }

    private static void ValidateModerationCatalogs(
        string localeCode,
        ModerationRule[] rules,
        ModerationPattern[] patterns)
    {
        foreach (string ruleCode in RequiredModerationRules)
        {
            if (!rules.Any(rule => rule.ruleCode == ruleCode))
            {
                throw new DatabaseStartupCatalogException(
                    $"Startup requires an enabled moderation rule. Rule: {ruleCode}.");
            }

            if (!patterns.Any(pattern => pattern.ruleCode == ruleCode
                && pattern.localeCode == localeCode
                && !string.IsNullOrWhiteSpace(pattern.patternValue)))
            {
                throw new DatabaseStartupCatalogException(
                    "Startup requires an active moderation pattern. "
                        + $"Rule: {ruleCode}. Locale: {localeCode}.");
            }
        }
    }
}
