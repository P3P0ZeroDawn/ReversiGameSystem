using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Server.Application.Common;

namespace ReversiGameSystem.Server.Application.Accounts;

public sealed class SessionStore
{
    private static readonly TimeSpan DefaultLifetime = TimeSpan.FromHours(1);
    private static readonly TimeSpan DefaultConnectivityTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan DefaultInactivityLifetime = TimeSpan.FromMinutes(3);
    private readonly Dictionary<string, AuthenticatedSession> _authenticated =
        new Dictionary<string, AuthenticatedSession>(StringComparer.Ordinal);
    private readonly Dictionary<string, GuestSession> _guests =
        new Dictionary<string, GuestSession>(StringComparer.Ordinal);
    private readonly Dictionary<string, SessionActivity> _activity =
        new Dictionary<string, SessionActivity>(StringComparer.Ordinal);
    private readonly object _sessionSync = new object();
    private readonly IUtcClock _clock;
    private readonly TimeSpan _sessionLifetime;
    private readonly TimeSpan _connectivityTimeout;
    private readonly TimeSpan _inactivityLifetime;
    private readonly ILogger<SessionStore> _logger;

    public event Action<string, long?>? SessionOpened;

    public event Action<string, long?, bool>? SessionConnectivityChanged;

    public event Action<string>? SessionRevoked;

    public SessionStore(IUtcClock clock, ILogger<SessionStore> logger)
        : this(clock, DefaultLifetime, logger)
    {
    }

    public SessionStore(
        IUtcClock clock,
        TimeSpan sessionLifetime,
        ILogger<SessionStore> logger)
        : this(
            clock,
            sessionLifetime,
            DefaultConnectivityTimeout,
            DefaultInactivityLifetime,
            logger)
    {
    }

