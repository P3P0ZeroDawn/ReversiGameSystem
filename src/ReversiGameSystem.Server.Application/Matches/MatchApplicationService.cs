using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Common;

namespace ReversiGameSystem.Server.Application.Matches;

public sealed class MatchApplicationService
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int MatchCodeLength = 6;
    private const int MinimumTurnDurationSeconds = 10;
    private const int MaximumTurnDurationSeconds = 120;
    private const string HumanOpponentKind = "Human";
    private readonly SessionStore _sessions;
    private readonly IMatchRepository _matches;
    private readonly IUtcClock _clock;
    private readonly ITemplatedEmailSender? _emailSender;
    private readonly ILogger<MatchApplicationService> _logger;
    private readonly Dictionary<string, Dictionary<long, MatchPlayer>> _createdMatches =
        new Dictionary<string, Dictionary<long, MatchPlayer>>(StringComparer.Ordinal);
    private readonly HashSet<string> _sessionsPendingLobbyCleanup =
        new HashSet<string>(StringComparer.Ordinal);
    private readonly object _lobbySync = new object();

    public event Action<Match>? MatchStarted;

    public event Action? AvailableMatchesChanged;

    public MatchApplicationService(
        SessionStore sessions,
        IMatchRepository matches,
        IUtcClock clock,
        ILogger<MatchApplicationService> logger)
        : this(sessions, matches, clock, null, logger)
    {
    }

    public MatchApplicationService(
        SessionStore sessions,
        IMatchRepository matches,
        IUtcClock clock,
        ITemplatedEmailSender? emailSender,
        ILogger<MatchApplicationService> logger)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _matches = matches ?? throw new ArgumentNullException(nameof(matches));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _emailSender = emailSender;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public MatchResult<Match> CreateMatch(string token, MatchSettings? settings)
    {
        MatchResult<MatchPlayer> playerResult = MatchPlayer.ResolveSession(_sessions, token);
        if (playerResult.Value == null)
        {
            return new MatchResult<Match>(playerResult.Status);
        }

        MatchStatus validation = ValidateSettings(settings);
        if (settings == null || validation != MatchStatus.Success)
        {
            return new MatchResult<Match>(validation);
        }

        MatchPlayer player = playerResult.Value;
        CancelPriorLobbiesForToken(token);

        MatchResult<Match> creationResult = _matches.CreateMatch(
            player,
            settings,
            _clock.UtcNow);
        if (creationResult.Value != null)
        {
            if (!TryTrackCreatedMatch(token, player, creationResult.Value.Id))
            {
                CancelPreparedMatch(player, creationResult.Value.Id);
                return new MatchResult<Match>(MatchStatus.InvalidSession);
            }

            player.RegisterParticipation(creationResult.Value);
        }

        if (creationResult.Value != null)
        {
            _logger.LogInformation(
                "Match {MatchId} created by {Actor} with turn duration {TurnDurationSeconds}s.",
                creationResult.Value.Id,
                FormatActor(player),
                settings.TurnDurationSeconds);
            AvailableMatchesChanged?.Invoke();
        }

        return creationResult;
    }

    public MatchResult<Match> InviteToMatch(
        string token,
        long friendAccountId,
        MatchSettings? settings)
    {
        if (_sessions.IsGuestActive(token))
        {
            _logger.LogWarning(
                "Private match invitation rejected for guest session: {Reason}.",
                MatchStatus.Unauthorized);
            return new MatchResult<Match>(MatchStatus.Unauthorized);
        }

        MatchResult<AuthenticatedSession> playerResult = ResolveActiveSession(token);
        if (playerResult.Value == null)
        {
            return new MatchResult<Match>(playerResult.Status);
        }

        AuthenticatedSession player = playerResult.Value;
        if (friendAccountId <= 0)
        {
            return new MatchResult<Match>(MatchStatus.InvalidFriendAccountId);
        }
        if (friendAccountId == player.AccountId)
        {
            return new MatchResult<Match>(MatchStatus.Unauthorized);
        }

        MatchStatus validation = ValidateSettings(settings);
        if (settings == null || validation != MatchStatus.Success)
        {
            return new MatchResult<Match>(validation);
        }

        CancelPriorLobbiesForToken(token);

        MatchResult<MatchInvitationPreparation> prepareResult = _matches.PreparePrivateInvitation(
            player,
            friendAccountId,
            settings,
            _clock.UtcNow);
        if (prepareResult.Value != null)
        {
            MatchPlayer creator = new MatchPlayer(player);
            if (!TryTrackCreatedMatch(token, creator, prepareResult.Value.Match.Id))
            {
                CancelPreparedMatch(creator, prepareResult.Value.Match.Id);
                return new MatchResult<Match>(MatchStatus.InvalidSession);
            }
        }

        if (prepareResult.Value == null)
        {
            return new MatchResult<Match>(prepareResult.Status);
        }

        MatchInvitationPreparation preparation = prepareResult.Value;
        SendInvitationOrCancel(token, player, preparation);
        MatchResult<Match> invitationResult = FinalizeInvitationDelivery(token, player,
            preparation);
        if (invitationResult.Status == MatchStatus.Success && invitationResult.Value != null)
        {
            _logger.LogInformation(
                "Private match {MatchId} created by account {AccountId} "
                + "for friend {FriendAccountId}.",
                invitationResult.Value.Id,
                player.AccountId,
                friendAccountId);
        }

        return invitationResult;
    }

    public MatchStatus EvaluateLobbyAccess(string token)
    {
        MatchResult<MatchPlayer> playerResult = MatchPlayer.ResolveSession(_sessions, token);
        if (playerResult.Value == null)
        {
            return playerResult.Status;
        }

        return playerResult.Value.IsGuest || !playerResult.Value.AccountId.HasValue
            ? MatchStatus.Success
            : _matches.EvaluateLobbyAccess(playerResult.Value.AccountId.Value);
    }

    public bool IsSessionActive(string token)
    {
        return MatchPlayer.ResolveSession(_sessions, token).Status == MatchStatus.Success;
    }

    public MatchResult<Match[]> GetAvailableMatches(string token)
    {
        MatchResult<MatchPlayer> playerResult = MatchPlayer.ResolveSession(_sessions, token);
        if (playerResult.Value == null)
        {
            return new MatchResult<Match[]>(playerResult.Status);
        }

        return _matches.GetAvailableMatches(playerResult.Value);
    }

    public MatchResult<Match> JoinMatch(string token, string code)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return new MatchResult<Match>(MatchStatus.MissingSessionToken);
        }

        string normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length != MatchCodeLength
            || normalized.Any(character => !CodeAlphabet.Contains(character)))
        {
            return new MatchResult<Match>(MatchStatus.InvalidMatchCode);
        }

        MatchResult<MatchPlayer> playerResult = MatchPlayer.ResolveSession(_sessions, token);
        if (playerResult.Value == null)
        {
            return new MatchResult<Match>(playerResult.Status);
        }

        MatchResult<Match> joinResult = _matches.JoinMatch(
            playerResult.Value,
            normalized,
            _clock.UtcNow);
        if (joinResult.Status == MatchStatus.Success && joinResult.Value != null)
        {
            playerResult.Value.RegisterParticipation(joinResult.Value);
            _logger.LogInformation(
                "Match {MatchId} joined by {Actor} and started.",
                joinResult.Value.Id,
                FormatActor(playerResult.Value));
            Action<Match>? handler = MatchStarted;
            if (handler != null)
            {
                handler(joinResult.Value);
            }

            lock (_lobbySync)
            {
                RemoveTrackedMatchById(joinResult.Value.Id);
            }

            _sessions.RenewLobbySessions(joinResult.Value.Id, _clock.UtcNow);
            if (!joinResult.Value.IsPrivate)
            {
                AvailableMatchesChanged?.Invoke();
            }
        }

        return joinResult;
    }

    public MatchResult<Match> StartSystemMatch(string token, long matchId)
    {
        MatchResult<MatchPlayer> session = MatchPlayer.ResolveSession(_sessions, token);
        if (session.Value == null)
        {
            return new MatchResult<Match>(session.Status);
        }

        MatchResult<Match> result = _matches.StartSystemMatch(
            session.Value, matchId, _clock.UtcNow);
        if (result.Value != null)
        {
            _logger.LogInformation(
                "System match {MatchId} started by {Actor}.",
                result.Value.Id,
                FormatActor(session.Value));
            MatchStarted?.Invoke(result.Value);
            lock (_lobbySync)
            {
                RemoveTrackedMatch(token, matchId);
            }
            AvailableMatchesChanged?.Invoke();
        }

        return result;
    }

    public MatchResult<Match> GetParticipantMatch(string token, long matchId)
    {
        MatchResult<MatchPlayer> playerResult = MatchPlayer.ResolveSession(_sessions, token);
        if (playerResult.Value == null)
        {
            return new MatchResult<Match>(playerResult.Status);
        }
        if (matchId <= 0)
        {
            return new MatchResult<Match>(MatchStatus.InvalidMatchId);
        }

        return _matches.LoadParticipantMatch(playerResult.Value, matchId);
    }

    public MatchResult<Match> ChangeTurnDuration(
        string token,
        long matchId,
        int seconds)
    {
        MatchResult<MatchPlayer> playerResult = MatchPlayer.ResolveSession(_sessions, token);
        if (playerResult.Value == null)
        {
            return new MatchResult<Match>(playerResult.Status);
        }
        if (matchId <= 0)
        {
            return new MatchResult<Match>(MatchStatus.InvalidMatchId);
        }
        if (seconds < MinimumTurnDurationSeconds || seconds > MaximumTurnDurationSeconds)
        {
            return new MatchResult<Match>(MatchStatus.InvalidTurnDuration);
        }

        MatchResult<Match> result = _matches.ChangeTurnDuration(playerResult.Value, matchId,
            seconds);
        if (result.Status == MatchStatus.Success && result.Value != null)
        {
            AvailableMatchesChanged?.Invoke();
        }

        return result;
    }

    public MatchStatus CancelMatch(string token, long matchId)
    {
        MatchResult<MatchPlayer> playerResult = MatchPlayer.ResolveSession(_sessions, token);
        if (playerResult.Value == null)
        {
            return playerResult.Status;
        }
        if (matchId <= 0)
        {
            return MatchStatus.InvalidMatchId;
        }

        MatchStatus status = _matches.CancelMatch(playerResult.Value, matchId);
        if (status == MatchStatus.Success)
        {
            lock (_lobbySync)
            {
                RemoveTrackedMatch(token, matchId);
            }

            _logger.LogInformation(
                "Match {MatchId} cancelled by {Actor}.",
                matchId,
                FormatActor(playerResult.Value));
            AvailableMatchesChanged?.Invoke();
        }

        return status;
    }

    public long[] CancelWaitingForSession(string token)
    {
        return CancelWaitingForSessionCore(token, markPendingCleanup: true);
    }

    public long[] CancelWaitingForDisconnectedSession(string token)
    {
        return CancelWaitingForSessionCore(token, markPendingCleanup: false);
    }

    private long[] CancelWaitingForSessionCore(string token, bool markPendingCleanup)
    {
        PendingLobbyCancellation[] toCancel;
        lock (_lobbySync)
        {
            if (markPendingCleanup)
            {
                _sessionsPendingLobbyCleanup.Add(token);
            }

            toCancel = DetachTrackedMatches(token);
        }

        long[] cancelledIds = CancelMatchesInRepository(
            toCancel,
            retainPendingCleanup: markPendingCleanup);

        if (cancelledIds.Length > 0)
        {
            _logger.LogInformation(
                "Cancelled {MatchCount} waiting lobby match(es) for {Reason}.",
                cancelledIds.Length,
                markPendingCleanup ? "closed session" : "disconnected session");
            AvailableMatchesChanged?.Invoke();
        }

        return cancelledIds;
    }

    public long[] CancelExpiredWaitingSessions()
    {
        List<PendingLobbyCancellation> toCancel = new List<PendingLobbyCancellation>();
        lock (_lobbySync)
        {
            string[] tokens = _createdMatches.Keys.ToArray();
            for (int index = 0; index < tokens.Length; index++)
            {
                string token = tokens[index];
                if (_sessionsPendingLobbyCleanup.Contains(token)
                    || MatchPlayer.ResolveSession(_sessions, token).Status != MatchStatus.Success)
                {
                    toCancel.AddRange(DetachTrackedMatches(token));
                }
            }
        }

        long[] cancelled = CancelMatchesInRepository(toCancel, retainPendingCleanup: true);

        if (cancelled.Length > 0)
        {
            _logger.LogInformation(
                "Cancelled {MatchCount} expired waiting lobby match(es).",
                cancelled.Length);
            AvailableMatchesChanged?.Invoke();
        }

        return cancelled;
    }

    private static string FormatActor(MatchPlayer player)
    {
        return LogSanitizer.FormatMatchActor(
            player.AccountId,
            player.DisplayName,
            player.IsGuest);
    }

    private MatchResult<AuthenticatedSession> ResolveActiveSession(string token)
    {
        SessionResult<AuthenticatedSession> session =
            _sessions.FindAuthenticated(token);
        if (session.Status == SessionStatus.MissingSessionToken)
        {
            return new MatchResult<AuthenticatedSession>(
                MatchStatus.MissingSessionToken);
        }

        if (session.Status != SessionStatus.Success || session.Value == null)
        {
            return new MatchResult<AuthenticatedSession>(
                MatchStatus.InvalidSession);
        }

        return new MatchResult<AuthenticatedSession>(session.Value);
    }

    private static MatchStatus ValidateSettings(MatchSettings? settings)
    {
        MatchStatus status = MatchStatus.Success;
        if (settings == null
            || settings.OpponentKind != HumanOpponentKind
            || settings.CountsTowardStatistics)
        {
            status = MatchStatus.InvalidConfiguration;
        }
        else if (settings.TurnDurationSeconds < MinimumTurnDurationSeconds
            || settings.TurnDurationSeconds > MaximumTurnDurationSeconds)
        {
            status = MatchStatus.InvalidTurnDuration;
        }

        return status;
    }

    private void SendInvitationOrCancel(
        string token,
        AuthenticatedSession player,
        MatchInvitationPreparation preparation)
    {
        try
        {
            if (_emailSender == null)
            {
                throw new InvalidOperationException(
                    "No email sender is configured for match invitations.");
            }
            string matchCode = preparation.Match.Code ?? string.Empty;
            if (string.IsNullOrWhiteSpace(matchCode))
            {
                throw new InvalidOperationException(
                    "A prepared private match must contain a join code.");
            }
            SendInvitationEmail(preparation, player.Username);
        }
        catch (Exception deliveryException)
        {
            lock (_lobbySync)
            {
                RemoveTrackedMatch(token, preparation.Match.Id);
            }

            CancelInvitationOnDeliveryFailure(
                new MatchPlayer(player),
                preparation.Match.Id,
                deliveryException);
            throw new InvalidOperationException(
                "Failed to deliver the match invitation email.",
                deliveryException);
        }
    }

    private void CancelInvitationOnDeliveryFailure(
        MatchPlayer player,
        long matchId,
        Exception deliveryException)
    {
        try
        {
            CancelPreparedMatch(player, matchId);
        }
        catch (Exception cancellationException)
        {
            throw new AggregateException(
                "Invitation delivery and prepared match cancellation failed.",
                deliveryException,
                cancellationException);
        }
    }

    private MatchResult<Match> FinalizeInvitationDelivery(
        string token,
        AuthenticatedSession player,
        MatchInvitationPreparation preparation)
    {
        bool shouldCancel;
        lock (_lobbySync)
        {
            bool sessionRemainsValid =
                _sessions.FindAuthenticated(token).Status == SessionStatus.Success;
            bool preparationRemainsTracked = IsMatchTracked(token, preparation.Match.Id);
            shouldCancel = _sessionsPendingLobbyCleanup.Contains(token)
                || !preparationRemainsTracked
                || !sessionRemainsValid;
            if (shouldCancel)
            {
                RemoveTrackedMatch(token, preparation.Match.Id);
            }
        }

        if (shouldCancel)
        {
            CancelPreparedMatch(new MatchPlayer(player), preparation.Match.Id);
            return new MatchResult<Match>(MatchStatus.MatchNotWaiting);
        }

        return _matches.MarkInvitationDelivered(
            player.AccountId,
            preparation.Match.Id,
            _clock.UtcNow);
    }

    private void CancelPreparedMatch(MatchPlayer player, long matchId)
    {
        MatchStatus status = _matches.CancelMatch(player, matchId);
        if (status != MatchStatus.Success && status != MatchStatus.MatchNotWaiting)
        {
            throw new InvalidOperationException("Failed to cancel prepared match: " + status);
        }
    }

    private void CancelPriorLobbiesForToken(string token)
    {
        PendingLobbyCancellation[] priorMatches;
        lock (_lobbySync)
        {
            priorMatches = DetachTrackedMatches(token);
        }

        CancelMatchesInRepository(priorMatches, retainPendingCleanup: false);
    }

    private bool TryTrackCreatedMatch(string token, MatchPlayer player, long matchId)
    {
        lock (_lobbySync)
        {
            if (_sessionsPendingLobbyCleanup.Contains(token)
                || MatchPlayer.ResolveSession(_sessions, token).Status != MatchStatus.Success)
            {
                _sessionsPendingLobbyCleanup.Remove(token);
                return false;
            }

            TrackCreatedMatch(token, player, matchId);
            _sessions.ProtectLobbySession(token, matchId);
            return true;
        }
    }

    private void TrackCreatedMatch(string token, MatchPlayer player, long matchId)
    {
        if (!_createdMatches.TryGetValue(token, out Dictionary<long, MatchPlayer>? matches))
        {
            matches = new Dictionary<long, MatchPlayer>();
            _createdMatches.Add(token, matches);
        }

        matches[matchId] = player;
    }

    private bool IsMatchTracked(string token, long matchId)
    {
        return _createdMatches.TryGetValue(token, out Dictionary<long, MatchPlayer>? matches)
            && matches.ContainsKey(matchId);
    }

    private void RemoveTrackedMatchById(long matchId)
    {
        foreach (KeyValuePair<string, Dictionary<long, MatchPlayer>> entry in _createdMatches)
        {
            if (entry.Value.Remove(matchId))
            {
                if (entry.Value.Count == 0)
                {
                    _createdMatches.Remove(entry.Key);
                    _sessionsPendingLobbyCleanup.Remove(entry.Key);
                }

                return;
            }
        }
    }

    private void RemoveTrackedMatch(string token, long matchId)
    {
        if (_createdMatches.TryGetValue(token, out Dictionary<long, MatchPlayer>? matches))
        {
            matches.Remove(matchId);
            _sessions.RenewLobbySessions(matchId, _clock.UtcNow);
            if (matches.Count == 0)
            {
                _createdMatches.Remove(token);
                _sessionsPendingLobbyCleanup.Remove(token);
            }
        }
    }

    private PendingLobbyCancellation[] DetachTrackedMatches(string token)
    {
        if (!_createdMatches.TryGetValue(token, out Dictionary<long, MatchPlayer>? matches))
        {
            _sessionsPendingLobbyCleanup.Remove(token);
            return Array.Empty<PendingLobbyCancellation>();
        }

        PendingLobbyCancellation[] snapshot = new PendingLobbyCancellation[matches.Count];
        int index = 0;
        foreach (KeyValuePair<long, MatchPlayer> entry in matches)
        {
            _sessions.RenewLobbySessions(entry.Key, _clock.UtcNow);
            snapshot[index] = new PendingLobbyCancellation(token, entry.Key, entry.Value);
            index++;
        }

        _createdMatches.Remove(token);
        _sessionsPendingLobbyCleanup.Remove(token);
        return snapshot;
    }

    private long[] CancelMatchesInRepository(
        IReadOnlyList<PendingLobbyCancellation> matches,
        bool retainPendingCleanup)
    {
        List<long> cancelled = new List<long>();
        for (int index = 0; index < matches.Count; index++)
        {
            PendingLobbyCancellation entry = matches[index];
            try
            {
                MatchStatus status = _matches.CancelMatch(entry.Player, entry.MatchId);
                if (status == MatchStatus.Success)
                {
                    cancelled.Add(entry.MatchId);
                }
                else if (status != MatchStatus.MatchNotWaiting
                    && status != MatchStatus.MatchNotFound)
                {
                    throw new InvalidOperationException(
                        "Failed to cancel tracked match: " + status);
                }
            }
            catch
            {
                RestoreUncancelledMatches(matches, index, retainPendingCleanup);
                throw;
            }
        }

        return cancelled.ToArray();
    }

    private void RestoreUncancelledMatches(
        IReadOnlyList<PendingLobbyCancellation> matches,
        int startIndex,
        bool retainPendingCleanup)
    {
        lock (_lobbySync)
        {
            for (int index = startIndex; index < matches.Count; index++)
            {
                PendingLobbyCancellation entry = matches[index];
                TrackCreatedMatch(entry.Token, entry.Player, entry.MatchId);
                if (retainPendingCleanup)
                {
                    _sessionsPendingLobbyCleanup.Add(entry.Token);
                }
            }
        }
    }

    private void SendInvitationEmail(
        MatchInvitationPreparation preparation,
        string creatorDisplayName)
    {
        if (_emailSender is null)
        {
            return;
        }

        Dictionary<string, string> templateValues = new Dictionary<string, string>(
            StringComparer.Ordinal)
        {
            { "CreatorDisplayName", creatorDisplayName },
            { "MatchCode", preparation.Match.Code ?? string.Empty }
        };

        using IEmailDelivery delivery = _emailSender.ReserveTemplatedEmail(
            preparation.FriendEmail, EmailTemplateNames.MatchInvitation, templateValues);
        delivery.ConfirmDelivery();
        _logger.LogInformation(
            "Invitation email queued for match {MatchId}. EmailCorrelationId: {EmailCorrelationId}",
            preparation.Match.Id, delivery.CorrelationId);
    }

    private readonly struct PendingLobbyCancellation
    {
        public PendingLobbyCancellation(string token, long matchId, MatchPlayer player)
        {
            Token = token;
            MatchId = matchId;
            Player = player;
        }

        public string Token { get; }

        public long MatchId { get; }

        public MatchPlayer Player { get; }
    }
}
