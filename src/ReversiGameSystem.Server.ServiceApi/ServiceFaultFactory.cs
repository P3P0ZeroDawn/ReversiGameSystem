using System;
using System.ServiceModel;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Server.Contracts.Common;
using ReversiGameSystem.Server.Contracts.Faults;
using ReversiGameSystem.Server.Contracts.Services;

namespace ReversiGameSystem.Server.ServiceApi;

/// <summary>Creates typed WCF faults for server service boundaries.</summary>
public static class ServiceFaultFactory
{
    private static ILogger? _logger;

    /// <summary>Configures the logger used to record explicit session rejections.</summary>
    /// <param name="logger">The diagnostic logger, or <c>null</c> to clear it.</param>
    public static void ConfigureLogger(ILogger? logger)
    {
        _logger = logger;
    }

    internal static FaultException<ServiceFault> CreateUnexpectedFault(
        string correlationId)
    {
        string? contractName = OperationContext.Current?.EndpointDispatcher?.ContractName;
        string failureCode = contractName switch
        {
            nameof(IAccountService) => "ACCOUNT_OPERATION_FAILURE",
            nameof(ISessionService) => "SESSION_OPERATION_FAILURE",
            nameof(ILeaderboardService) => "LEADERBOARD_OPERATION_FAILURE",
            nameof(IMatchLobbyService) => "MATCH_LOBBY_OPERATION_FAILURE",
            nameof(IMatchCatalogService) => "MATCH_CATALOG_OPERATION_FAILURE",
            nameof(IGameplayMatchService) => "GAMEPLAY_OPERATION_FAILURE",
            nameof(IMatchChatService) => "MATCH_CHAT_OPERATION_FAILURE",
            nameof(IFriendshipService) => "FRIENDSHIP_OPERATION_FAILURE",
            nameof(IPlayerProfileService) => "PROFILE_OPERATION_FAILURE",
            _ => "UNEXPECTED_SERVICE_FAILURE"
        };
        ServiceFault detail = new ServiceFault
        {
            FailureCode = failureCode,
            CorrelationId = correlationId,
            IsTransient = false
        };
        return new FaultException<ServiceFault>(
            detail,
            "The server could not complete the operation.");
    }

    internal static FaultException<MatchFault> CreateMatchFault(MatchFailure reason)
    {
        return new FaultException<MatchFault>(new MatchFault
        {
            Reason = reason
        }, "The match request was rejected.");
    }

    internal static FaultException<SessionFault> CreateSessionFault(SessionFailure reason)
    {
        if (reason == SessionFailure.InvalidSession)
        {
            LogInvalidSessionRejected();
        }

        return new FaultException<SessionFault>(new SessionFault
        {
            Reason = reason
        }, "The session request was rejected.");
    }

    internal static FaultException<FriendshipFault> CreateFriendshipFault(FriendshipFailure reason)
    {
        return new FaultException<FriendshipFault>(new FriendshipFault
        {
            Reason = reason
        }, "The friendship request was rejected.");
    }

    private static void LogInvalidSessionRejected()
    {
        ILogger? logger = _logger;
        if (logger == null)
        {
            return;
        }

        string operationName = ServiceErrorBehavior.GetOperationName();
        string correlationId = CorrelationContext.GetOrCreate();
        try
        {
            logger.LogWarning(
                "The {Operation} operation rejected an unrecognized session. "
                + "Reason: {Reason}. CorrelationId: {CorrelationId}",
                operationName,
                SessionFailure.InvalidSession,
                correlationId);
        }
        catch (Exception exception)
        {
            string context =
                "The service diagnostic logger failed while logging an invalid session. "
                + "Operation: " + operationName + ". CorrelationId: " + correlationId + ".";
            FailureDiagnostics.WriteLoggerFallback(context, null, exception);
        }
    }
}
