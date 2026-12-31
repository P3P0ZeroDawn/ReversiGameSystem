using System;

namespace ReversiGameSystem.Configuration;

internal sealed class ClientConfigurationException : InvalidOperationException
{
    internal ClientConfigurationException(
        string settingName,
        ClientConfigurationFailure failure,
        Exception? innerException = null)
        : base("The client connection configuration is invalid.", innerException)
    {
        SettingName = settingName;
        Failure = failure;
    }

    internal string SettingName { get; }

    internal ClientConfigurationFailure Failure { get; }

    internal string FailureReason
    {
        get
        {
            return Failure switch
            {
                ClientConfigurationFailure.InvalidServerHost =>
                    "A nonempty hostname or IP without a scheme, port or path is required.",
                ClientConfigurationFailure.UnreadableSettingsFile =>
                    "The local connection configuration file could not be read.",
                _ => "The client connection configuration is invalid."
            };
        }
    }
}
