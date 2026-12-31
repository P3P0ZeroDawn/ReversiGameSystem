using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Accounts;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Leaderboards;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Preferences;
using ReversiGameSystem.Profiles;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Services;

internal static class ClientRuntime
{
    private const int HeartbeatIntervalSeconds = 5;

    private const int HeartbeatFailureThreshold = 2;

    private const int ExitSessionCloseTimeoutMilliseconds = 1500;

    private const string ClientDataDirectoryName = "ReversiGameSystem";
    private const string LogDirectoryName = "logs";
    private const string LogFileNamePrefix = "client-";
    private const string LogFileDateFormat = "yyyyMMdd-HHmmss";
    private const string LogFileExtension = ".log";
    private const string LoggingStartedMessage = "Client logging started.";

    private static readonly object HeartbeatLock = new object();

    private static MatchLobbyClient? _lobby;

    private static MatchCatalogClient? _catalog;

    private static GameplayClient? _gameplay;

    private static MatchChatClient? _chat;

    private static string? _matchToken;

    private static int _sessionChannelWarmedUp;

    private static Timer? _heartbeatTimer;

    private static bool _wasHeartbeatUnavailable;

    private static int _consecutiveHeartbeatFailures;

    private static bool _networkLostRaised;

    private static int _heartbeatInFlight;

    private static readonly Lazy<ILoggerFactory> Logging =
        new Lazy<ILoggerFactory>(CreateLoggerFactory);

    private static readonly Lazy<SessionClient> Session =
        new Lazy<SessionClient>(CreateSessionService);

    private static readonly Lazy<FriendshipClient> Friendship =
        new Lazy<FriendshipClient>(CreateFriendshipService);

    private static readonly Lazy<AccountClient> Account =
        new Lazy<AccountClient>(CreateAccountService);

    private static PlayerProfileClient? _profile;

    private static LeaderboardClient? _leaderboard;

    private static PlayerPreferencesClient? _preferences;

    static ClientRuntime()
    {
        CurrentSession.SessionChanged += OnSessionChanged;
        NetworkLost += OnNetworkLost;
        NetworkRecovered += OnNetworkRecovered;
        RemoteCall.SessionRejected += OnSessionRejected;
    }

    internal static event Action? NetworkLost;
    internal static event Action? NetworkRecovered;
    internal static event Action<bool>? SessionInvalidated;

    internal static PlayerPreferencesClient PreferencesService
    {
        get
        {
            if (_preferences == null)
            {
                _preferences = CreatePreferencesService();
            }
            return _preferences;
        }
    }

    internal static FriendshipClient FriendshipService
    {
        get
        {
            return Friendship.Value;
        }
    }

    internal static AccountClient AccountService
    {
        get
        {
            return Account.Value;
        }
    }

    internal static PlayerProfileClient ProfileService
    {
        get
        {
            if (_profile == null)
            {
                _profile = CreateProfileService();
            }
            return _profile;
        }
    }

    internal static LeaderboardClient LeaderboardService
    {
        get
        {
            if (_leaderboard == null)
            {
                _leaderboard = CreateLeaderboardService();
            }
            return _leaderboard;
        }
    }

    internal static SessionClient SessionService
    {
        get
        {
            return Session.Value;
        }
    }

    internal static ClientSession CurrentSession { get; } = new ClientSession();

    internal static ClientErrorHandler Errors { get; } = new ClientErrorHandler(
        Logging.Value.CreateLogger<ClientErrorHandler>(), ShowErrorMessage);

    internal static void ValidateConnectionConfiguration()
    {
        _ = ServerConnectionFactory.ReadServerHost(logger:
            Logging.Value.CreateLogger(typeof(ClientRuntime).FullName ?? nameof(ClientRuntime)));
    }

    internal static void RecordLoginLanguageFallback(LanguageChangeResult status)
    {
        Logging.Value.CreateLogger(typeof(ClientRuntime).FullName ?? nameof(ClientRuntime))
            .LogWarning("The saved login language could not be applied. "
                + "LanguageResult: {LanguageResult}. ActiveCulture: {ActiveCulture}",
                status, LocalizationManager.Instance.CultureName);
    }

