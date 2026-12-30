using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Persistence.Mail;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests.Host;

[TestClass]
[TestCategory("Unit")]
public sealed class TemplatedEmailSenderTests
{
    private const string CorrelationId = "a552fcb8-5b80-48d3-8a08-d336ffb49569";
    private const string RecipientAddress = "player@example.com";
    private const string VerificationCode = "123456";
    private static readonly DateTime ExpirationUtc =
        new DateTime(2026, 12, 3, 12, 5, 0, DateTimeKind.Utc).AddTicks(1);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void ReserveTemplatedEmail_ConfirmedDelivery_PreservesOriginalCorrelation()
    {
        EmailMessage actualMessage = ReserveAndConfirmEmail(TestContext.CancellationToken);

        Assert.AreEqual(CorrelationId, actualMessage.CorrelationId);
    }

    [TestMethod]
    public void ReserveTemplatedEmail_ConfirmedDelivery_PreservesExpirationPrecision()
    {
        EmailMessage actualMessage = ReserveAndConfirmEmail(TestContext.CancellationToken);

        Assert.AreEqual(ExpirationUtc, actualMessage.ExpiresAtUtc);
    }

    [TestMethod]
    public void Render_InvalidTimeZone_LogsSingleFallbackWarning()
    {
        RecordingLogger<HtmlEmailTemplateRenderer> logger =
            new RecordingLogger<HtmlEmailTemplateRenderer>();
        HtmlEmailTemplateRenderer renderer = new HtmlEmailTemplateRenderer(logger);

        renderer.Render(EmailTemplateNames.VerificationLogin, CreateValues("Private/InvalidZone"));
        RecordedLogEntry actualEntry = logger.Entries.Single();

        Assert.AreEqual(LogLevel.Warning, actualEntry.Level);
    }

    [TestMethod]
    public void Render_InvalidTimeZone_DescribesFallbackWithoutSensitiveValues()
    {
        RecordingLogger<HtmlEmailTemplateRenderer> logger =
            new RecordingLogger<HtmlEmailTemplateRenderer>();
        HtmlEmailTemplateRenderer renderer = new HtmlEmailTemplateRenderer(logger);
        string expectedMessage = "Email expiration could not be localized because the configured "
            + "time zone is invalid. Fallback: code validity duration.";

        renderer.Render(EmailTemplateNames.VerificationLogin, CreateValues("Private/InvalidZone"));

        Assert.AreEqual(expectedMessage, logger.Entries.Single().Message);
    }

    [TestMethod]
    public void Render_InvalidTimeZone_PreservesDurationFallback()
    {
        HtmlEmailTemplateRenderer renderer = new HtmlEmailTemplateRenderer();

        RenderedEmailTemplate actual = renderer.Render(
            EmailTemplateNames.VerificationLogin, CreateValues("Private/InvalidZone"));

        Assert.Contains("This code expires 5 minutes after you request it.", actual.HtmlBody);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("UTC")]
    public void Render_AbsentOrValidTimeZone_DoesNotLogWarning(string zoneId)
    {
        RecordingLogger<HtmlEmailTemplateRenderer> logger =
            new RecordingLogger<HtmlEmailTemplateRenderer>();
        HtmlEmailTemplateRenderer renderer = new HtmlEmailTemplateRenderer(logger);

        renderer.Render(EmailTemplateNames.VerificationLogin, CreateValues(zoneId));

        Assert.AreEqual(0, logger.Entries.Count);
    }

    private static Dictionary<string, string> CreateValues(string zoneId)
    {
        return new Dictionary<string, string>
        {
            { "Locale", "en" },
            { "VerificationCode", VerificationCode },
            { "ExpiresAtUtc", ExpirationUtc.ToString("O", CultureInfo.InvariantCulture) },
            { "CodeLifetimeMinutes", "5" },
            { "TimeZoneId", zoneId }
        };
    }

    private static EmailMessage ReserveAndConfirmEmail(CancellationToken cancellationToken)
    {
        using EmailDeliveryBuffer queue = new EmailDeliveryBuffer();
        TemplatedEmailSender sender = new TemplatedEmailSender(
            new HtmlEmailTemplateRenderer(), queue, () => CorrelationId);
        Dictionary<string, string> values = new Dictionary<string, string>
        {
            { "Locale", "en" },
            { "VerificationCode", VerificationCode },
            { "ExpiresAtUtc", ExpirationUtc.ToString("O", CultureInfo.InvariantCulture) },
            { "TimeZoneId", "UTC" }
        };
        using IEmailDelivery reservation = sender.ReserveTemplatedEmail(
            RecipientAddress, EmailTemplateNames.VerificationLogin, values, ExpirationUtc);
        reservation.ConfirmDelivery();
        return queue.TakeNextEmail(cancellationToken);
    }
}
