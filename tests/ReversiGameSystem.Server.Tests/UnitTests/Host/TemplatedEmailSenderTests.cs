using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Persistence.Mail;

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
