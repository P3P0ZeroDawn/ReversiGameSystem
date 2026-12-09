using System;
using System.Threading;
using System.Threading.Tasks;
using MailKit.Security;
using MimeKit;
using ReversiGameSystem.Server.Application.Common;

namespace ReversiGameSystem.Server.Persistence.Mail;

public sealed class SmtpEmailSender : IEmailSender
{
    private const int DeliveryTimeoutMilliseconds = 5000;
    private readonly MailSettings _settings;

    public SmtpEmailSender(MailSettings settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    public void Send(EmailMessage message)
    {
        if (message == null)
        {
            throw new ArgumentNullException(nameof(message));
        }

        using MimeMessage mimeMessage = CreateMimeMessage(message);
        using (CancellationTokenSource deadline = new CancellationTokenSource(
            DeliveryTimeoutMilliseconds))
        {
            DeliverAsync(mimeMessage, deadline.Token).GetAwaiter().GetResult();
        }
    }

    private async Task DeliverAsync(MimeMessage message, CancellationToken cancellation)
    {
        using (MailKit.Net.Smtp.SmtpClient client = new MailKit.Net.Smtp.SmtpClient())
        {
            client.Timeout = DeliveryTimeoutMilliseconds;
            SecureSocketOptions security = _settings.EncryptOnConnect
                ? SecureSocketOptions.SslOnConnect
                : SecureSocketOptions.StartTls;
            await ExecuteStageAsync(
                () => client.ConnectAsync(_settings.Host, _settings.Port, security, cancellation),
                SmtpFailureStage.Connect).ConfigureAwait(false);
            await ExecuteStageAsync(
                () => client.AuthenticateAsync(
                    _settings.Username, _settings.Password, cancellation),
                SmtpFailureStage.Authenticate).ConfigureAwait(false);
            await ExecuteStageAsync(
                () => client.SendAsync(message, cancellation),
                SmtpFailureStage.Send).ConfigureAwait(false);
        }
    }

    private static async Task ExecuteStageAsync(Func<Task> operation, SmtpFailureStage stage)
    {
        try
        {
            await operation().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            FailureContext.SetDiagnosticValueIfWritable(
                exception, FailureContext.SmtpFailureStageKey, stage);
            throw;
        }
    }

    private MimeMessage CreateMimeMessage(EmailMessage email)
    {
        MimeMessage mimeMessage = new MimeMessage();
        mimeMessage.From.Add(new MailboxAddress(_settings.FromName, _settings.FromAddress));
        mimeMessage.To.Add(MailboxAddress.Parse(email.RecipientAddress));
        mimeMessage.Subject = email.Subject;
        string bodySubtype = email.IsHtml ? "html" : "plain";
        mimeMessage.Body = new TextPart(bodySubtype)
        {
            Text = email.Body
        };
        return mimeMessage;
    }
}
