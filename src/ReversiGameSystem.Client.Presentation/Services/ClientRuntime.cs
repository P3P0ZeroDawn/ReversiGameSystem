using System;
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

    private static readonly object HeartbeatLock = new object();

    private static MatchLobbyClient? s_lobby;

    private static MatchCatalogClient? s_catalog;

    private static GameplayClient? s_gameplay;

    private static MatchChatClient? s_chat;

    private static string? s_matchToken;

    private static int s_sessionChannelWarmedUp;

    private static Timer? s_heartbeatTimer;

    private static bool s_wasHeartbeatUnavailable;

    private static int s_consecutiveHeartbeatFailures;

    private static bool s_networkLostRaised;

    private static int s_heartbeatInFlight;

    private static readonly Lazy<ILoggerFactory> Logging =
        new Lazy<ILoggerFactory>(CreateLoggerFactory);

    private static readonly Lazy<SessionClient> Session =
        new Lazy<SessionClient>(CreateSessionService);

    private static readonly Lazy<FriendshipClient> Friendship =
        new Lazy<FriendshipClient>(CreateFriendshipService);

    private static readonly Lazy<AccountClient> Account =
        new Lazy<AccountClient>(CreateAccountService);

    private static PlayerProfileClient? s_profile;

    private static LeaderboardClient? s_leaderboard;

    private static PlayerPreferencesClient? s_preferences;

    static ClientRuntime()
    {
        CurrentSession.SessionChanged += OnSessionChanged;
        NetworkLost += OnNetworkLost;
        NetworkRecovered += OnNetworkRecovered;
        RemoteCall.SessionRejected += OnSessionRejected;
    }

    internal static event Action? NetworkLost;
    internal static event Action? NetworkRecovered;
    internal static event Action? SessionInvalidated;

    internal static PlayerPreferencesClient PreferencesService
    {
        get
        {
            if (s_preferences == null)
            {
                s_preferences = CreatePreferencesService();
            }
            return s_preferences;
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
            if (s_profile == null)
            {
                s_profile = CreateProfileService();
            }
            return s_profile;
        }
    }

    internal static LeaderboardClient LeaderboardService
    {
        get
        {
            if (s_leaderboard == null)
            {
                s_leaderboard = CreateLeaderboardService();
            }
            return s_leaderboard;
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

    internal static void WarmUpSessionChannel()
    {
        if (Interlocked.Exchange(ref s_sessionChannelWarmedUp, 1) != 0)
        {
            return;
        }

        _ = Task.Run(() =>
        {
            Proxy.SessionServiceClient? client = null;
            try
            {
                client = ServerConnectionFactory.CreateSessionClient();
                _ = client.ChannelFactory;
            }
            catch (Exception exception)
            {
                Logging.Value.CreateLogger(typeof(ClientRuntime).FullName ?? nameof(ClientRuntime))
                    .LogDebug(exception, "Local session channel warm-up did not complete.");
            }
            finally
            {
                client?.Abort();
            }
        });
    }

    internal static MatchLobbyClient GetMatchLobbyClient(bool guest)
    {
        string token = ValidateMatchSession(guest);
        if (s_lobby == null)
        {
            s_lobby = new MatchLobbyClient(token, Logging.Value.CreateLogger<MatchLobbyClient>());
        }
        return s_lobby;
    }

    internal static MatchCatalogClient GetMatchCatalogClient(bool guest)
    {
        string token = ValidateMatchSession(guest);
        if (s_catalog == null)
        {
            s_catalog = new MatchCatalogClient(
                token,
                Logging.Value.CreateLogger<MatchCatalogClient>());
        }

        return s_catalog;
    }

    internal static GameplayClient GetGameplayClient(bool guest)
    {
        string token = ValidateMatchSession(guest);
        if (s_gameplay == null)
        {
            s_gameplay = new GameplayClient(token, Logging.Value.CreateLogger<GameplayClient>());
        }
        return s_gameplay;
    }

    internal static MatchChatClient GetMatchChatClient(bool guest)
    {
        string token = ValidateMatchSession(guest);
        if (s_chat == null)
        {
            s_chat = new MatchChatClient(token, Logging.Value.CreateLogger<MatchChatClient>());
        }
        return s_chat;
    }

    private static string ValidateMatchSession(bool guest)
    {
        string token = CurrentSession.SessionToken
            ?? throw new InvalidOperationException("A player session is required.");
        if (string.IsNullOrWhiteSpace(token) || CurrentSession.IsGuest != guest)
        {
            throw new InvalidOperationException("The requested player session is invalid.");
        }
        if (s_matchToken != token)
        {
            DiscardMatchClients();
            s_matchToken = token;
        }
        return token;
    }

    private static void OnNetworkLost()
    {
        s_lobby?.NotifyNetworkLost();
        s_catalog?.NotifyNetworkLost();
        s_gameplay?.NotifyNetworkLost();
        s_chat?.NotifyNetworkLost();
        if (Friendship.IsValueCreated)
        {
            Friendship.Value.NotifyNetworkLost();
        }
    }

    private static void OnNetworkRecovered()
    {
        s_lobby?.NotifyNetworkRecovered();
        s_catalog?.NotifyNetworkRecovered();
        s_gameplay?.NotifyNetworkRecovered();
        s_chat?.NotifyNetworkRecovered();
        if (Friendship.IsValueCreated)
        {
            Friendship.Value.NotifyNetworkRecovered();
        }
    }

    private static void OnSessionChanged()
    {
        DiscardMatchClients();
        s_leaderboard = null;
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
        s_profile?.DiscardSession();
        s_profile = null;
        s_preferences?.DiscardSession();
        s_preferences = null;
    }

    private static void DiscardMatchClients()
    {
        s_lobby?.Dispose();
        s_catalog?.Dispose();
        s_gameplay?.Dispose();
        s_chat?.Dispose();
        s_lobby = null;
        s_catalog = null;
        s_gameplay = null;
        s_chat = null;
        s_matchToken = null;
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
            CurrentSession.Clear();
            Logging.Value.CreateLogger(nameof(ClientRuntime)).LogWarning(
                "The server rejected the active session. Local state was cleared. "
                    + "AccountId: {AccountId}", accountId);
            SessionInvalidated?.Invoke();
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
            || Interlocked.Exchange(ref s_heartbeatInFlight, 1) != 0)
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
            Interlocked.Exchange(ref s_heartbeatInFlight, 0);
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
                s_wasHeartbeatUnavailable = true;
                s_consecutiveHeartbeatFailures++;
                if (s_consecutiveHeartbeatFailures >= HeartbeatFailureThreshold
                    && !s_networkLostRaised)
                {
                    s_networkLostRaised = true;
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
                s_consecutiveHeartbeatFailures = 0;
                s_networkLostRaised = false;
                if (s_wasHeartbeatUnavailable)
                {
                    s_wasHeartbeatUnavailable = false;
                    recovered = true;
                }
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
            s_wasHeartbeatUnavailable = false;
            s_consecutiveHeartbeatFailures = 0;
            s_networkLostRaised = false;
            if (s_heartbeatTimer != null)
            {
                return;
            }

            TimeSpan interval = TimeSpan.FromSeconds(HeartbeatIntervalSeconds);
            s_heartbeatTimer = new Timer(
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
            s_wasHeartbeatUnavailable = false;
            s_consecutiveHeartbeatFailures = 0;
            s_networkLostRaised = false;
            s_heartbeatTimer?.Dispose();
            s_heartbeatTimer = null;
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
            Environment.SpecialFolder.LocalApplicationData), "ReversiGameSystem", "logs",
            "client-" + Guid.NewGuid().ToString("N") + ".log");
        return LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Information)
            .AddProvider(new ClientFileLoggerProvider(path)));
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
