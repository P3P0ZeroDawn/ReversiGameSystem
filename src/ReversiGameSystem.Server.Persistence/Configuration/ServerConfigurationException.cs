using System;

namespace ReversiGameSystem.Server.Persistence.Configuration;

/// <summary>
/// Identifies a configuration failure separately from database and runtime failures.
/// </summary>
public sealed class ServerConfigurationException : InvalidOperationException
{
    /// <summary>
    /// Creates a failure with a setting name and a controlled reason, never its configured value.
    /// </summary>
    public ServerConfigurationException(
        string settingName,
        string failureReason,
        Exception? innerException = null)
        : base($"The {settingName} setting is invalid. {failureReason}", innerException)
    {
        SettingName = settingName;
        FailureReason = failureReason;
    }

    /// <summary>
    /// Gets the name of the setting that could not be loaded or validated.
    /// </summary>
    public string SettingName { get; }

    /// <summary>
    /// Gets the controlled explanation supplied by the configuration validator.
    /// </summary>
    public string FailureReason { get; }
}
