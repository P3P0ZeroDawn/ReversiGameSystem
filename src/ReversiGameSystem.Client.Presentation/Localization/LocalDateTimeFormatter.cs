using System;
using System.Globalization;
using ReversiGameSystem.Properties;
using TimeZoneNames;

namespace ReversiGameSystem.Localization;

internal static class LocalDateTimeFormatter
{
    private const string DateTimeFormatKey = "Common_LocalDateTimeFormat";

    internal static string Format(DateTime utcTime, CultureInfo culture)
    {
        DateTime localTime = utcTime.ToLocalTime();
        TimeZoneInfo zone = TimeZoneInfo.Local;
        TimeZoneValues localizedNames = TZNames.GetNamesForTimeZone(
            zone.Id, culture.Name);
        string zoneName = (zone.IsDaylightSavingTime(localTime)
            ? localizedNames.Daylight : localizedNames.Standard)
            ?? localizedNames.Generic ?? zone.Id;
        string format = Resources.ResourceManager.GetString(DateTimeFormatKey, culture)
            ?? throw new InvalidOperationException("The localized date format is missing.");
        return localTime.ToString(format, CultureInfo.InvariantCulture) + " (" + zoneName + ")";
    }
}
