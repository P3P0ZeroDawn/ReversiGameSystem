using System;
using System.Globalization;
using ReversiGameSystem.Server.Domain.Accounts;
using ReversiGameSystem.Server.Persistence.Configuration;

namespace ReversiGameSystem.Server.Persistence.Mail;

public sealed class MailSettings
{
    private const int MinimumPort = 1;
    private const int MaximumPort = 65535;

    private MailSettings()
    {
    }

    public string Host { get; private set; } = string.Empty;

    public int Port { get; private set; }

    public bool EncryptOnConnect { get; private set; }

    public string Username { get; private set; } = string.Empty;

    public string Password { get; private set; } = string.Empty;

    public string FromAddress { get; private set; } = string.Empty;

    public string FromName { get; private set; } = string.Empty;

    public static MailSettings Load()
    {
        return Load(EnvironmentSettings.ReadRequired);
    }

    internal static MailSettings Load(Func<string, string> readRequired)
    {
        MailSettings settings = new MailSettings
        {
            Host = readRequired("REVERSI_MAIL_HOST").Trim(),
            Username = readRequired("REVERSI_MAIL_USERNAME"),
            Password = readRequired("REVERSI_MAIL_PASSWORD"),
            FromAddress = readRequired("REVERSI_MAIL_FROM_ADDRESS").Trim(),
            FromName = readRequired("REVERSI_MAIL_FROM_NAME").Trim()
        };
        settings.Port = ReadPort(readRequired("REVERSI_MAIL_PORT"));
        settings.EncryptOnConnect = ReadSecurity(readRequired("REVERSI_MAIL_SECURITY"));
        UriHostNameType hostType = Uri.CheckHostName(settings.Host);
        if (hostType is UriHostNameType.Unknown or UriHostNameType.Basic)
        {
            throw new ServerConfigurationException(
                "REVERSI_MAIL_HOST",
                "A hostname or IP without a scheme, port or path is required.");
        }

        if (EmailPolicy.Validate(settings.FromAddress) != EmailValidationStatus.Success)
        {
            throw new ServerConfigurationException(
                "REVERSI_MAIL_FROM_ADDRESS",
                "A sender email address without a display name is required.");
        }

        return settings;
    }

    private static int ReadPort(string value)
    {
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int port)
            || port < MinimumPort || port > MaximumPort)
        {
            throw new ServerConfigurationException(
                "REVERSI_MAIL_PORT", "An integer port between 1 and 65535 is required.");
        }

        return port;
    }

    private static bool ReadSecurity(string value)
    {
        if (string.Equals(value, "StartTls", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.Equals(value, "Tls", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        throw new ServerConfigurationException(
            "REVERSI_MAIL_SECURITY", "The supported modes are StartTls and Tls.");
    }
}
