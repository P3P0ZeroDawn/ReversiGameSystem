using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.ServiceModel;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

internal sealed class InMemoryClientWcfHost : IDisposable
{
    private const string ServicesNamespace = "urn:reversi:services:v1";
    private const string ContractsNamespace = "urn:reversi:contracts:v1";
    private const string DiagnosticsNamespace = "urn:reversi:diagnostics:v1";
    private const long ReviewAlphaAccountId = 1L;
    private const long ReviewBetaAccountId = 2L;
    private const string ReviewAlphaDisplayName = "ReviewAlpha";
    private const string ReviewBetaDisplayName = "ReviewBeta";
    private const int CodeLifetimeMinutes = 5;
    private const int FirstPlayerSeatNumber = 1;
    private const int SecondPlayerSeatNumber = 2;
    private const long InitialMatchVersion = 1L;
    private const int BoardSideLength = 8;
    private static readonly (int Row, int Column)[] BoardDirections =
    {
        (-1, -1), (-1, 0), (-1, 1),
        (0, -1), (0, 1),
        (1, -1), (1, 0), (1, 1)
    };

    private readonly string _basePath;
    private readonly List<ServiceHost> _hosts = new List<ServiceHost>();
    private readonly InMemorySessionBackend _sessionBackend = new InMemorySessionBackend();
    private readonly InMemoryFriendshipBackend _friendshipBackend;
    private readonly InMemoryPlayerPreferencesBackend _preferencesBackend;
    private readonly InMemoryMatchBackend _matchBackend;

    internal InMemoryClientWcfHost()
    {
        _basePath = "net.pipe://localhost/ReversiClientTests_" + Guid.NewGuid().ToString("N") + "/";
        _friendshipBackend = new InMemoryFriendshipBackend(_sessionBackend);
        _preferencesBackend = new InMemoryPlayerPreferencesBackend(_sessionBackend);
        _matchBackend = new InMemoryMatchBackend(_sessionBackend);
        _sessionBackend.SessionClosed += _friendshipBackend.NotifySessionClosed;
        _sessionBackend.SessionClosed += _matchBackend.NotifySessionClosed;

        SessionEndpoint = OpenHost<ISessionHostContract>(_sessionBackend, "Session");
        FriendshipEndpoint = OpenHost<IFriendshipHostContract>(_friendshipBackend, "Friendship");
        PlayerPreferencesEndpoint = OpenHost<IPlayerPreferencesHostContract>(
            _preferencesBackend,
            "PlayerPreferences");
        MatchLobbyEndpoint = OpenHost<IMatchLobbyHostContract>(_matchBackend, "MatchLobby");
        MatchCatalogEndpoint = OpenHost<IMatchCatalogHostContract>(
            _matchBackend,
            "MatchCatalog");
        GameplayMatchEndpoint = OpenHost<IGameplayMatchHostContract>(
            _matchBackend,
            "GameplayMatch");
        MatchChatEndpoint = OpenHost<IMatchChatHostContract>(_matchBackend, "MatchChat");
    }

    internal EndpointAddress SessionEndpoint { get; }

    internal EndpointAddress FriendshipEndpoint { get; }

    internal EndpointAddress PlayerPreferencesEndpoint { get; }

    internal EndpointAddress MatchLobbyEndpoint { get; }

    internal EndpointAddress MatchCatalogEndpoint { get; }

    internal EndpointAddress GameplayMatchEndpoint { get; }

    internal EndpointAddress MatchChatEndpoint { get; }

    internal bool RejectChatSubmissions
    {
        get
        {
            return _matchBackend.RejectChatSubmissions;
        }
        set
        {
            _matchBackend.RejectChatSubmissions = value;
        }
    }

    internal string? GameplayFailureOperation
    {
        get
        {
            return _matchBackend.GameplayFailureOperation;
        }
        set
        {
            _matchBackend.GameplayFailureOperation = value;
        }
    }

    internal static NetNamedPipeBinding CreateBinding()
    {
        return new NetNamedPipeBinding(NetNamedPipeSecurityMode.None)
        {
            OpenTimeout = TimeSpan.FromSeconds(10),
            CloseTimeout = TimeSpan.FromSeconds(5),
            SendTimeout = TimeSpan.FromSeconds(10),
            ReceiveTimeout = TimeSpan.FromSeconds(15)
        };
    }

    public void Dispose()
    {
        for (int index = _hosts.Count - 1; index >= 0; index--)
        {
            ServiceHost host = _hosts[index];
            try
            {
                if (host.State == CommunicationState.Opened)
                {
                    host.Close();
                }
                else
                {
                    host.Abort();
                }
            }
            catch (CommunicationException)
            {
                host.Abort();
            }
            catch (TimeoutException)
            {
                host.Abort();
            }
        }

        _hosts.Clear();
    }

    private EndpointAddress OpenHost<TContract>(object singleton, string relativePath)
    {
        Uri baseAddress = new Uri(_basePath);
        ServiceHost host = new ServiceHost(singleton, baseAddress);
        host.AddServiceEndpoint(typeof(TContract), CreateBinding(), relativePath);
        host.Open();
        _hosts.Add(host);
        return new EndpointAddress(new Uri(baseAddress, relativePath));
    }

    [ServiceContract(Name = "ISessionService", Namespace = ServicesNamespace)]
    private interface ISessionHostContract
    {
        [OperationContract]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.IssuedVerificationCode RequestLoginCode(
            string loginIdentifier, string password);

        [OperationContract]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.AuthenticatedSession CompleteLogin(string loginIdentifier,
            string verificationCode);

