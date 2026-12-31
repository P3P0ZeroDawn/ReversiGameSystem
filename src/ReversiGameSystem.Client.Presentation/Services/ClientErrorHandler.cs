using System;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Configuration;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;

namespace ReversiGameSystem.Services;

internal sealed class ClientErrorHandler
{
    private const string FatalTitleKey = "Client_FatalErrorTitle";
    private const string FatalMessageKey = "Client_FatalErrorMessage";
    private const string DiagnosticsUnavailableMessageKey = "Client_DiagnosticsUnavailableMessage";
    private const string ConfigurationOperation = "ValidateStartupRequirements";
    private const string FailureTemplate =
        "The {Operation} client operation failed. ClientIncidentId: {ClientIncidentId}. "
        + "CorrelationId: {CorrelationId}";
    private readonly ILogger<ClientErrorHandler> _logger;
    private readonly Action<string, string> _showMessage;
    private readonly EmergencyFailureLog _emergencyLog;
    private readonly object _failureLogLock = new object();

    internal ClientErrorHandler(ILogger<ClientErrorHandler> logger,
        Action<string, string> showMessage)
        : this(logger, showMessage, new EmergencyFailureLog())
    {
    }

    internal ClientErrorHandler(ILogger<ClientErrorHandler> logger,
        Action<string, string> showMessage, EmergencyFailureLog emergencyLog)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _showMessage = showMessage ?? throw new ArgumentNullException(nameof(showMessage));
        _emergencyLog = emergencyLog ?? throw new ArgumentNullException(nameof(emergencyLog));
    }

    internal bool DiagnosticsUnavailable { get; private set; }

    internal void ReportFatalFailure(Exception exception, string operation)
    {
        LocalizationManager localization = LocalizationManager.Instance;
        string message;
        lock (_failureLogLock)
        {
            string incidentId = RecordFailure(exception, operation, LogLevel.Critical);
            message = string.Format(localization[FatalMessageKey], incidentId);
            message = IncludeDiagnosticsNotice(message, incidentId);
        }
        _showMessage(localization[FatalTitleKey], message);
    }

    internal void ReportConfigurationFailure(ClientConfigurationException exception)
    {
        LocalizationManager localization = LocalizationManager.Instance;
        string messageKey = exception.Failure == ClientConfigurationFailure.UnreadableSettingsFile
            ? "Client_ConfigurationUnreadableMessage" : "Client_ConfigurationInvalidHostMessage";
        string message;
        lock (_failureLogLock)
        {
            string incidentId = RecordFailure(exception, ConfigurationOperation, LogLevel.Critical);
            message = IncludeDiagnosticsNotice(localization[messageKey], incidentId);
        }
        _showMessage(localization["Client_ConfigurationErrorTitle"], message);
    }

    private string IncludeDiagnosticsNotice(string message, string incidentId)
    {
        if (DiagnosticsUnavailable)
        {
            message += Environment.NewLine + string.Format(
                LocalizationManager.Instance[DiagnosticsUnavailableMessageKey], incidentId);
        }
        return message;
    }

    internal string RecordFailure(Exception exception, string operation, LogLevel level)
    {
        lock (_failureLogLock)
        {
            string incidentId = Guid.NewGuid().ToString("D");
            DiagnosticsUnavailable = false;
            try
            {
                if (exception is ClientConfigurationException configurationFailure)
                {
                    _logger.Log(level, exception,
                        FailureTemplate + ". Setting: {Setting}. Reason: {Reason}",
                        operation, incidentId, RemoteCall.ReadServerCorrelation(exception),
                        configurationFailure.SettingName, configurationFailure.FailureReason);
                }
                else
                {
                    _logger.Log(level, exception, FailureTemplate, operation, incidentId,
                        RemoteCall.ReadServerCorrelation(exception));
                }
            }
            catch (Exception loggingFailure)
            {
                DiagnosticsUnavailable = !_emergencyLog.PersistFailure(
                    exception, loggingFailure, operation, incidentId);
            }
            return incidentId;
        }
    }
}
