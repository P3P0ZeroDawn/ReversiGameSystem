using System;
using System.Globalization;

namespace ReversiGameSystem.Server.Application.Common;

public static class LogTimestampFormatter
{
    private const string TimestampFormat = "yyyy-MM-dd HH:mm:ss.fffffff";

    public static string Format(DateTimeOffset timestamp)
    {
        TimeZoneInfo zone = TimeZoneInfo.Local;
        string zoneName = zone.IsDaylightSavingTime(timestamp.UtcDateTime)
            ? zone.DaylightName : zone.StandardName;
        return timestamp.ToLocalTime().ToString(TimestampFormat, CultureInfo.InvariantCulture)
            + " (" + zoneName + ")";
    }
}
