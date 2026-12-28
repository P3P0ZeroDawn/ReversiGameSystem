using System;
using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Localization;
using TimeZoneNames;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class LocalDateTimeFormatterTests
{
    [TestMethod]
    [DataRow("es-MX", "dd/MM/yyyy hh:mm:ss tt")]
    [DataRow("en-US", "MM/dd/yyyy hh:mm:ss tt")]
    public void Format_SelectedCulture_ShowsLocalizedDateAndZone(string locale, string format)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo(locale);
        DateTime utcTime = new DateTime(2026, 12, 27, 22, 15, 30, DateTimeKind.Utc);
        DateTime localTime = utcTime.ToLocalTime();
        TimeZoneInfo zone = TimeZoneInfo.Local;
        TimeZoneValues localizedNames = TZNames.GetNamesForTimeZone(
            zone.Id, culture.Name);
        string zoneName = (zone.IsDaylightSavingTime(localTime)
            ? localizedNames.Daylight : localizedNames.Standard)
            ?? localizedNames.Generic ?? zone.Id;
        string expected = localTime.ToString(format, CultureInfo.InvariantCulture)
            + " (" + zoneName + ")";

        string actual = LocalDateTimeFormatter.Format(utcTime, culture);

        Assert.AreEqual(expected, actual);
    }
}
