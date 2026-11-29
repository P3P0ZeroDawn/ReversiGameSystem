using System;
using System.Linq;
using System.ServiceModel;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.Contracts.Callbacks;
using ReversiGameSystem.Server.Contracts.Faults;
using ReversiGameSystem.Server.Contracts.Matches;
using ReversiGameSystem.Server.Contracts.Services;

namespace ReversiGameSystem.Server.ServiceApi;

/// <summary>
/// Provides available and observable match discovery and live catalog change notifications.
/// </summary>
[ServiceBehavior(
    InstanceContextMode = InstanceContextMode.Single,
    ConcurrencyMode = ConcurrencyMode.Multiple,
    UseSynchronizationContext = false)]
public sealed class MatchCatalogService : IMatchCatalogService
{
    private readonly MatchApplicationService _matchApplicationService;
    private readonly GameplayMatchApplicationService _gameplayApplicationService;
    private readonly MatchCallbackSubscriptions<IMatchCatalogServiceCallback>
        _callbackSubscriptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="MatchCatalogService"/> class.
    /// </summary>
    /// <param name="matchApplicationService">The waiting lobby application service.</param>
    /// <param name="gameplayApplicationService">The active gameplay application service.</param>
    /// <param name="callbackSubscriptions">The catalog duplex callback subscriptions.</param>
    /// <exception cref="ArgumentNullException">A required dependency is null.</exception>
    public MatchCatalogService(
        MatchApplicationService matchApplicationService,
        GameplayMatchApplicationService gameplayApplicationService,
        MatchCallbackSubscriptions<IMatchCatalogServiceCallback> callbackSubscriptions)
    {
        _matchApplicationService = matchApplicationService
            ?? throw new ArgumentNullException(nameof(matchApplicationService));
        _gameplayApplicationService = gameplayApplicationService
            ?? throw new ArgumentNullException(nameof(gameplayApplicationService));
        _callbackSubscriptions = callbackSubscriptions
            ?? throw new ArgumentNullException(nameof(callbackSubscriptions));
    }

    /// <summary>
    /// Authorizes the caller and opens the duplex callback channel for catalog notifications.
    /// </summary>
    /// <param name="sessionToken">The opaque session token identifying the caller.</param>
    /// <exception cref="FaultException{SessionFault}">
    /// A declared session rejection occurred.
    /// </exception>
    /// <exception cref="FaultException{MatchFault}">
    /// A declared match rejection occurred.
    /// </exception>
    /// <exception cref="FaultException{ServiceFault}">
    /// A controlled technical failure prevented the server from completing the operation.
    /// </exception>
    public void OpenCatalogChannel(string sessionToken)
    {
        ThrowFaultIfFailed(_matchApplicationService.EvaluateLobbyAccess(sessionToken));
        _callbackSubscriptions.RegisterForAllMatches(sessionToken);
    }

    /// <summary>
    /// Unregisters the caller from live catalog notifications.
    /// </summary>
    /// <param name="sessionToken">The opaque session token identifying the caller.</param>
    /// <exception cref="FaultException{SessionFault}">
    /// A declared session rejection occurred.
    /// </exception>
    /// <exception cref="FaultException{ServiceFault}">
    /// A controlled technical failure prevented the server from completing the operation.
    /// </exception>
    public void CloseCatalogChannel(string sessionToken)
    {
        if (string.IsNullOrWhiteSpace(sessionToken))
        {
            throw ServiceFaultFactory.CreateSessionFault(SessionFailure.MissingSessionToken);
        }

        _callbackSubscriptions.RemoveSession(sessionToken);
    }

    /// <summary>
    /// Lists public waiting matches available for the caller to join.
    /// </summary>
    /// <param name="sessionToken">The opaque session token identifying the caller.</param>
    /// <returns>The available waiting matches.</returns>
    /// <exception cref="FaultException{SessionFault}">
    /// A declared session rejection occurred.
    /// </exception>
    /// <exception cref="FaultException{MatchFault}">
    /// A declared match rejection occurred.
    /// </exception>
    /// <exception cref="FaultException{ServiceFault}">
    /// A controlled technical failure prevented the server from completing the operation.
    /// </exception>
    public AvailableMatch[] GetAvailableMatches(string sessionToken)
    {
        Match[] matches = RequireValue(
            _matchApplicationService.GetAvailableMatches(sessionToken));
        return matches.Select(MatchContractMapper.MapAvailableMatch).ToArray();
    }