    public SessionStore(
        IUtcClock clock,
        TimeSpan sessionLifetime,
        TimeSpan connectivityTimeout,
        TimeSpan inactivityLifetime,
        ILogger<SessionStore> logger)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        if (sessionLifetime <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(sessionLifetime),
                "Session lifetime must be positive.");
        }

        if (connectivityTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(connectivityTimeout),
                "Connectivity timeout must be positive.");
        }

        if (inactivityLifetime < connectivityTimeout)
        {
            throw new ArgumentOutOfRangeException(
                nameof(inactivityLifetime),
                "Inactivity lifetime must be at least the connectivity timeout.");
        }

        _sessionLifetime = sessionLifetime;
        _connectivityTimeout = connectivityTimeout;
        _inactivityLifetime = inactivityLifetime;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public DateTime CalculateExpirationUtc()
    {
        DateTime expiresAtUtc = _clock.UtcNow.Add(_sessionLifetime);
        return expiresAtUtc;
    }

    public void ProtectMatchSessions(long matchId, long[] participantAccountIds)
    {
        if (matchId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(matchId));
        }

        if (participantAccountIds == null)
        {
            throw new ArgumentNullException(nameof(participantAccountIds));
        }

        lock (_sessionSync)
        {
            DateTime nowUtc = _clock.UtcNow;
            List<string> authenticatedTokens = _authenticated.Values
                .Where(candidate => Array.IndexOf(participantAccountIds, candidate.AccountId) >= 0
                    && !HasSessionExpired(
                        candidate.SessionToken, candidate.ExpiresAtUtc, nowUtc))
                .Select(candidate => candidate.SessionToken)
                .ToList();

            foreach (string sessionToken in authenticatedTokens)
            {
                _activity[sessionToken].ActiveMatchIds.Add(matchId);
            }

            List<string> guestTokens = _guests.Values
                .Where(candidate => candidate.ParticipatesInMatch(matchId)
                    && !HasSessionExpired(
                        candidate.SessionToken, candidate.ExpiresAtUtc, nowUtc))
                .Select(candidate => candidate.SessionToken)
                .ToList();

            foreach (string sessionToken in guestTokens)
            {
                _activity[sessionToken].ActiveMatchIds.Add(matchId);
            }
        }
    }

    public void ProtectLobbySession(string sessionToken, long matchId)
    {
        if (matchId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(matchId));
        }
        lock (_sessionSync)
        {
            if (_activity.TryGetValue(sessionToken, out SessionActivity? activity)
                && activity.IsConnected)
            {
                activity.ActiveLobbyIds.Add(matchId);
            }
        }
    }

    public void RenewLobbySessions(long matchId, DateTime endedAtUtc)
    {
        RenewProtectedSessions(matchId, endedAtUtc, true);
    }

    public void RenewMatchSessions(long matchId, DateTime endedAtUtc)
    {
        RenewProtectedSessions(matchId, endedAtUtc, false);
    }

    private void RenewProtectedSessions(long matchId, DateTime endedAtUtc, bool isLobby)
    {
        DateTime expiresAtUtc = endedAtUtc.Add(_sessionLifetime);
        string activityName = isLobby ? "lobby" : "match";
        List<long> renewedAccountIds = new List<long>();
        List<string> renewedGuestNames = new List<string>();
        lock (_sessionSync)
        {
            foreach (KeyValuePair<string, SessionActivity> entry in _activity)
            {
                bool protectionRemoved = isLobby
                    ? entry.Value.ActiveLobbyIds.Remove(matchId)
                    : entry.Value.ActiveMatchIds.Remove(matchId);
                if (!protectionRemoved)
                {
                    continue;
                }

                if (_authenticated.TryGetValue(entry.Key, out AuthenticatedSession? authenticated))
                {
                    authenticated.ExpiresAtUtc = expiresAtUtc;
                    renewedAccountIds.Add(authenticated.AccountId);
                }
                else if (_guests.TryGetValue(entry.Key, out GuestSession? guest))
                {
                    guest.ExpiresAtUtc = expiresAtUtc;
                    renewedGuestNames.Add(guest.DisplayName);
                }
            }
        }

        foreach (long accountId in renewedAccountIds)
        {
            _logger.LogInformation(
                "Authenticated session renewed for account {AccountId} after {Activity} {MatchId}; "
                    + "new expiration at {ExpiresAtUtc:O}.",
                accountId,
                activityName,
                matchId,
                expiresAtUtc);
        }

        foreach (string guestName in renewedGuestNames)
        {
            _logger.LogInformation(
                "Guest session renewed for {GuestDisplayName} after {Activity} {MatchId}; "
                    + "new expiration at {ExpiresAtUtc:O}.",
                LogSanitizer.SanitizeText(guestName),
                activityName,
                matchId,
                expiresAtUtc);
        }
    }

    public bool TryAddAuthenticated(AuthenticatedSession session)
    {
        if (session == null)
        {
            throw new ArgumentNullException(nameof(session));
        }

        bool added = false;
        lock (_sessionSync)
        {
            if (!_authenticated.ContainsKey(session.SessionToken))
            {
                _authenticated.Add(session.SessionToken, session);
                RegisterActivity(session.SessionToken, session.AccountId);
                added = true;
            }
        }

        if (added)
        {
            SessionOpened?.Invoke(session.SessionToken, session.AccountId);
        }

        return added;
    }

    public void UpdateAccountUsername(long accountId, string username)
    {
        if (accountId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(accountId));
        }
        if (username == null)
        {
            throw new ArgumentNullException(nameof(username));
        }
        lock (_sessionSync)
        {
            List<AuthenticatedSession> matchingSessions = _authenticated.Values
                .Where(candidate => candidate.AccountId == accountId)
                .ToList();

            foreach (AuthenticatedSession session in matchingSessions)
            {
                session.Username = username;
            }
        }
    }

    public bool TryReserveGuest(GuestSession session)
    {
        if (session == null)
        {
            throw new ArgumentNullException(nameof(session));
        }

        bool reserved = false;
        List<GuestSession> expiredGuests;
        lock (_sessionSync)
        {
            expiredGuests = RemoveExpiredGuestsCore();
            if (!IsGuestNameInUse(session.DisplayName))
            {
                _guests.Add(session.SessionToken, session);
                RegisterActivity(session.SessionToken, null);
                reserved = true;
            }
        }

        RemoveActivityForGuests(expiredGuests);
        LogExpiredGuests(expiredGuests);
        if (reserved)
        {
            SessionOpened?.Invoke(session.SessionToken, null);
        }

        return reserved;
    }

    public SessionResult<AuthenticatedSession> FindAuthenticated(
        string sessionToken)
    {
        if (string.IsNullOrWhiteSpace(sessionToken))
        {
            return new SessionResult<AuthenticatedSession>(
                SessionStatus.MissingSessionToken);
        }

        AuthenticatedSession? active;
        bool expired = false;
        lock (_sessionSync)
        {
            if (_authenticated.TryGetValue(sessionToken, out active)
                && HasSessionExpired(sessionToken, active.ExpiresAtUtc, _clock.UtcNow))
            {
                expired = _authenticated.Remove(sessionToken);
                _activity.Remove(sessionToken);
            }
        }

        if (expired && active is not null)
        {
            _logger.LogInformation(
                "Authenticated session expired for account {AccountId}.",
                active.AccountId);
            SessionRevoked?.Invoke(sessionToken);
        }

        SessionResult<AuthenticatedSession> result = active == null || expired
            ? new SessionResult<AuthenticatedSession>(SessionStatus.InvalidSession)
            : new SessionResult<AuthenticatedSession>(active);
        return result;
    }

    public SessionResult<GuestSession> FindGuest(string sessionToken)
    {
        if (string.IsNullOrWhiteSpace(sessionToken))
        {
            return new SessionResult<GuestSession>(SessionStatus.MissingSessionToken);
        }

        List<GuestSession> expiredGuests;
        GuestSession? guest = null;
        lock (_sessionSync)
        {
            expiredGuests = RemoveExpiredGuestsCore();
            _guests.TryGetValue(sessionToken, out guest);
        }

        RemoveActivityForGuests(expiredGuests);
        LogExpiredGuests(expiredGuests);
        if (guest == null)
        {
            return new SessionResult<GuestSession>(SessionStatus.InvalidSession);
        }

        return new SessionResult<GuestSession>(guest);
    }

    public bool IsGuestActive(string sessionToken)
    {
        if (string.IsNullOrWhiteSpace(sessionToken))
        {
            return false;
        }

        bool isActive;
        List<GuestSession> expiredGuests;
        lock (_sessionSync)
        {
            expiredGuests = RemoveExpiredGuestsCore();
            isActive = _guests.TryGetValue(sessionToken, out GuestSession? guest)
                && !HasSessionExpired(sessionToken, guest.ExpiresAtUtc, _clock.UtcNow);
        }

        RemoveActivityForGuests(expiredGuests);
        LogExpiredGuests(expiredGuests);
        return isActive;
    }

    public SessionStatus RecordSessionHeartbeat(string sessionToken)
    {
        if (string.IsNullOrWhiteSpace(sessionToken))
        {
            return SessionStatus.MissingSessionToken;
        }

        if (!IsSessionCurrentlyActive(sessionToken))
        {
            return SessionStatus.InvalidSession;
        }

        DateTime nowUtc = _clock.UtcNow;
        bool restoredConnectivity = false;
        long? restoredAccountId = null;
        lock (_sessionSync)
        {
            if (_activity.TryGetValue(sessionToken, out SessionActivity? activity))
            {
                activity.LastSeenUtc = nowUtc;
                if (!activity.IsConnected)
                {
                    activity.IsConnected = true;
                    restoredConnectivity = true;
                    restoredAccountId = activity.AccountId;
                }
            }
        }

        if (restoredConnectivity)
        {
            _logger.LogInformation(
                "Session connectivity restored for account {AccountId}.",
                restoredAccountId);
            SessionConnectivityChanged?.Invoke(sessionToken, restoredAccountId, true);
        }

        return SessionStatus.Success;
    }

    public void RevokeSession(string sessionToken)
    {
        if (string.IsNullOrWhiteSpace(sessionToken))
        {
            return;
        }

        bool removed = false;
        AuthenticatedSession? removedAuthenticated = null;
        GuestSession? removedGuest = null;
        lock (_sessionSync)
        {
            if (_authenticated.TryGetValue(sessionToken, out AuthenticatedSession? authenticated))
            {
                _authenticated.Remove(sessionToken);
                removedAuthenticated = authenticated;
                removed = true;
            }

            if (_guests.TryGetValue(sessionToken, out GuestSession? guest))
            {
                _guests.Remove(sessionToken);
                removedGuest = guest;
                removed = true;
            }

            if (removed)
            {
                _activity.Remove(sessionToken);
            }
        }

        if (removedAuthenticated != null)
        {
            _logger.LogInformation(
                "Authenticated session closed for account {AccountId}.",
                removedAuthenticated.AccountId);
        }

        if (removedGuest != null)
        {
            _logger.LogInformation(
                "Guest session closed for {GuestDisplayName}.",
                LogSanitizer.SanitizeText(removedGuest.DisplayName));
        }

        if (removed)
        {
            SessionRevoked?.Invoke(sessionToken);
        }
    }

    public void RevokeAccountSessions(long accountId)
    {
        if (accountId <= 0)
        {
            return;
        }

        List<string> revokedTokens;
        lock (_sessionSync)
        {
            revokedTokens = _authenticated
                .Where(entry => entry.Value.AccountId == accountId)
                .Select(entry => entry.Key)
                .ToList();

            foreach (string token in revokedTokens)
            {
                _authenticated.Remove(token);
                _activity.Remove(token);
            }
        }

        if (revokedTokens.Count > 0)
        {
            _logger.LogInformation(
                "Revoked {SessionCount} active session(s) for account {AccountId}.",
                revokedTokens.Count,
                accountId);
        }

        RaiseSessionRevoked(revokedTokens);
    }

    public void RemoveExpiredSessions()
    {
        DateTime nowUtc = _clock.UtcNow;
        List<AuthenticatedSession> expiredAuthenticated;
        List<string> expiredTokens;
        lock (_sessionSync)
        {
            expiredAuthenticated = _authenticated.Values
                .Where(session => HasSessionExpired(
                    session.SessionToken, session.ExpiresAtUtc, nowUtc))
                .ToList();
            expiredTokens = expiredAuthenticated
                .Select(session => session.SessionToken)
                .ToList();

            foreach (string token in expiredTokens)
            {
                _authenticated.Remove(token);
                _activity.Remove(token);
            }
        }

        List<GuestSession> expiredGuests;
        lock (_sessionSync)
        {
            expiredGuests = RemoveExpiredGuestsCore();
            for (int index = 0; index < expiredGuests.Count; index++)
            {
                expiredTokens.Add(expiredGuests[index].SessionToken);
            }
        }

        for (int index = 0; index < expiredAuthenticated.Count; index++)
        {
            _logger.LogInformation(
                "Authenticated session expired for account {AccountId}.",
                expiredAuthenticated[index].AccountId);
        }

        RemoveActivityForTokens(expiredTokens);
        LogExpiredGuests(expiredGuests);
        RaiseSessionRevoked(expiredTokens);
    }

    public void ProcessConnectivityAndExpirations()
    {
        DateTime nowUtc = _clock.UtcNow;
        List<KeyValuePair<string, long?>> disconnected = new List<KeyValuePair<string, long?>>();
        List<string> inactiveTokens = new List<string>();

        lock (_sessionSync)
        {
            foreach (KeyValuePair<string, SessionActivity> entry in _activity)
            {
                TimeSpan idleDuration = nowUtc - entry.Value.LastSeenUtc;
                if (idleDuration >= _inactivityLifetime)
                {
                    inactiveTokens.Add(entry.Key);
                }
                else if (entry.Value.IsConnected && idleDuration >= _connectivityTimeout)
                {
                    entry.Value.IsConnected = false;
                    disconnected.Add(new KeyValuePair<string, long?>(
                        entry.Key,
                        entry.Value.AccountId));
                }
            }
        }

        for (int index = 0; index < disconnected.Count; index++)
        {
            KeyValuePair<string, long?> item = disconnected[index];
            _logger.LogWarning(
                "Session heartbeat missed for account {AccountId}; marking offline.",
                item.Value);
            SessionConnectivityChanged?.Invoke(item.Key, item.Value, false);
        }

        RemoveExpiredSessions();
        for (int index = 0; index < inactiveTokens.Count; index++)
        {
            RevokeSession(inactiveTokens[index]);
        }
    }

    private bool HasSessionExpired(string sessionToken, DateTime expiresAtUtc, DateTime nowUtc)
    {
        bool protectedByActivity =
            _activity.TryGetValue(sessionToken, out SessionActivity? activity)
            && (activity.ActiveMatchIds.Count > 0
                || (activity.IsConnected && activity.ActiveLobbyIds.Count > 0));
        return expiresAtUtc <= nowUtc && !protectedByActivity;
    }

    private bool IsGuestNameInUse(string displayName)
    {
        return _guests.Values.Any(active => string.Equals(
            active.DisplayName,
            displayName,
            StringComparison.OrdinalIgnoreCase));
    }

    private List<GuestSession> RemoveExpiredGuestsCore()
    {
        DateTime nowUtc = _clock.UtcNow;
        List<GuestSession> expired = _guests.Values
            .Where(guest => HasSessionExpired(guest.SessionToken, guest.ExpiresAtUtc, nowUtc))
            .ToList();

        for (int index = 0; index < expired.Count; index++)
        {
            _guests.Remove(expired[index].SessionToken);
        }

        return expired;
    }

    private void LogExpiredGuests(List<GuestSession> expiredGuests)
    {
        for (int index = 0; index < expiredGuests.Count; index++)
        {
            _logger.LogInformation(
                "Guest session expired for {GuestDisplayName}.",
                LogSanitizer.SanitizeText(expiredGuests[index].DisplayName));
        }
    }

    private void RaiseSessionRevoked(List<string> tokens)
    {
        for (int index = 0; index < tokens.Count; index++)
        {
            SessionRevoked?.Invoke(tokens[index]);
        }
    }

    private bool IsSessionCurrentlyActive(string sessionToken)
    {
        SessionResult<AuthenticatedSession> authenticated = FindAuthenticated(sessionToken);
        if (authenticated.Status == SessionStatus.Success)
        {
            return true;
        }

        return IsGuestActive(sessionToken);
    }

    private void RegisterActivity(string sessionToken, long? accountId)
    {
        _activity[sessionToken] = new SessionActivity(accountId, _clock.UtcNow);
    }

    private void RemoveActivityForGuests(List<GuestSession> guests)
    {
        if (guests.Count == 0)
        {
            return;
        }

        lock (_sessionSync)
        {
            for (int index = 0; index < guests.Count; index++)
            {
                _activity.Remove(guests[index].SessionToken);
            }
        }
    }

    private void RemoveActivityForTokens(List<string> tokens)
    {
        if (tokens.Count == 0)
        {
            return;
        }

        lock (_sessionSync)
        {
            for (int index = 0; index < tokens.Count; index++)
            {
                _activity.Remove(tokens[index]);
            }
        }
    }

    private sealed class SessionActivity
    {
        internal SessionActivity(long? accountId, DateTime lastSeenUtc)
        {
            AccountId = accountId;
            LastSeenUtc = lastSeenUtc;
            IsConnected = true;
        }

        internal long? AccountId { get; }

        internal DateTime LastSeenUtc { get; set; }

        internal bool IsConnected { get; set; }

        internal HashSet<long> ActiveMatchIds { get; } = new HashSet<long>();

        internal HashSet<long> ActiveLobbyIds { get; } = new HashSet<long>();
    }
}
