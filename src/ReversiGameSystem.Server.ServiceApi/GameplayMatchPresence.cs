using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Matches;

namespace ReversiGameSystem.Server.ServiceApi;

/// <summary>
/// Tracks connected participant sessions and reconnection deadlines for active matches.
/// </summary>
public sealed class GameplayMatchPresence
{
    private static readonly TimeSpan ReconnectionWindow = TimeSpan.FromSeconds(30);
    private readonly IUtcClock _clock;
    private readonly object _presenceLock = new object();
    private readonly Dictionary<(long MatchId, int SeatNumber), DateTime> _reconnectionDeadlines =
        new Dictionary<(long MatchId, int SeatNumber), DateTime>();
    private readonly Dictionary<long, Dictionary<int, HashSet<string>>> _participantPresence =
        new Dictionary<long, Dictionary<int, HashSet<string>>>();
    private readonly ILogger<GameplayMatchPresence> _logger;
    private readonly GameplayMatchApplicationService _applicationService;

    /// <summary>Initializes the match participant presence tracker.</summary>
    /// <param name="clock">The shared UTC clock used for reconnection deadlines.</param>
    /// <param name="applicationService">The gameplay match application service.</param>
    /// <param name="logger">The presence audit logger.</param>
    /// <exception cref="ArgumentNullException">A required dependency is null.</exception>
    public GameplayMatchPresence(IUtcClock clock,
        GameplayMatchApplicationService applicationService, ILogger<GameplayMatchPresence> logger)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _applicationService = applicationService ?? throw new ArgumentNullException(nameof(
            applicationService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    internal MatchConnectionState RegisterConnection(
        Match match,
        int seatNumber,
        string sessionToken)
    {
        (long MatchId, int SeatNumber) key = (match.Id, seatNumber);
        lock (_presenceLock)
        {
            bool reconnectionExpired =
                _reconnectionDeadlines.TryGetValue(key, out DateTime deadline)
                && _clock.UtcNow >= deadline;
            if (reconnectionExpired)
            {
                return new MatchConnectionState(
                    Array.Empty<KeyValuePair<int, bool>>(),
                    MatchConnectionStatus.ReconnectionExpired);
            }

            bool isReconnection = _reconnectionDeadlines.Remove(key);
            Dictionary<int, HashSet<string>> matchPresence = GetOrCreateMatchPresence(match);
            matchPresence[seatNumber].Add(sessionToken);
            MatchConnectionStatus status = isReconnection
                ? MatchConnectionStatus.Reconnected : MatchConnectionStatus.Connected;
            return new MatchConnectionState(CreatePresenceSnapshot(matchPresence), status);
        }
    }

    /// <summary>
    /// Removes a disconnected session from match presence and schedules reconnection expiry.
    /// </summary>
    /// <param name="sessionToken">The disconnected session token.</param>
    /// <param name="matchId">The match identifier.</param>
    /// <param name="hasSubscription">
    /// Predicate checking whether another subscription remains active for the session and match.
    /// </param>
    /// <returns>
    /// The updated participant connection snapshot, or an empty array if unchanged.
    /// </returns>
    public KeyValuePair<int, bool>[] RemoveConnection(
        string sessionToken,
        long matchId,
        Func<string, long, bool> hasSubscription)
    {
        bool isMatchInProgress = _applicationService.IsTrackedMatchInProgress(matchId);
        KeyValuePair<int, bool>[] snapshot;
        List<int>? disconnectedSeats = null;
        lock (_presenceLock)
        {
            if (hasSubscription(sessionToken, matchId))
            {
                return Array.Empty<KeyValuePair<int, bool>>();
            }

            if (!_participantPresence.TryGetValue(
                matchId,
                out Dictionary<int, HashSet<string>>? matchPresence))
            {
                return Array.Empty<KeyValuePair<int, bool>>();
            }

            foreach (KeyValuePair<int, HashSet<string>> seat in matchPresence)
            {
                if (seat.Value.Remove(sessionToken) && seat.Value.Count == 0)
                {
                    if (isMatchInProgress)
                    {
                        _reconnectionDeadlines[(matchId, seat.Key)] =
                            _clock.UtcNow.Add(ReconnectionWindow);
                        disconnectedSeats ??= new List<int>();
                        disconnectedSeats.Add(seat.Key);
                    }
                    else
                    {
                        _reconnectionDeadlines.Remove((matchId, seat.Key));
                    }
                }
            }

            if (!matchPresence.Values.Any(tokens => tokens.Count > 0))
            {
                _participantPresence.Remove(matchId);
            }

            if (disconnectedSeats == null)
            {
                return Array.Empty<KeyValuePair<int, bool>>();
            }

            snapshot = CreatePresenceSnapshot(matchPresence);
        }

        for (int index = 0; index < disconnectedSeats.Count; index++)
        {
            _logger.LogWarning(
                "Participant seat {SeatNumber} disconnected from match {MatchId}; "
                + "30s reconnection window started.",
                disconnectedSeats[index],
                matchId);
        }

        return snapshot;
    }

    /// <summary>
    /// Returns participant seats whose reconnection window has expired without removing them.
    /// </summary>
    /// <returns>The expired match and seat pairs ordered by deadline.</returns>
    public (long MatchId, int SeatNumber)[] CollectExpiredReconnections()
    {
        DateTime now = _clock.UtcNow;
        lock (_presenceLock)
        {
            (long MatchId, int SeatNumber)[] expiredSeats = _reconnectionDeadlines
                .Where(entry => now >= entry.Value)
                .OrderBy(entry => entry.Value)
                .Select(entry => entry.Key)
                .ToArray();
            return expiredSeats;
        }
    }

    /// <summary>
    /// Removes a reconnection deadline after its match has concluded or is no longer tracked.
    /// </summary>
    /// <param name="matchId">The processed match identifier.</param>
    /// <param name="seatNumber">The processed participant seat.</param>
    public void RemoveProcessedReconnection(long matchId, int seatNumber)
    {
        lock (_presenceLock)
        {
            _reconnectionDeadlines.Remove((matchId, seatNumber));
        }
    }

    private Dictionary<int, HashSet<string>> GetOrCreateMatchPresence(Match match)
    {
        if (!_participantPresence.TryGetValue(
            match.Id,
            out Dictionary<int, HashSet<string>>? matchPresence))
        {
            matchPresence = new Dictionary<int, HashSet<string>>();
            foreach (MatchParticipant participant in match.Participants)
            {
                matchPresence.Add(
                    participant.SeatNumber,
                    new HashSet<string>(StringComparer.Ordinal));
            }

            _participantPresence.Add(match.Id, matchPresence);
        }

        return matchPresence;
    }

    private static KeyValuePair<int, bool>[] CreatePresenceSnapshot(
        Dictionary<int, HashSet<string>> matchPresence)
    {
        return matchPresence
            .OrderBy(entry => entry.Key)
            .Select(entry => new KeyValuePair<int, bool>(entry.Key, entry.Value.Count > 0))
            .ToArray();
    }
}

internal sealed class MatchConnectionState
{
    public MatchConnectionState(
        KeyValuePair<int, bool>[] seats,
        MatchConnectionStatus status)
    {
        Seats = seats;
        Status = status;
    }

    public KeyValuePair<int, bool>[] Seats { get; }

    public MatchConnectionStatus Status { get; }
}

internal enum MatchConnectionStatus
{
    Connected,
    Reconnected,
    ReconnectionExpired
}
