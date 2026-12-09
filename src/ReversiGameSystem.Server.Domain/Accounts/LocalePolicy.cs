namespace ReversiGameSystem.Server.Domain.Accounts;

public static class LocalePolicy
{
    public const string DefaultLocaleCode = "en-US";
    private const string SpanishLocaleCode = "es-MX";

    public static bool IsSupported(string? localeCode)
    {
        bool isSupported = localeCode == DefaultLocaleCode || localeCode == SpanishLocaleCode;
        return isSupported;
    }

    public static string GetEffectiveLocale(string? localeCode)
    {
        string effectiveLocale = localeCode ?? DefaultLocaleCode;
        if (!IsSupported(effectiveLocale))
        {
            effectiveLocale = DefaultLocaleCode;
        }

        return effectiveLocale;
    }
}