        [OperationContract]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.GuestSession OpenGuestSession(string displayName);

        [OperationContract]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public void CloseSession(string sessionToken);

        [OperationContract]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public void ReportSessionHeartbeat(string sessionToken);
    }

    [ServiceContract(
        Name = "IFriendshipService",
        Namespace = ServicesNamespace,
        CallbackContract = typeof(Proxy.IFriendshipServiceCallback))]
    private interface IFriendshipHostContract
    {
        [OperationContract]
        [FaultContract(typeof(Proxy.FriendshipFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public void OpenFriendshipChannel(string sessionToken);

        [OperationContract]
        [FaultContract(typeof(Proxy.FriendshipFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.PlayerSummary[] FindPlayers(string sessionToken, string searchText);

        [OperationContract]
        [FaultContract(typeof(Proxy.FriendshipFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.FriendRequest SendFriendRequest(string sessionToken, long recipientAccountId);

        [OperationContract]
        [FaultContract(typeof(Proxy.FriendshipFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.FriendRequest[] GetPendingFriendRequests(string sessionToken);

        [OperationContract]
        [FaultContract(typeof(Proxy.FriendshipFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public void RespondToFriendRequest(string sessionToken, string requestId, bool accept);

        [OperationContract]
        [FaultContract(typeof(Proxy.FriendshipFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.FriendSummary[] GetFriends(string sessionToken);

        [OperationContract]
        [FaultContract(typeof(Proxy.FriendshipFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public void RemoveFriend(string sessionToken, long friendAccountId);
    }

    [ServiceContract(Name = "IPlayerPreferencesService", Namespace = ServicesNamespace)]
    private interface IPlayerPreferencesHostContract
    {
        [OperationContract]
        [FaultContract(typeof(Proxy.PreferencesFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.PlayerPreferences GetPlayerPreferences(string sessionToken);

        [OperationContract]
        [FaultContract(typeof(Proxy.PreferencesFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public void UpdatePlayerPreferences(string sessionToken,
            Proxy.PlayerPreferences preferences);

        [OperationContract]
        [FaultContract(typeof(Proxy.PreferencesFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.ImageContent GetBoardBackground(string sessionToken);

        [OperationContract]
        [FaultContract(typeof(Proxy.PreferencesFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public void ChangeBoardBackground(string sessionToken, Proxy.ImageContent image);
    }

    [ServiceContract(
        Name = "IMatchLobbyService",
        Namespace = ServicesNamespace,
        CallbackContract = typeof(Proxy.IMatchLobbyServiceCallback))]
    private interface IMatchLobbyHostContract
    {
        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public void OpenLobbyChannel(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.LobbySnapshot CreateMatch(
            string sessionToken,
            Proxy.MatchConfiguration configuration);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.FriendshipFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.LobbySnapshot InviteToMatch(
            string sessionToken,
            long friendAccountId,
            Proxy.MatchConfiguration configuration);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.AvailableMatch[] GetAvailableMatches(string sessionToken);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.LobbySnapshot JoinMatch(string sessionToken, string matchCode);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.LobbySnapshot ChangeTurnDuration(
            string sessionToken,
            long matchId,
            int turnDurationSeconds);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.MatchStateSnapshot StartSystemMatch(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public void CancelMatch(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.LobbySnapshot? GetLobbyState(string sessionToken, long matchId);
    }

    [ServiceContract(
        Name = "IMatchCatalogService",
        Namespace = ServicesNamespace,
        CallbackContract = typeof(Proxy.IMatchCatalogServiceCallback))]
    private interface IMatchCatalogHostContract
    {
        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public void OpenCatalogChannel(string sessionToken);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public void CloseCatalogChannel(string sessionToken);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.AvailableMatch[] GetAvailableMatches(string sessionToken);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.MatchInformation[] GetObservableMatches(string sessionToken);
    }

    [ServiceContract(
        Name = "IGameplayMatchService",
        Namespace = ServicesNamespace,
        CallbackContract = typeof(Proxy.IGameplayMatchServiceCallback))]
    private interface IGameplayMatchHostContract
    {
        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public void OpenMatchChannel(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.MatchInformation GetMatchInformation(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.MatchInformation[] GetObservableMatches(string sessionToken);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.MatchStateSnapshot GetMatchState(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.MatchStateSnapshot PlacePiece(string sessionToken,
            Proxy.PiecePlacement placement);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.MatchConclusion ForfeitMatch(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.MatchStateSnapshot ObserveMatch(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.MatchHistoryResult GetMatchHistory(string sessionToken);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.MatchDetails GetMatchDetails(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.MoveRecord[] GetMoveHistory(string sessionToken, long matchId);
    }

    [ServiceContract(
        Name = "IMatchChatService",
        Namespace = ServicesNamespace,
        CallbackContract = typeof(Proxy.IMatchChatServiceCallback))]
    private interface IMatchChatHostContract
    {
        [OperationContract]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public void OpenChatChannel(string sessionToken, long matchId);

        [OperationContract]
        [FaultContract(typeof(Proxy.ChatFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.MatchChatEntry SendChatMessage(string sessionToken, long matchId,
            string content);

        [OperationContract]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.MatchFault), Namespace = ContractsNamespace)]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = DiagnosticsNamespace)]
        public Proxy.MatchChatEntry[] GetChatHistory(string sessionToken, long matchId);
    }

    [ServiceBehavior(
        InstanceContextMode = InstanceContextMode.Single,
        ConcurrencyMode = ConcurrencyMode.Multiple)]
    private sealed class InMemorySessionBackend : ISessionHostContract
    {
        private readonly object _sync = new object();
        private readonly Dictionary<string, Proxy.AuthenticatedSession> _authenticated =
            new Dictionary<string, Proxy.AuthenticatedSession>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _guestTokens =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> _reservedGuestNames =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal event Action<long>? SessionClosed;

        public Proxy.IssuedVerificationCode RequestLoginCode(
            string loginIdentifier, string password)
        {
            return new Proxy.IssuedVerificationCode
            {
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(CodeLifetimeMinutes)
            };
        }

        public Proxy.AuthenticatedSession CompleteLogin(
            string loginIdentifier,
            string verificationCode)
        {
            long accountId;
            string username;
            if (string.Equals(loginIdentifier, ReviewAlphaDisplayName, StringComparison.Ordinal)
                && string.Equals(verificationCode, "000001", StringComparison.Ordinal))
            {
                accountId = ReviewAlphaAccountId;
                username = ReviewAlphaDisplayName;
            }
            else if (string.Equals(loginIdentifier, ReviewBetaDisplayName, StringComparison.Ordinal)
                && string.Equals(verificationCode, "000002", StringComparison.Ordinal))
            {
                accountId = ReviewBetaAccountId;
                username = ReviewBetaDisplayName;
            }
            else
            {
                throw new FaultException<Proxy.SessionFault>(
                    new Proxy.SessionFault
                    {
                        Reason = Proxy.SessionFailure.InvalidVerificationCode
                    });
            }

            string token = "auth-" + Guid.NewGuid().ToString("N");
            Proxy.AuthenticatedSession session = new Proxy.AuthenticatedSession
            {
                SessionToken = token,
                Account = new Proxy.AccountReference
                {
                    AccountId = accountId,
                    Username = username
                },
                EmailAddress = username.ToLowerInvariant() + "@example.com",
                PreferredLocaleCode = "en-US",
                ExpiresAtUtc = DateTime.UtcNow.AddHours(1)
            };

            lock (_sync)
            {
                _authenticated[token] = session;
            }

            return session;
        }

        public Proxy.GuestSession OpenGuestSession(string displayName)
        {
            string normalized = "Guest-" + (displayName ?? string.Empty).Trim();
            lock (_sync)
            {
                if (_reservedGuestNames.Contains(normalized))
                {
                    throw new FaultException<Proxy.SessionFault>(
                        new Proxy.SessionFault
                        {
                            Reason = Proxy.SessionFailure.GuestNameUnavailable
                        });
                }

                string token = "guest-" + Guid.NewGuid().ToString("N");
                _reservedGuestNames.Add(normalized);
                _guestTokens[token] = normalized;
                return new Proxy.GuestSession
                {
                    SessionToken = token,
                    DisplayName = normalized,
                    ExpiresAtUtc = DateTime.UtcNow.AddHours(1)
                };
            }
        }

        public void CloseSession(string sessionToken)
        {
            long? closedAccountId = null;
            lock (_sync)
            {
                if (_guestTokens.TryGetValue(sessionToken, out string? guestName))
                {
                    _guestTokens.Remove(sessionToken);
                    _reservedGuestNames.Remove(guestName);
                }

                if (_authenticated.TryGetValue(
                    sessionToken,
                    out Proxy.AuthenticatedSession? session))
                {
                    _authenticated.Remove(sessionToken);
                    if (!_authenticated.Values.Any(
                        item => item.Account.AccountId == session.Account.AccountId))
                    {
                        closedAccountId = session.Account.AccountId;
                    }
                }
            }

            if (closedAccountId.HasValue)
            {
                SessionClosed?.Invoke(closedAccountId.Value);
            }
        }

        public void ReportSessionHeartbeat(string sessionToken)
        {
            if (string.IsNullOrWhiteSpace(sessionToken))
            {
                throw new FaultException<Proxy.SessionFault>(
                    new Proxy.SessionFault { Reason = Proxy.SessionFailure.MissingSessionToken });
            }

            lock (_sync)
            {
                if (_guestTokens.ContainsKey(sessionToken)
                    || _authenticated.ContainsKey(sessionToken))
                {
                    return;
                }
            }

            throw new FaultException<Proxy.SessionFault>(
                new Proxy.SessionFault { Reason = Proxy.SessionFailure.InvalidSession });
        }

        internal long RequireAuthenticatedAccount(string sessionToken)
        {
            if (string.IsNullOrWhiteSpace(sessionToken))
            {
                throw new FaultException<Proxy.SessionFault>(
                    new Proxy.SessionFault { Reason = Proxy.SessionFailure.MissingSessionToken });
            }

            lock (_sync)
            {
                if (_authenticated.TryGetValue(
                    sessionToken,
                    out Proxy.AuthenticatedSession? session))
                {
                    return session.Account.AccountId;
                }
            }

            throw new FaultException<Proxy.SessionFault>(
                new Proxy.SessionFault { Reason = Proxy.SessionFailure.InvalidSession });
        }

        internal static string GetDisplayName(long accountId)
        {
            return accountId == ReviewAlphaAccountId
                ? ReviewAlphaDisplayName
                : ReviewBetaDisplayName;
        }

        internal static long GetPeerAccountId(long accountId)
        {
            return accountId == ReviewAlphaAccountId
                ? ReviewBetaAccountId
                : ReviewAlphaAccountId;
        }
    }

    [ServiceBehavior(
        InstanceContextMode = InstanceContextMode.Single,
        ConcurrencyMode = ConcurrencyMode.Multiple)]
    private sealed class InMemoryFriendshipBackend : IFriendshipHostContract
    {
        private readonly InMemorySessionBackend _sessions;
        private readonly ConcurrentDictionary<long, Proxy.IFriendshipServiceCallback> _callbacks =
            new ConcurrentDictionary<long, Proxy.IFriendshipServiceCallback>();
        private readonly ConcurrentDictionary<long, bool> _online =
            new ConcurrentDictionary<long, bool>();

        internal InMemoryFriendshipBackend(InMemorySessionBackend sessions)
        {
            _sessions = sessions;
        }

        public void OpenFriendshipChannel(string sessionToken)
        {
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            Proxy.IFriendshipServiceCallback callback =
                OperationContext.Current.GetCallbackChannel<Proxy.IFriendshipServiceCallback>();
            _callbacks[accountId] = callback;
            _online[accountId] = true;
            NotifyFriend(accountId, Proxy.FriendChange.Connected);
        }

        public Proxy.FriendSummary[] GetFriends(string sessionToken)
        {
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            long friendId = InMemorySessionBackend.GetPeerAccountId(accountId);
            string friendName = InMemorySessionBackend.GetDisplayName(friendId);
            bool isOnline = _online.TryGetValue(friendId, out bool online) && online;
            return new[]
            {
                new Proxy.FriendSummary
                {
                    Account = new Proxy.AccountReference
                    {
                        AccountId = friendId,
                        Username = friendName
                    },
                    IsOnline = isOnline,
                    HasProfileImage = false
                }
            };
        }

        public Proxy.PlayerSummary[] FindPlayers(string sessionToken, string searchText)
        {
            return Array.Empty<Proxy.PlayerSummary>();
        }

        public Proxy.FriendRequest SendFriendRequest(string sessionToken, long recipientAccountId)
        {
            throw new NotSupportedException();
        }

        public Proxy.FriendRequest[] GetPendingFriendRequests(string sessionToken)
        {
            return Array.Empty<Proxy.FriendRequest>();
        }

        public void RespondToFriendRequest(string sessionToken, string requestId, bool accept)
        {
        }

        public void RemoveFriend(string sessionToken, long friendAccountId)
        {
        }

        internal void NotifySessionClosed(long accountId)
        {
            _online[accountId] = false;
            _callbacks.TryRemove(accountId, out _);
            NotifyFriend(accountId, Proxy.FriendChange.Disconnected);
        }

        private void NotifyFriend(long accountId, Proxy.FriendChange change)
        {
            long friendId = InMemorySessionBackend.GetPeerAccountId(accountId);
            if (_callbacks.TryGetValue(friendId, out Proxy.IFriendshipServiceCallback? callback))
            {
                try
                {
                    callback.OnFriendChanged(accountId, change);
                }
                catch (CommunicationException)
                {
                    _callbacks.TryRemove(friendId, out _);
                }
            }
        }
    }

    [ServiceBehavior(
        InstanceContextMode = InstanceContextMode.Single,
        ConcurrencyMode = ConcurrencyMode.Multiple)]
    private sealed class InMemoryPlayerPreferencesBackend : IPlayerPreferencesHostContract
    {
        private readonly InMemorySessionBackend _sessions;
        private readonly ConcurrentDictionary<long, Proxy.PlayerPreferences> _preferences =
            new ConcurrentDictionary<long, Proxy.PlayerPreferences>();

        internal InMemoryPlayerPreferencesBackend(InMemorySessionBackend sessions)
        {
            _sessions = sessions;
        }

        public Proxy.PlayerPreferences GetPlayerPreferences(string sessionToken)
        {
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            return _preferences.GetOrAdd(
                accountId,
                _ => new Proxy.PlayerPreferences
                {
                    PreferredLocaleCode = "es-MX",
                    PieceStyleCode = "Classic",
                    TimeZoneId = "UTC",
                    UseCustomBoardBackground = false
                });
        }

        public void UpdatePlayerPreferences(
            string sessionToken,
            Proxy.PlayerPreferences preferences)
        {
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            _preferences[accountId] = preferences;
        }

        public Proxy.ImageContent GetBoardBackground(string sessionToken)
        {
            _sessions.RequireAuthenticatedAccount(sessionToken);
            return new Proxy.ImageContent
            {
                MediaType = "image/png",
                Content = Array.Empty<byte>()
            };
        }

        public void ChangeBoardBackground(string sessionToken, Proxy.ImageContent image)
        {
            _sessions.RequireAuthenticatedAccount(sessionToken);
        }
    }

    [ServiceBehavior(
        InstanceContextMode = InstanceContextMode.Single,
        ConcurrencyMode = ConcurrencyMode.Multiple)]
    private sealed class InMemoryMatchBackend :
        IMatchLobbyHostContract,
        IGameplayMatchHostContract,
        IMatchChatHostContract,
        IMatchCatalogHostContract
    {
        private sealed class MatchRecordState
        {
            internal long _matchId;
            internal string _matchCode = string.Empty;
            internal Proxy.MatchConfiguration _configuration = new Proxy.MatchConfiguration();
            internal Proxy.MatchState _state;
            internal List<Proxy.MatchParticipantSummary> _participants =
                new List<Proxy.MatchParticipantSummary>();
            internal Proxy.BoardCellState[] _board = new Proxy.BoardCellState[64];
            internal long _version;
            internal int? _currentTurnSeatNumber;
            internal Dictionary<long, Proxy.IGameplayMatchServiceCallback> _gameplayCallbacks =
                new Dictionary<long, Proxy.IGameplayMatchServiceCallback>();
            internal Dictionary<long, Proxy.IMatchChatServiceCallback> _chatCallbacks =
                new Dictionary<long, Proxy.IMatchChatServiceCallback>();
            internal List<Proxy.MatchChatEntry> _chatMessages = new List<Proxy.MatchChatEntry>();
        }

        private readonly InMemorySessionBackend _sessions;
        private readonly object _sync = new object();
        private readonly Dictionary<long, MatchRecordState> _matches =
            new Dictionary<long, MatchRecordState>();
        private readonly Dictionary<long, Proxy.IMatchLobbyServiceCallback> _lobbyCallbacks =
            new Dictionary<long, Proxy.IMatchLobbyServiceCallback>();
        private long _nextMatchId = 100L;

        internal InMemoryMatchBackend(InMemorySessionBackend sessions)
        {
            _sessions = sessions;
        }

        internal bool RejectChatSubmissions { get; set; }
        internal string? GameplayFailureOperation { get; set; }

        public void OpenLobbyChannel(string sessionToken, long matchId)
        {
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            Proxy.IMatchLobbyServiceCallback callback =
                OperationContext.Current.GetCallbackChannel<Proxy.IMatchLobbyServiceCallback>();
            lock (_sync)
            {
                _lobbyCallbacks[accountId] = callback;
            }
        }

        public void OpenCatalogChannel(string sessionToken)
        {
            _sessions.RequireAuthenticatedAccount(sessionToken);
        }

        public void CloseCatalogChannel(string sessionToken)
        {
            _sessions.RequireAuthenticatedAccount(sessionToken);
        }

        public Proxy.LobbySnapshot CreateMatch(
            string sessionToken,
            Proxy.MatchConfiguration configuration)
        {
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            Proxy.IMatchLobbyServiceCallback callback =
                OperationContext.Current.GetCallbackChannel<Proxy.IMatchLobbyServiceCallback>();
            lock (_sync)
            {
                _lobbyCallbacks[accountId] = callback;
                long matchId = ++_nextMatchId;
                MatchRecordState match = new MatchRecordState
                {
                    _matchId = matchId,
                    _matchCode = "M" + matchId,
                    _configuration = configuration,
                    _state = Proxy.MatchState.Waiting,
                    _participants = new List<Proxy.MatchParticipantSummary>
                    {
                        new Proxy.MatchParticipantSummary
                        {
                            SeatNumber = FirstPlayerSeatNumber,
                            Kind = Proxy.ParticipantKind.Registered,
                            AccountId = accountId,
                            DisplayName = InMemorySessionBackend.GetDisplayName(accountId)
                        }
                    }
                };
                _matches[matchId] = match;
                return ToLobbySnapshot(match);
            }
        }

        public Proxy.LobbySnapshot InviteToMatch(
            string sessionToken,
            long friendAccountId,
            Proxy.MatchConfiguration configuration)
        {
            throw new NotSupportedException();
        }

        public Proxy.AvailableMatch[] GetAvailableMatches(string sessionToken)
        {
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            lock (_sync)
            {
                return _matches.Values
                    .Where(match => match._state == Proxy.MatchState.Waiting
                        && !match._participants.Any(player => player.AccountId == accountId))
                    .Select(match => new Proxy.AvailableMatch
                    {
                        MatchCode = match._matchCode,
                        CreatorDisplayName = match._participants[0].DisplayName,
                        TurnDurationSeconds = match._configuration.TurnDurationSeconds
                    })
                    .ToArray();
            }
        }

        public Proxy.LobbySnapshot JoinMatch(string sessionToken, string matchCode)
        {
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            Proxy.MatchStateSnapshot startedState;
            Proxy.LobbySnapshot lobbySnapshot;
            Proxy.IMatchLobbyServiceCallback? creatorCallback = null;

            lock (_sync)
            {
                MatchRecordState? match = _matches.Values.FirstOrDefault(
                    item => string.Equals(item._matchCode, matchCode, StringComparison.Ordinal)
                        && item._state == Proxy.MatchState.Waiting);
                if (match == null)
                {
                    throw new FaultException<Proxy.MatchFault>(
                        new Proxy.MatchFault { Reason = Proxy.MatchFailure.MatchCodeUnavailable });
                }

                match._participants.Add(new Proxy.MatchParticipantSummary
                {
                    SeatNumber = SecondPlayerSeatNumber,
                    Kind = Proxy.ParticipantKind.Registered,
                    AccountId = accountId,
                    DisplayName = InMemorySessionBackend.GetDisplayName(accountId)
                });
                InitializeBoard(match);
                startedState = ToMatchStateSnapshot(match);
                lobbySnapshot = ToLobbySnapshot(match);

                long? creatorId = match._participants[0].AccountId;
                if (creatorId.HasValue)
                {
                    _lobbyCallbacks.TryGetValue(creatorId.Value, out creatorCallback);
                }
            }

            if (creatorCallback != null)
            {
                try
                {
                    creatorCallback.OnMatchStarted(startedState);
                }
                catch (CommunicationException)
                {
                    RemoveLobbyCallback(creatorCallback);
                }
            }

            return lobbySnapshot;
        }

        public Proxy.LobbySnapshot ChangeTurnDuration(
            string sessionToken,
            long matchId,
            int turnDurationSeconds)
        {
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            lock (_sync)
            {
                MatchRecordState match = RequireParticipantMatch(accountId, matchId);
                match._configuration.TurnDurationSeconds = turnDurationSeconds;
                return ToLobbySnapshot(match);
            }
        }

        public Proxy.MatchStateSnapshot StartSystemMatch(string sessionToken, long matchId)
        {
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            lock (_sync)
            {
                MatchRecordState match = RequireParticipantMatch(accountId, matchId);
                match._participants.Add(new Proxy.MatchParticipantSummary
                {
                    SeatNumber = SecondPlayerSeatNumber,
                    Kind = Proxy.ParticipantKind.System,
                    AccountId = null,
                    DisplayName = "System"
                });
                InitializeBoard(match);
                return ToMatchStateSnapshot(match);
            }
        }

        public void CancelMatch(string sessionToken, long matchId)
        {
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            lock (_sync)
            {
                MatchRecordState match = RequireParticipantMatch(accountId, matchId);
                match._state = Proxy.MatchState.Cancelled;
            }
        }

        public Proxy.LobbySnapshot? GetLobbyState(string sessionToken, long matchId)
        {
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            lock (_sync)
            {
                MatchRecordState match = RequireParticipantMatch(accountId, matchId);
                return ToLobbySnapshot(match);
            }
        }

        public void OpenMatchChannel(string sessionToken, long matchId)
        {
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            Proxy.IGameplayMatchServiceCallback callback =
                OperationContext.Current.GetCallbackChannel<Proxy.IGameplayMatchServiceCallback>();
            List<(Proxy.IGameplayMatchServiceCallback Callback, int SeatNumber)> notifications =
                new List<(Proxy.IGameplayMatchServiceCallback, int)>();
            int callerSeat;

            lock (_sync)
            {
                MatchRecordState match = RequireParticipantMatch(accountId, matchId);
                callerSeat = match._participants
                    .First(player => player.AccountId == accountId)
                    .SeatNumber;
                match._gameplayCallbacks[accountId] = callback;

                foreach (Proxy.MatchParticipantSummary participant in match._participants)
                {
                    if (participant.AccountId.HasValue
                        && match._gameplayCallbacks.ContainsKey(participant.AccountId.Value))
                    {
                        notifications.Add((callback, participant.SeatNumber));
                    }
                }

                foreach (KeyValuePair<long, Proxy.IGameplayMatchServiceCallback> entry
                    in match._gameplayCallbacks)
                {
                    if (entry.Key != accountId)
                    {
                        notifications.Add((entry.Value, callerSeat));
                    }
                }
            }

            foreach ((Proxy.IGameplayMatchServiceCallback Callback, int SeatNumber) notification
                in notifications)
            {
                try
                {
                    notification.Callback.OnParticipantConnectionChanged(
                        matchId, notification.SeatNumber, true);
                }
                catch (CommunicationException)
                {
                    RemoveGameplayCallback(matchId, notification.Callback);
                }
            }
        }

        public Proxy.MatchInformation GetMatchInformation(string sessionToken, long matchId)
        {
            RejectGameplayOperation(nameof(GetMatchInformation));
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            lock (_sync)
            {
                MatchRecordState match = RequireParticipantMatch(accountId, matchId);
                int seat = match._participants
                    .First(player => player.AccountId == accountId)
                    .SeatNumber;
                return new Proxy.MatchInformation
                {
                    MatchId = match._matchId,
                    Participants = match._participants.ToArray(),
                    AssignedSeatNumber = seat,
                    TurnDurationSeconds = match._configuration.TurnDurationSeconds
                };
            }
        }

        public Proxy.MatchInformation[] GetObservableMatches(string sessionToken)
        {
            _sessions.RequireAuthenticatedAccount(sessionToken);
            return Array.Empty<Proxy.MatchInformation>();
        }

        public Proxy.MatchStateSnapshot GetMatchState(string sessionToken, long matchId)
        {
            RejectGameplayOperation(nameof(GetMatchState));
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            lock (_sync)
            {
                MatchRecordState match = RequireParticipantMatch(accountId, matchId);
                return ToMatchStateSnapshot(match);
            }
        }

        public Proxy.MatchStateSnapshot PlacePiece(
            string sessionToken,
            Proxy.PiecePlacement placement)
        {
            RejectGameplayOperation(nameof(PlacePiece));
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            Proxy.MatchStateSnapshot snapshot;
            Proxy.IGameplayMatchServiceCallback[] callbacks;

            lock (_sync)
            {
                MatchRecordState match = RequireParticipantMatch(accountId, placement.MatchId);
                int callerSeat = match._participants
                    .First(player => player.AccountId == accountId)
                    .SeatNumber;
                if (match._currentTurnSeatNumber != callerSeat)
                {
                    throw new FaultException<Proxy.MatchFault>(
                        new Proxy.MatchFault { Reason = Proxy.MatchFailure.NotPlayersTurn });
                }

                ApplyReversiMove(match, placement.Row, placement.Column, callerSeat);
                match._version++;
                match._currentTurnSeatNumber = GetOpponentSeatNumber(callerSeat);
                snapshot = ToMatchStateSnapshot(match);
                callbacks = match._gameplayCallbacks.Values.ToArray();
            }

            foreach (Proxy.IGameplayMatchServiceCallback callback in callbacks)
            {
                try
                {
                    callback.OnMatchStateChanged(snapshot);
                }
                catch (CommunicationException)
                {
                    RemoveGameplayCallback(placement.MatchId, callback);
                }
            }

            return snapshot;
        }

        public Proxy.MatchConclusion ForfeitMatch(string sessionToken, long matchId)
        {
            RejectGameplayOperation(nameof(ForfeitMatch));
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            lock (_sync)
            {
                MatchRecordState match = RequireParticipantMatch(accountId, matchId);
                int callerSeat = match._participants
                    .First(player => player.AccountId == accountId)
                    .SeatNumber;
                match._state = Proxy.MatchState.Finished;
                match._version++;
                return new Proxy.MatchConclusion
                {
                    MatchId = match._matchId,
                    MatchStateVersion = match._version,
                    Reason = Proxy.MatchEndReason.Abandonment,
                    AbandoningSeatNumber = callerSeat,
                    WinnerSeatNumber = GetOpponentSeatNumber(callerSeat),
                    BlackPieceCount = match._board.Count(
                        cell => cell == Proxy.BoardCellState.Black),
                    WhitePieceCount = match._board.Count(
                        cell => cell == Proxy.BoardCellState.White),
                    EndedAtUtc = DateTime.UtcNow
                };
            }
        }

        public Proxy.MatchStateSnapshot ObserveMatch(string sessionToken, long matchId)
        {
            throw new NotSupportedException();
        }

        public Proxy.MatchHistoryResult GetMatchHistory(string sessionToken)
        {
            return new Proxy.MatchHistoryResult { Matches = Array.Empty<Proxy.MatchSummary>() };
        }

        public Proxy.MatchDetails GetMatchDetails(string sessionToken, long matchId)
        {
            throw new NotSupportedException();
        }

        public Proxy.MoveRecord[] GetMoveHistory(string sessionToken, long matchId)
        {
            return Array.Empty<Proxy.MoveRecord>();
        }

        public void OpenChatChannel(string sessionToken, long matchId)
        {
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            Proxy.IMatchChatServiceCallback callback =
                OperationContext.Current.GetCallbackChannel<Proxy.IMatchChatServiceCallback>();
            lock (_sync)
            {
                MatchRecordState match = RequireParticipantMatch(accountId, matchId);
                match._chatCallbacks[accountId] = callback;
            }
        }

        public Proxy.MatchChatEntry SendChatMessage(
            string sessionToken,
            long matchId,
            string content)
        {
            RejectGameplayOperation(nameof(SendChatMessage));
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            if (RejectChatSubmissions)
            {
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
            }
            string trimmed = (content ?? string.Empty).Trim();
            if (string.Equals(trimmed, "blockedword", StringComparison.OrdinalIgnoreCase))
            {
                throw new FaultException<Proxy.ChatFault>(
                    new Proxy.ChatFault { Reason = Proxy.ChatFailure.MessageBlocked });
            }

            Proxy.MatchChatEntry entry;
            Proxy.IMatchChatServiceCallback[] callbacks;
            lock (_sync)
            {
                MatchRecordState match = RequireParticipantMatch(accountId, matchId);
                int callerSeat = match._participants
                    .First(player => player.AccountId == accountId)
                    .SeatNumber;
                entry = new Proxy.MatchChatEntry
                {
                    MatchId = match._matchId,
                    MessageNumber = match._chatMessages.Count + 1,
                    SenderSeatNumber = callerSeat,
                    Content = trimmed,
                    SentAtUtc = DateTime.UtcNow
                };
                match._chatMessages.Add(entry);
                callbacks = match._chatCallbacks.Values.ToArray();
            }

            foreach (Proxy.IMatchChatServiceCallback callback in callbacks)
            {
                try
                {
                    callback.OnChatMessageReceived(entry);
                }
                catch (CommunicationException)
                {
                    RemoveChatCallback(matchId, callback);
                }
            }

            return entry;
        }

        public Proxy.MatchChatEntry[] GetChatHistory(string sessionToken, long matchId)
        {
            RejectGameplayOperation(nameof(GetChatHistory));
            long accountId = _sessions.RequireAuthenticatedAccount(sessionToken);
            lock (_sync)
            {
                MatchRecordState match = RequireParticipantMatch(accountId, matchId);
                return match._chatMessages.ToArray();
            }
        }

        internal void NotifySessionClosed(long accountId)
        {
            List<(long MatchId, int SeatNumber, Proxy.IGameplayMatchServiceCallback Callback)>
                notifications =
                    new List<(long, int, Proxy.IGameplayMatchServiceCallback)>();

            lock (_sync)
            {
                _lobbyCallbacks.Remove(accountId);
                foreach (MatchRecordState match in _matches.Values)
                {
                    match._gameplayCallbacks.Remove(accountId);
                    match._chatCallbacks.Remove(accountId);
                    Proxy.MatchParticipantSummary? participant = match._participants
                        .FirstOrDefault(player => player.AccountId == accountId);
                    if (participant != null && match._state == Proxy.MatchState.InProgress)
                    {
                        foreach (Proxy.IGameplayMatchServiceCallback callback
                            in match._gameplayCallbacks.Values)
                        {
                            notifications.Add((match._matchId, participant.SeatNumber, callback));
                        }
                    }
                }
            }

            foreach ((long MatchId, int SeatNumber, Proxy.IGameplayMatchServiceCallback Callback)
                notification in notifications)
            {
                try
                {
                    notification.Callback.OnParticipantConnectionChanged(
                        notification.MatchId, notification.SeatNumber, false);
                }
                catch (CommunicationException)
                {
                    RemoveGameplayCallback(notification.MatchId, notification.Callback);
                }
            }
        }

        private void RemoveLobbyCallback(Proxy.IMatchLobbyServiceCallback callback)
        {
            lock (_sync)
            {
                long[] disconnectedAccounts = _lobbyCallbacks
                    .Where(entry => ReferenceEquals(entry.Value, callback))
                    .Select(entry => entry.Key)
                    .ToArray();
                foreach (long accountId in disconnectedAccounts)
                {
                    _lobbyCallbacks.Remove(accountId);
                }
            }
        }

        private void RejectGameplayOperation(string operation)
        {
            if (GameplayFailureOperation == operation)
            {
                string correlationId = OperationContext.Current.IncomingMessageHeaders
                    .GetHeader<string>("CorrelationId", DiagnosticsNamespace);
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault
                {
                    CorrelationId = correlationId
                });
            }
        }

        private void RemoveGameplayCallback(long matchId,
            Proxy.IGameplayMatchServiceCallback callback)
        {
            lock (_sync)
            {
                if (_matches.TryGetValue(matchId, out MatchRecordState? match))
                {
                    long[] disconnectedAccounts = match._gameplayCallbacks
                        .Where(entry => ReferenceEquals(entry.Value, callback))
                        .Select(entry => entry.Key)
                        .ToArray();
                    foreach (long accountId in disconnectedAccounts)
                    {
                        match._gameplayCallbacks.Remove(accountId);
                    }
                }
            }
        }

        private void RemoveChatCallback(long matchId, Proxy.IMatchChatServiceCallback callback)
        {
            lock (_sync)
            {
                if (_matches.TryGetValue(matchId, out MatchRecordState? match))
                {
                    long[] disconnectedAccounts = match._chatCallbacks
                        .Where(entry => ReferenceEquals(entry.Value, callback))
                        .Select(entry => entry.Key)
                        .ToArray();
                    foreach (long accountId in disconnectedAccounts)
                    {
                        match._chatCallbacks.Remove(accountId);
                    }
                }
            }
        }

        private static int GetOpponentSeatNumber(int seatNumber)
        {
            return seatNumber == FirstPlayerSeatNumber
                ? SecondPlayerSeatNumber
                : FirstPlayerSeatNumber;
        }

        private MatchRecordState RequireParticipantMatch(long accountId, long matchId)
        {
            if (!_matches.TryGetValue(matchId, out MatchRecordState? match))
            {
                throw new FaultException<Proxy.MatchFault>(
                    new Proxy.MatchFault { Reason = Proxy.MatchFailure.MatchNotFound });
            }

            if (!match._participants.Any(player => player.AccountId == accountId))
            {
                throw new FaultException<Proxy.MatchFault>(
                    new Proxy.MatchFault { Reason = Proxy.MatchFailure.Unauthorized });
            }

            return match;
        }

        private static void InitializeBoard(MatchRecordState match)
        {
            Array.Clear(match._board, 0, match._board.Length);
            match._board[27] = Proxy.BoardCellState.White;
            match._board[28] = Proxy.BoardCellState.Black;
            match._board[35] = Proxy.BoardCellState.Black;
            match._board[36] = Proxy.BoardCellState.White;
            match._state = Proxy.MatchState.InProgress;
            match._version = InitialMatchVersion;
            match._currentTurnSeatNumber = FirstPlayerSeatNumber;
        }

        private static void ApplyReversiMove(
            MatchRecordState match,
            int row,
            int column,
            int seatNumber)
        {
            Proxy.BoardCellState pieceColor = seatNumber == FirstPlayerSeatNumber
                ? Proxy.BoardCellState.Black : Proxy.BoardCellState.White;
            match._board[(row * BoardSideLength) + column] = pieceColor;
            foreach ((int Row, int Column) direction in BoardDirections)
            {
                FlipCapturedLine(match, (row, column), direction, pieceColor);
            }
        }

        private static void FlipCapturedLine(MatchRecordState match,
            (int Row, int Column) origin, (int Row, int Column) direction,
            Proxy.BoardCellState pieceColor)
        {
            Proxy.BoardCellState opponentColor = pieceColor == Proxy.BoardCellState.Black
                ? Proxy.BoardCellState.White : Proxy.BoardCellState.Black;
            List<int> capturedPositions = new List<int>();
            int row = origin.Row + direction.Row;
            int column = origin.Column + direction.Column;
            while (IsInsideBoard(row, column)
                && match._board[(row * BoardSideLength) + column] == opponentColor)
            {
                capturedPositions.Add((row * BoardSideLength) + column);
                row += direction.Row;
                column += direction.Column;
            }
            if (capturedPositions.Count == 0 || !IsInsideBoard(row, column)
                || match._board[(row * BoardSideLength) + column] != pieceColor)
            {
                return;
            }
            foreach (int position in capturedPositions)
            {
                match._board[position] = pieceColor;
            }
        }

        private static bool IsInsideBoard(int row, int column)
        {
            return row >= 0 && row < BoardSideLength && column >= 0 && column < BoardSideLength;
        }

        private static Proxy.LobbySnapshot ToLobbySnapshot(MatchRecordState match)
        {
            return new Proxy.LobbySnapshot
            {
                MatchId = match._matchId,
                MatchCode = match._matchCode,
                Participants = match._participants.ToArray(),
                Configuration = match._configuration,
                State = match._state
            };
        }

        private static Proxy.MatchStateSnapshot ToMatchStateSnapshot(MatchRecordState match)
        {
            return new Proxy.MatchStateSnapshot
            {
                MatchId = match._matchId,
                MatchStateVersion = match._version,
                State = match._state,
                Board = match._board.ToArray(),
                BlackPieceCount = match._board.Count(cell => cell == Proxy.BoardCellState.Black),
                WhitePieceCount = match._board.Count(cell => cell == Proxy.BoardCellState.White),
                CurrentTurnSeatNumber = match._currentTurnSeatNumber,
                TurnStartedAtUtc = DateTime.UtcNow
            };
        }
    }
}