    /// <summary>
    /// Returns active matches that the authenticated caller is authorized to observe.
    /// </summary>
    /// <param name="sessionToken">The opaque session token identifying the caller.</param>
    /// <returns>The observable active matches.</returns>
    /// <exception cref="FaultException{SessionFault}">
    /// A declared session rejection occurred.
    /// </exception>
    /// <exception cref="FaultException{MatchFault}">
    /// A declared match rejection occurred.
    /// </exception>
    /// <exception cref="FaultException{ServiceFault}">
    /// A controlled technical failure prevented the server from completing the operation.
    /// </exception>
    public MatchInformation[] GetObservableMatches(string sessionToken)
    {
        MatchResult<Match[]> result =
            _gameplayApplicationService.GetObservableMatches(sessionToken);
        ThrowFaultIfFailed(result.Status);
        Match[] matches = RequireValue(result);
        MatchResult<long> account =
            _gameplayApplicationService.GetSessionAccountId(sessionToken);
        ThrowFaultIfFailed(account.Status);

        long accountId = account.Value;
        MatchInformation[] information = new MatchInformation[matches.Length];
        for (int index = 0; index < matches.Length; index++)
        {
            Match match = matches[index];
            int? seatNumber = FindAssignedSeat(match, accountId);
            information[index] = MatchContractMapper.MapInformation(match, seatNumber);
        }

        return information;
    }

    private static int? FindAssignedSeat(Match match, long accountId)
    {
        MatchParticipant? participant = Array.Find(
            match.Participants,
            candidate => candidate.AccountId == accountId);
        return participant?.SeatNumber;
    }

    /// <summary>
    /// Publishes an available-matches change signal to all subscribed catalog clients.
    /// </summary>
    public void NotifyAvailableMatchesChanged()
    {
        _callbackSubscriptions.PublishAll(
            (_, _, callback) => callback.OnAvailableMatchesChanged());
    }

    /// <summary>
    /// Publishes an observable-matches change signal to all subscribed catalog clients.
    /// </summary>
    public void NotifyObservableMatchesChanged()
    {
        _callbackSubscriptions.PublishAll(
            (_, _, callback) => callback.OnObservableMatchesChanged());
    }

    private static T RequireValue<T>(MatchResult<T> result)
        where T : class
    {
        ThrowFaultIfFailed(result.Status);
        return result.Value
            ?? throw new InvalidOperationException(
                "A successful match result must contain its value.");
    }

    private static void ThrowFaultIfFailed(MatchStatus status)
    {
        if (status == MatchStatus.Success)
        {
            return;
        }
        if (status == MatchStatus.MissingSessionToken)
        {
            throw ServiceFaultFactory.CreateSessionFault(SessionFailure.MissingSessionToken);
        }
        if (status == MatchStatus.InvalidSession)
        {
            throw ServiceFaultFactory.CreateSessionFault(SessionFailure.InvalidSession);
        }

        throw ServiceFaultFactory.CreateMatchFault(MapMatchFailure(status));
    }

    private static MatchFailure MapMatchFailure(MatchStatus status)
    {
        MatchFailure failure = status switch
        {
            MatchStatus.InactiveAccount => MatchFailure.InactiveAccount,
            MatchStatus.InvalidMatchId => MatchFailure.InvalidMatchId,
            MatchStatus.MatchNotFound => MatchFailure.MatchNotFound,
            MatchStatus.Unauthorized => MatchFailure.Unauthorized,
            _ => throw new ArgumentOutOfRangeException(
                nameof(status),
                status,
                "Unsupported match status.")
        };

        return failure;
    }
}