    internal static void WarmUpSessionChannel()
    {
        if (Interlocked.Exchange(ref _sessionChannelWarmedUp, 1) != 0)
        {
            return;
        }

        _ = Task.Run(InitializeSessionChannelFactory);

        static void InitializeSessionChannelFactory()
        {
            Proxy.SessionServiceClient? client = null;
            try
            {
                client = ServerConnectionFactory.CreateSessionClient();
                _ = client.ChannelFactory;
            }
            catch (Exception exception) when (!IsFatalException(exception))
            {
                Logging.Value.CreateLogger(typeof(ClientRuntime).FullName ?? nameof(ClientRuntime))
                    .LogDebug(exception, "Local session channel warm-up did not complete.");
            }
            finally
            {
                client?.Abort();
            }
        }
    }

    internal static MatchLobbyClient GetMatchLobbyClient(bool guest)
    {
        string token = ValidateMatchSession(guest);
        if (_lobby == null)
        {
            _lobby = new MatchLobbyClient(token, Logging.Value.CreateLogger<MatchLobbyClient>());
        }
        return _lobby;
    }

    internal static MatchCatalogClient GetMatchCatalogClient(bool guest)
    {
        string token = ValidateMatchSession(guest);
        if (_catalog == null)
        {
            _catalog = new MatchCatalogClient(
                token,
                Logging.Value.CreateLogger<MatchCatalogClient>());
        }

        return _catalog;
    }

    internal static GameplayClient GetGameplayClient(bool guest)
    {
        string token = ValidateMatchSession(guest);
        if (_gameplay == null)
        {
            _gameplay = new GameplayClient(token, Logging.Value.CreateLogger<GameplayClient>());
        }
        return _gameplay;
    }

    internal static MatchChatClient GetMatchChatClient(bool guest)
    {
        string token = ValidateMatchSession(guest);
        if (_chat == null)
        {
            _chat = new MatchChatClient(token, Logging.Value.CreateLogger<MatchChatClient>());
        }
        return _chat;
    }

    private static string ValidateMatchSession(bool guest)
    {
        string token = CurrentSession.SessionToken
            ?? throw new InvalidOperationException("A player session is required.");
        if (string.IsNullOrWhiteSpace(token) || CurrentSession.IsGuest != guest)
        {
            throw new InvalidOperationException("The requested player session is invalid.");
        }
        if (_matchToken != token)
        {
            DiscardMatchClients();
            _matchToken = token;
        }
        return token;
    }

    private static void OnNetworkLost()
    {
        _lobby?.NotifyNetworkLost();
        _catalog?.NotifyNetworkLost();
        _gameplay?.NotifyNetworkLost();
        _chat?.NotifyNetworkLost();
        if (Friendship.IsValueCreated)
        {
            Friendship.Value.NotifyNetworkLost();
        }
    }

    private static void OnNetworkRecovered()
    {
        _lobby?.NotifyNetworkRecovered();
        _catalog?.NotifyNetworkRecovered();
        _gameplay?.NotifyNetworkRecovered();
        _chat?.NotifyNetworkRecovered();
        if (Friendship.IsValueCreated)
        {
            Friendship.Value.NotifyNetworkRecovered();
        }
    }

    private static void OnSessionChanged()
    {
        DiscardMatchClients();
        _leaderboard = null;
        if (string.IsNullOrWhiteSpace(CurrentSession.SessionToken))
        {
            StopHeartbeatTimer();
            if (Session.IsValueCreated)
            {
                Session.Value.DiscardSession();
            }
        }
        else
        {
            StartHeartbeatTimer();
        }
        if (Friendship.IsValueCreated)
        {
            Friendship.Value.Close();
        }
        _profile?.DiscardSession();
        _profile = null;
        _preferences?.DiscardSession();
        _preferences = null;
    }

