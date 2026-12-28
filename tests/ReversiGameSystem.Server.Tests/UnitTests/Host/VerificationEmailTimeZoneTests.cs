using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Persistence.Mail;

namespace ReversiGameSystem.Server.Tests.UnitTests.Host;

[TestClass]
[TestCategory("Unit")]
public sealed class VerificationEmailTimeZoneTests
{
    private const string ExpirationUtc = "2026-09-26T12:05:00.0000000Z";
    private const string StoredTimeZone = "Central Standard Time (Mexico)";
    private const string Code = "123456";
    private const string LifetimeMinutes = "5";

    [TestMethod]
    [DataRow("es-MX", "Este código vence el 26/09/2026 06:05:00 AM",
        "hora estándar central")]
    [DataRow("en-US", "This code expires at 09/26/2026 06:05:00 AM",
        "Central Standard Time")]
    public void Render_LoginWithTimeZone_ShowsLocalExpiration(
        string locale, string expectedText, string expectedZoneName)
    {
        HtmlEmailTemplateRenderer renderer = new HtmlEmailTemplateRenderer();
        Dictionary<string, string> values = CreateValues(locale);
        values["TimeZoneId"] = StoredTimeZone;
        string expectedMessage = expectedText + " (" + expectedZoneName + ").";

        RenderedEmailTemplate email = renderer.Render(EmailTemplateNames.VerificationLogin, values);

        Assert.Contains(expectedMessage, System.Net.WebUtility.HtmlDecode(email.HtmlBody));
    }

    [TestMethod]
    [DataRow("es-MX", "Este código vence 5 minutos después de solicitarlo.")]
    [DataRow("en-US", "This code expires 5 minutes after you request it.")]
    public void Render_RegistrationWithoutTimeZone_ShowsLifetime(string locale, string expectedText)
    {
        HtmlEmailTemplateRenderer renderer = new HtmlEmailTemplateRenderer();

        RenderedEmailTemplate email = renderer.Render(EmailTemplateNames.VerificationRegistration,
            CreateValues(locale));

        Assert.Contains(expectedText, System.Net.WebUtility.HtmlDecode(email.HtmlBody));
    }

    [TestMethod]
    [DataRow(EmailTemplateNames.VerificationLogin)]
    [DataRow(EmailTemplateNames.VerificationPasswordReset)]
    public void Render_AccountWithoutTimeZone_ShowsLifetime(string templateName)
    {
        HtmlEmailTemplateRenderer renderer = new HtmlEmailTemplateRenderer();

        RenderedEmailTemplate email = renderer.Render(templateName, CreateValues("en-US"));

        Assert.Contains("This code expires 5 minutes after you request it.", email.HtmlBody);
    }

    [TestMethod]
    public void Render_InvalidStoredZone_ShowsLifetimeFallback()
    {
        HtmlEmailTemplateRenderer renderer = new HtmlEmailTemplateRenderer();
        Dictionary<string, string> values = CreateValues("en-US");
        values["TimeZoneId"] = "Unknown-Time-Zone";

        RenderedEmailTemplate email = renderer.Render(EmailTemplateNames.VerificationLogin, values);

        Assert.Contains("This code expires 5 minutes after you request it.", email.HtmlBody);
    }

    [TestMethod]
    [DataRow("en-US", "2026-01-15T12:05:00.0000000Z", "Pacific Standard Time")]
    [DataRow("en-US", "2026-07-15T12:05:00.0000000Z", "Pacific Daylight Time")]
    [DataRow("es-MX", "2026-01-15T12:05:00.0000000Z", "hora estándar del Pacífico")]
    [DataRow("es-MX", "2026-07-15T12:05:00.0000000Z", "hora de verano del Pacífico")]
    public void Render_SeasonalTimeZone_ShowsTranslatedSeasonName(
        string locale, string expirationUtc, string expectedName)
    {
        HtmlEmailTemplateRenderer renderer = new HtmlEmailTemplateRenderer();
        Dictionary<string, string> values = CreateValues(locale);
        values["TimeZoneId"] = "Pacific Standard Time";
        values["ExpiresAtUtc"] = expirationUtc;

        RenderedEmailTemplate email = renderer.Render(EmailTemplateNames.VerificationLogin, values);

        Assert.Contains(expectedName, System.Net.WebUtility.HtmlDecode(email.HtmlBody));
    }

    private static Dictionary<string, string> CreateValues(string locale)
    {
        return new Dictionary<string, string>
        {
            { "Locale", locale },
            { "ExpiresAtUtc", ExpirationUtc },
            { "VerificationCode", Code },
            { "CodeLifetimeMinutes", LifetimeMinutes }
        };
    }
}