    private static void DiscardMatchClients()
    {
        _lobby?.Dispose();
        _catalog?.Dispose();
        _gameplay?.Dispose();
        _chat?.Dispose();
        _lobby = null;
        _catalog = null;
        _gameplay = null;
        _chat = null;
        _matchToken = null;
    }

    private static void OnSessionRejected(string sessionToken)
    {
        if (CurrentSession.SessionToken != sessionToken)
        {
            return;
        }
        Application application = Application.Current
            ?? throw new InvalidOperationException("The session dispatcher is unavailable.");
        void InvalidateRejectedSession()
        {
            if (CurrentSession.SessionToken != sessionToken)
            {
                return;
            }
            long? accountId = CurrentSession.AccountId;
            bool isGuest = CurrentSession.IsGuest;
            CurrentSession.Clear();
            Logging.Value.CreateLogger(nameof(ClientRuntime)).LogWarning(
                "The server rejected the active session. Local state was cleared. "
                    + "AccountId: {AccountId}", accountId);
            SessionInvalidated?.Invoke(isGuest);
        }
        application.Dispatcher.BeginInvoke(new Action(InvalidateRejectedSession));
    }

    internal static void TryCloseSessionOnExit()
    {
        string? token = CurrentSession.SessionToken;
        if (token == null || string.IsNullOrWhiteSpace(token))
        {
            return;
        }

        try
        {
            Task<SessionStatus> closeTask = Task.Run(() => SessionService.CloseSession(token));
            _ = closeTask.Wait(ExitSessionCloseTimeoutMilliseconds);
        }
        catch (Exception exception) when (exception is AggregateException
            or ObjectDisposedException)
        {
            LogExitCloseFailure(exception);
        }
    }

    private static void LogExitCloseFailure(Exception exception)
    {
        Logging.Value.CreateLogger(
                typeof(ClientRuntime).FullName ?? nameof(ClientRuntime))
            .LogDebug(
                exception,
                "Closing the session on application exit did not complete.");
    }

    internal static async Task SendSessionHeartbeat(
        ISessionClient sessionClient,
        string? sessionToken)
    {
        if (sessionToken == null
            || string.IsNullOrWhiteSpace(sessionToken)
            || Interlocked.Exchange(ref _heartbeatInFlight, 1) != 0)
        {
            return;
        }

        try
        {
            SessionStatus status = await sessionClient
                .ReportSessionHeartbeat(sessionToken)
                .ConfigureAwait(false);
            UpdateSessionAfterHeartbeat(status, sessionToken);
        }
        catch (Exception exception) when (exception is OperationCanceledException
            or ObjectDisposedException
            or InvalidOperationException)
        {
            Logging.Value.CreateLogger(
                typeof(ClientRuntime).FullName ?? nameof(ClientRuntime))
            .LogWarning(exception, "Session heartbeat did not complete.");
        }
        catch (Exception exception) when (!IsFatalException(exception))
        {
            Logging.Value.CreateLogger(
                typeof(ClientRuntime).FullName ?? nameof(ClientRuntime))
            .LogError(exception, "Session heartbeat failed unexpectedly.");
            UpdateSessionAfterHeartbeat(SessionStatus.ServiceUnavailable, sessionToken);
        }
        finally
        {
            Interlocked.Exchange(ref _heartbeatInFlight, 0);
        }
    }

    private static bool IsFatalException(Exception exception)
    {
        return exception is OutOfMemoryException
            or StackOverflowException
            or AccessViolationException;
    }

    private static void UpdateSessionAfterHeartbeat(SessionStatus status, string sessionToken)
    {
        if (status == SessionStatus.ServiceUnavailable)
        {
            bool raiseNetworkLost = false;
            lock (HeartbeatLock)
            {
                _wasHeartbeatUnavailable = true;
                _consecutiveHeartbeatFailures++;
                if (_consecutiveHeartbeatFailures >= HeartbeatFailureThreshold
                    && !_networkLostRaised)
                {
                    _networkLostRaised = true;
                    raiseNetworkLost = true;
                }
            }

            if (raiseNetworkLost)
            {
                NetworkLost?.Invoke();
            }
        }
        else if (status == SessionStatus.Success)
        {
            bool recovered = false;
            lock (HeartbeatLock)
            {
                _consecutiveHeartbeatFailures = 0;
                _networkLostRaised = false;
                recovered = _wasHeartbeatUnavailable;
                _wasHeartbeatUnavailable = false;
            }

            if (recovered)
            {
                NetworkRecovered?.Invoke();
            }
        }
        else if (status == SessionStatus.InvalidSession)
        {
            OnSessionRejected(sessionToken);
        }
    }

    private static void StartHeartbeatTimer()
    {
        lock (HeartbeatLock)
        {
            _wasHeartbeatUnavailable = false;
            _consecutiveHeartbeatFailures = 0;
            _networkLostRaised = false;
            if (_heartbeatTimer != null)
            {
                return;
            }

            TimeSpan interval = TimeSpan.FromSeconds(HeartbeatIntervalSeconds);
            _heartbeatTimer = new Timer(
                _ => SendSessionHeartbeat(
                    SessionService,
                    CurrentSession.SessionToken).GetAwaiter().GetResult(),
                null,
                interval,
                interval);
        }
    }

    private static void StopHeartbeatTimer()
    {
        lock (HeartbeatLock)
        {
            _wasHeartbeatUnavailable = false;
            _consecutiveHeartbeatFailures = 0;
            _networkLostRaised = false;
            _heartbeatTimer?.Dispose();
            _heartbeatTimer = null;
        }
    }

    private static void ShowErrorMessage(string title, string message)
    {
        DialogService.ShowMessage(Application.Current?.MainWindow, title, message);
    }

    private static PlayerPreferencesClient CreatePreferencesService()
    {
        return new PlayerPreferencesClient(
            Logging.Value.CreateLogger<PlayerPreferencesClient>(),
            ServerConnectionFactory.CreatePreferencesClient);
    }

    internal static void Dispose()
    {
        CurrentSession.Clear();
        RemoteCall.SessionRejected -= OnSessionRejected;
        if (Friendship.IsValueCreated)
        {
            Friendship.Value.Dispose();
        }
        if (Logging.IsValueCreated)
        {
            Logging.Value.Dispose();
        }
    }

    private static ILoggerFactory CreateLoggerFactory()
    {
        string path = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), ClientDataDirectoryName,
            LogDirectoryName, LogFileNamePrefix + DateTime.Now.ToString(LogFileDateFormat,
                CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")
            + LogFileExtension);
        ILoggerFactory factory = LoggerFactory.Create(builder =>
            builder.SetMinimumLevel(LogLevel.Information));
        factory.AddProvider(ClientLogFile.CreateProvider(path));
        factory.CreateLogger(nameof(ClientRuntime)).LogInformation(LoggingStartedMessage);
        return factory;
    }

    private static AccountClient CreateAccountService()
    {
        return new AccountClient(
            Logging.Value.CreateLogger<AccountClient>(),
            ServerConnectionFactory.CreateAccountClient);
    }

    private static SessionClient CreateSessionService()
    {
        return new SessionClient(
            Logging.Value.CreateLogger<SessionClient>(),
            ServerConnectionFactory.CreateSessionClient,
            ServerConnectionFactory.CreateSessionHeartbeatClient);
    }

    private static PlayerProfileClient CreateProfileService()
    {
        string token = CurrentSession.SessionToken
            ?? throw new InvalidOperationException("A profile client requires a player session.");
        return new PlayerProfileClient(token,
            Logging.Value.CreateLogger<PlayerProfileClient>(),
            ServerConnectionFactory.CreateProfileClient);
    }

    private static LeaderboardClient CreateLeaderboardService()
    {
        return new LeaderboardClient(
            Logging.Value.CreateLogger<LeaderboardClient>(),
            ServerConnectionFactory.CreateLeaderboardClient);
    }

    private static FriendshipClient CreateFriendshipService()
    {
        return new FriendshipClient(
            Logging.Value.CreateLogger<FriendshipClient>(),
            context => ServerConnectionFactory.CreateFriendshipClient(context));
    }
}
