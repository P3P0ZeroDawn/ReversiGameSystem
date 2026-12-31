using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.ServiceModel;
using System.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Chat;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Friendships;
using ReversiGameSystem.Server.Application.Leaderboards;
using ReversiGameSystem.Server.Application.Matches;
using ReversiGameSystem.Server.Application.Players;
using ReversiGameSystem.Server.Application.Preferences;
using ReversiGameSystem.Server.Application.Verification;
using ReversiGameSystem.Server.Contracts.Callbacks;
using ReversiGameSystem.Server.Contracts.Friendships;
using ReversiGameSystem.Server.Contracts.Matches;
using ReversiGameSystem.Server.Persistence.Accounts;
using ReversiGameSystem.Server.Persistence.Chat;
using ReversiGameSystem.Server.Persistence.Configuration;
using ReversiGameSystem.Server.Persistence.Friendships;
using ReversiGameSystem.Server.Persistence.Leaderboards;
using ReversiGameSystem.Server.Persistence.Mail;
using ReversiGameSystem.Server.Persistence.Matches;
using ReversiGameSystem.Server.Persistence.Model;
using ReversiGameSystem.Server.Persistence.Players;
using ReversiGameSystem.Server.Persistence.Preferences;
using ReversiGameSystem.Server.Persistence.Verification;
using ReversiGameSystem.Server.ServiceApi;
using Serilog;
using Serilog.Core;
using Serilog.Debugging;

namespace ReversiGameSystem.Server.Host;

internal static class Program
{
    private const int SuccessfulExitCode = 0;
    private const int FailedExitCode = 1;
    private const string ServerDataDirectoryName = "ReversiGameSystem.Server";
    private const string ProfileImageDirectoryName = "profile-images";
    private const string LogDirectoryName = "logs";
    private const string LogFileNamePattern = "server-.log";
    private const string VerificationSecretVariable = "REVERSI_VERIFICATION_SECRET";
    private const string StartupValidationOperation = "ValidateStartupRequirements";
    private const string ActiveMatchState = "InProgress";
    private const string FinishedMatchState = "Finished";
    private const int MatchPersistenceIntervalSeconds = 1;
    private const int TurnTimeoutCheckIntervalSeconds = 1;
    private const int FriendshipSweepIntervalSeconds = 5;
    private const int LobbyExpiryCheckIntervalSeconds = 5;
    private const int SessionExpiryCheckIntervalSeconds = 2;
    private const string BoardBackgroundDirectoryName = "board-backgrounds";
    private const string BoardBackgroundReferencePrefix = "board-backgrounds/";
    private const long MaximumLogFileSizeBytes = 10_485_760;
    private const int RetainedLogFileCount = 7;
    private const int MaximumFriendshipSweepChannels = 64;
    private const string PersistentLogMessageTemplate =
        "{SourceContext} {Message:lj}{NewLine}";
    private const string FileLoggingFailureMessage =
        "The persistent file logger reported an internal failure; file output may be incomplete.";
    private const string FileLoggingInitializationFailureMessage =
        "The server could not initialize persistent file logging.";

    private static int Main()
    {
        int serverExitCode = RunWithFileLogging(GetLogDirectory(), RunServer);
        return DetermineExitCode(serverExitCode);
    }

    internal static int DetermineExitCode(int serverExitCode)
    {
        int exitCode = serverExitCode;
        if (exitCode == SuccessfulExitCode && FailureDiagnostics.HasDiagnosticFailures)
        {
            exitCode = FailedExitCode;
        }
        return exitCode;
    }

    internal static int RunWithFileLogging(string logDirectory, Func<Logger, int> runServer)
    {
        if (runServer == null)
        {
            throw new ArgumentNullException(nameof(runServer));
        }
        bool fileLoggingFailed = false;
        bool fileLoggingInitialized = false;
        void ReportFileLoggingFailure()
        {
            Volatile.Write(ref fileLoggingFailed, true);
            string message = Volatile.Read(ref fileLoggingInitialized)
                ? FileLoggingFailureMessage : FileLoggingInitializationFailureMessage;
            FailureDiagnostics.WriteLoggerFallback(message, null, null);
        }
        SelfLog.Enable(_ => ReportFileLoggingFailure());
        try
        {
            Logger fileLogger;
            try
            {
                Directory.CreateDirectory(logDirectory);
                fileLogger = new LoggerConfiguration()
                    .MinimumLevel.Information()
                    .WriteTo.File(
                        new SafeFileFormatter(PersistentLogMessageTemplate),
                        Path.Combine(logDirectory, LogFileNamePattern),
                        rollingInterval: RollingInterval.Day,
                        fileSizeLimitBytes: MaximumLogFileSizeBytes,
                        rollOnFileSizeLimit: true,
                        retainedFileCountLimit: RetainedLogFileCount)
                    .CreateLogger();
            }
            catch (Exception failure) when (failure is IOException
                or UnauthorizedAccessException or SecurityException)
            {
                FailureDiagnostics.WriteLoggerFallback(
                    FileLoggingInitializationFailureMessage, null, failure);
                return FailedExitCode;
            }
            using (fileLogger)
            {
                fileLogger.ForContext(typeof(ServerHostLogCategory))
                    .Information("Initializing persistent server logging.");
                if (Volatile.Read(ref fileLoggingFailed))
                {
                    return FailedExitCode;
                }
                Volatile.Write(ref fileLoggingInitialized, true);
                return runServer(fileLogger);
            }
        }
        finally
        {
            SelfLog.Disable();
        }
    }

    private static int RunServer(Logger fileLogger)
    {
        using (ILoggerFactory loggerFactory = LoggerFactory.Create(
            builder => builder
                .SetMinimumLevel(LogLevel.Information)
                .AddConsole(options => options.FormatterName = SafeConsoleFormatter.FormatterName)
                .AddConsoleFormatter<SafeConsoleFormatter, ConsoleFormatterOptions>()
                .AddSerilog(fileLogger, dispose: false)))
        {
            ILogger<ServerHostLogCategory> hostLogger =
                loggerFactory.CreateLogger<ServerHostLogCategory>();
            ServiceFaultFactory.ConfigureLogger(
                loggerFactory.CreateLogger(typeof(ServiceFaultFactory).FullName));
            using (ProcessErrorHooks processErrorHooks = new ProcessErrorHooks(
                loggerFactory.CreateLogger<ProcessErrorHooks>()))
            {
                hostLogger.LogInformation(
                    "Persistent server logs are written to {LogDirectory}.",
                    GetLogDirectory());
                string startupOperation = StartupValidationOperation;
                try
                {
                    MailSettings mailSettings = MailSettings.Load();
                    VerificationCodeProtector protector = LoadVerificationCodeProtector(
                        EnvironmentSettings.ReadRequired(VerificationSecretVariable));
                    ReversiGameSystemEntities.WarmUp();
                    startupOperation = nameof(MatchRepository.CancelInterruptedMatches);
                    int interruptedMatches = MatchRepository.CancelInterruptedMatches();
                    if (interruptedMatches > 0)
                    {
                        hostLogger.LogWarning(
                            "Cancelled {MatchCount} unfinished matches "
                                + "from a previous server run.",
                            interruptedMatches);
                    }

                    startupOperation = nameof(RunServer);
                    SystemUtcClock clock = new SystemUtcClock();
                    SessionStore sessions = new SessionStore(
                        clock,
                        loggerFactory.CreateLogger<SessionStore>());
                    SmtpEmailSender emailSender = new SmtpEmailSender(mailSettings);
                    EmailDeliveryStore emailDeliveryStore = new EmailDeliveryStore(clock);
                    using EmailDeliveryBuffer emailBuffer =
                        new EmailDeliveryBuffer(emailDeliveryStore);
                    using EmailDeliveryWorker emailWorker = new EmailDeliveryWorker(
                        emailBuffer,
                        emailSender,
                        clock,
                        loggerFactory.CreateLogger<EmailDeliveryWorker>(),
                        emailDeliveryStore);
                    HtmlEmailTemplateRenderer templateRenderer = new HtmlEmailTemplateRenderer(
                        loggerFactory.CreateLogger<HtmlEmailTemplateRenderer>());
                    TemplatedEmailSender templatedEmailSender = new TemplatedEmailSender(
                        templateRenderer,
                        emailBuffer,
                        CorrelationContext.GetOrCreate);
                    AccountRepository accountRepository = new AccountRepository(clock);
                    VerificationCodeService verificationCodes = new VerificationCodeService(
                        protector, new VerificationCodeRepository(), templatedEmailSender, clock);
                    AccountPresenceRegistry presenceRegistry = new AccountPresenceRegistry();
                    using (FriendshipSubscriptions friendshipSubscriptions =
                        new FriendshipSubscriptions(
                            loggerFactory.CreateLogger<FriendshipSubscriptions>()))
                    {
                        FriendshipApplicationService friendshipApplicationService =
                            new FriendshipApplicationService(sessions, new FriendRepository(),
                                loggerFactory.CreateLogger<FriendshipApplicationService>());
                        presenceRegistry.PresenceChanged += (accountId, isOnline) =>
                            PublishPresenceChange(
                                accountId,
                                isOnline,
                                friendshipApplicationService,
                                friendshipSubscriptions,
                                hostLogger);
                        FriendshipService friendship = new FriendshipService(
                            friendshipApplicationService,
                            presenceRegistry,
                            friendshipSubscriptions);
                        ILogger<MatchRepository> matchLogger =
                            loggerFactory.CreateLogger<MatchRepository>();
                        MatchRepository matchRepository = new MatchRepository(matchLogger,
                            failure => StoredMatchExclusionLog.Write(matchLogger, failure));
                        MatchApplicationService matchApplicationService =
                            new MatchApplicationService(
                                sessions,
                                matchRepository,
                                clock,
                                templatedEmailSender,
                                loggerFactory.CreateLogger<MatchApplicationService>());
                        GameplayMatchApplicationService gameplayMatchApplicationService =
                            new GameplayMatchApplicationService(
                                sessions,
                                matchRepository,
                                clock,
                                loggerFactory.CreateLogger<GameplayMatchApplicationService>());
                        matchApplicationService.MatchStarted +=
                            gameplayMatchApplicationService.TrackStartedMatch;
                        MatchCallbackSubscriptions<IMatchLobbyServiceCallback> lobbySubscriptions =
                            new MatchCallbackSubscriptions<IMatchLobbyServiceCallback>(
                                (token, _) => matchApplicationService.EvaluateLobbyAccess(token)
                                    == MatchStatus.Success,
                                loggerFactory.CreateLogger<
                                    MatchCallbackSubscriptions<IMatchLobbyServiceCallback>>());
                        using (lobbySubscriptions)
                        {
                            MatchLobbyService matchLobbyService = new MatchLobbyService(
                                matchApplicationService,
                                lobbySubscriptions);
                            GameplayMatchPresence gameplayPresence = new GameplayMatchPresence(
                                clock,
                                gameplayMatchApplicationService,
                                loggerFactory.CreateLogger<GameplayMatchPresence>());
                            MatchCallbackSubscriptions<IGameplayMatchServiceCallback>?
                                gameplaySubscriptions = null;
                            gameplaySubscriptions =
                                new MatchCallbackSubscriptions<IGameplayMatchServiceCallback>(
                                    (token, matchId) => IsGameplayChannelAuthorized(
                                        token,
                                        matchId,
                                        gameplayMatchApplicationService),
                                    (sessionToken, matchId) =>
                                    {
                                        if (gameplaySubscriptions != null)
                                        {
                                            HandleGameplaySubscriptionRemoved(
                                                sessionToken,
                                                matchId,
                                                gameplayPresence,
                                                gameplaySubscriptions);
                                        }
                                    },
                                    loggerFactory.CreateLogger<
                                        MatchCallbackSubscriptions<
                                            IGameplayMatchServiceCallback>>());
                            using (gameplaySubscriptions)
                            {
                                GameplayMatchService gameplayMatchService =
                                    new GameplayMatchService(
                                        gameplayMatchApplicationService,
                                        gameplayPresence,
                                        gameplaySubscriptions,
                                        loggerFactory.CreateLogger<GameplayMatchService>());
                                ChatRepository chatRepository = new ChatRepository(clock);
                                ChatApplicationService chatApplicationService =
                                    new ChatApplicationService(sessions, chatRepository, clock);
                                using MatchCallbackSubscriptions<IMatchChatServiceCallback>
                                    chatSubscriptions =
                                    new MatchCallbackSubscriptions<IMatchChatServiceCallback>(
                                        (sessionToken, matchId) =>
                                            chatApplicationService.EvaluateParticipantAccess(
                                                sessionToken,
                                                matchId) == ChatStatus.Success,
                                        loggerFactory.CreateLogger<
                                            MatchCallbackSubscriptions<
                                                IMatchChatServiceCallback>>());
                                using MatchCallbackSubscriptions<IMatchCatalogServiceCallback>
                                    catalogSubscriptions =
                                    new MatchCallbackSubscriptions<IMatchCatalogServiceCallback>(
                                        (token, _) => matchApplicationService.IsSessionActive(
                                            token),
                                        loggerFactory.CreateLogger<
                                            MatchCallbackSubscriptions<
                                                IMatchCatalogServiceCallback>>());
                                MatchCatalogService matchCatalogService = new MatchCatalogService(
                                    matchApplicationService,
                                    gameplayMatchApplicationService,
                                    catalogSubscriptions);
                                matchApplicationService.AvailableMatchesChanged +=
                                    matchCatalogService.NotifyAvailableMatchesChanged;
                                gameplayMatchApplicationService.ObservableMatchesChanged +=
                                    matchCatalogService.NotifyObservableMatchesChanged;
                                MatchChatService matchChatService = new MatchChatService(
                                    chatApplicationService,
                                    chatSubscriptions);
                                SessionService sessionService = new SessionService(
                                    new SessionApplicationService(
                                        accountRepository,
                                        verificationCodes,
                                        sessions,
                                        loggerFactory.CreateLogger<SessionApplicationService>(),
                                        new LoginAttemptLimiter(clock),
                                        emailDeliveryStore),
                                    loggerFactory.CreateLogger<SessionService>());
                                AccountService accountService = CreateAccountService(
                                    accountRepository,
                                    verificationCodes,
                                    sessions,
                                    loggerFactory.CreateLogger<AccountApplicationService>(),
                                    emailDeliveryStore);
                                sessions.SessionOpened += (sessionToken, accountId) =>
                                {
                                    if (accountId.HasValue)
                                    {
                                        _ = presenceRegistry.Register(sessionToken,
                                            accountId.Value);
                                    }
                                };
                                sessions.SessionConnectivityChanged += (sessionToken, accountId,
                                    isConnected) =>
                                {
                                    if (isConnected)
                                    {
                                        if (accountId.HasValue)
                                        {
                                            _ = presenceRegistry.Register(
                                                sessionToken,
                                                accountId.Value);
                                        }
                                    }
                                    else
                                    {
                                        presenceRegistry.Unregister(sessionToken);
                                        lobbySubscriptions.RemoveAndAbortSession(sessionToken);
                                        CancelWaitingLobbiesForDisconnectedSession(
                                            sessionToken,
                                            matchApplicationService,
                                            lobbySubscriptions);
                                        gameplaySubscriptions.RemoveAndAbortSession(sessionToken);
                                        chatSubscriptions.RemoveAndAbortSession(sessionToken);
                                        catalogSubscriptions.RemoveAndAbortSession(sessionToken);
                                    }
                                };
                                sessions.SessionRevoked += sessionToken =>
                                {
                                    presenceRegistry.Unregister(sessionToken);
                                    friendshipSubscriptions.Remove(sessionToken);
                                };
                                sessions.SessionRevoked += sessionToken =>
                                {
                                    lobbySubscriptions.RemoveAndAbortSession(sessionToken);
                                    CancelWaitingLobbiesForSession(
                                        sessionToken,
                                        matchApplicationService,
                                        lobbySubscriptions);
                                };
                                sessions.SessionRevoked +=
                                    gameplaySubscriptions.RemoveAndAbortSession;
                                sessions.SessionRevoked += chatSubscriptions.RemoveAndAbortSession;
                                sessions.SessionRevoked +=
                                    catalogSubscriptions.RemoveAndAbortSession;
                                ServiceHost[] hosts =
                                {
                                    CreateServiceHost(accountService, loggerFactory),
                                    CreateServiceHost(sessionService, loggerFactory),
                                    CreateServiceHost(
                                        CreatePlayerProfileService(
                                            sessions,
                                            loggerFactory.CreateLogger<
                                                PlayerProfileApplicationService>()),
                                        loggerFactory),
                                    CreateServiceHost(
                                        CreateLeaderboardService(loggerFactory),
                                        loggerFactory),
                                    CreateServiceHost(
                                        CreatePlayerPreferencesService(loggerFactory, sessions),
                                        loggerFactory),
                                    CreateServiceHost(friendship, loggerFactory),
                                    CreateServiceHost(matchLobbyService, loggerFactory),
                                    CreateServiceHost(matchCatalogService, loggerFactory),
                                    CreateServiceHost(gameplayMatchService, loggerFactory),
                                    CreateServiceHost(matchChatService, loggerFactory)
                                };
                                PeriodicTaskRunner[] runners =
                                {
                                    new PeriodicTaskRunner(
                                        nameof(GameplayMatchApplicationService
                                            .SynchronizePendingMatches),
                                        TimeSpan.FromSeconds(MatchPersistenceIntervalSeconds),
                                        gameplayMatchApplicationService.SynchronizePendingMatches,
                                        loggerFactory.CreateLogger<PeriodicTaskRunner>()),
                                    new PeriodicTaskRunner(
                                        nameof(GameplayMatchApplicationService.ProcessTurnTimeouts),
                                        TimeSpan.FromSeconds(TurnTimeoutCheckIntervalSeconds),
                                        () => ProcessGameplayTimeouts(
                                            gameplayMatchApplicationService,
                                            gameplayPresence,
                                            gameplaySubscriptions),
                                        loggerFactory.CreateLogger<PeriodicTaskRunner>()),
                                    new PeriodicTaskRunner(
                                        nameof(FriendshipSubscriptions.SweepChannels),
                                        TimeSpan.FromSeconds(FriendshipSweepIntervalSeconds),
                                        () => friendshipSubscriptions.SweepChannels(
                                            MaximumFriendshipSweepChannels,
                                            token => friendshipApplicationService
                                                .EvaluateChannelAccess(token).Status
                                                == FriendshipStatus.Success),
                                        loggerFactory.CreateLogger<PeriodicTaskRunner>()),
                                    new PeriodicTaskRunner(
                                        nameof(MatchApplicationService
                                            .CancelExpiredWaitingSessions),
                                        TimeSpan.FromSeconds(LobbyExpiryCheckIntervalSeconds),
                                        () => SweepExpiredLobbies(
                                            matchApplicationService,
                                            lobbySubscriptions),
                                        loggerFactory.CreateLogger<PeriodicTaskRunner>()),
                                    new PeriodicTaskRunner(
                                        nameof(SessionStore.ProcessConnectivityAndExpirations),
                                        TimeSpan.FromSeconds(SessionExpiryCheckIntervalSeconds),
                                        sessions.ProcessConnectivityAndExpirations,
                                        loggerFactory.CreateLogger<PeriodicTaskRunner>())
                                };
                                startupOperation = nameof(Run);
                                return Run(hosts, runners, hostLogger);
                            }
                        }
                    }
                }
                catch (ServerConfigurationException exception)
                {
                    hostLogger.LogCritical(exception,
                        "The server could not start. StartupOperation: {StartupOperation}. "
                            + "Setting: {Setting}. Reason: {Reason}",
                        startupOperation, exception.SettingName, exception.FailureReason);
                    return FailedExitCode;
                }
                catch (DatabaseStartupCatalogException exception)
                {
                    hostLogger.LogCritical(exception,
                        "The server could not start. StartupOperation: {StartupOperation}. "
                            + "MissingRequirement: {MissingRequirement}",
                        startupOperation,
                        exception.RequirementDescription);
                    return FailedExitCode;
                }
                catch (Exception exception)
                {
                    hostLogger.LogCritical(exception,
                        "The server could not start. StartupOperation: {StartupOperation}.",
                        startupOperation);
                    return FailedExitCode;
                }
                finally
                {
                    ServiceFaultFactory.ConfigureLogger(null);
                }
            }
        }
    }

    private static AccountService CreateAccountService(
        AccountRepository accounts,
        VerificationCodeService verificationCodes,
        SessionStore sessions,
        ILogger<AccountApplicationService> logger,
        EmailDeliveryStore emailDeliveryStore)
    {
        PlayerImageRepository images = new PlayerImageRepository(GetProfileImageDirectory());
        AccountApplicationService applicationService = new AccountApplicationService(
            accounts,
            images,
            verificationCodes,
            sessions,
            logger);
        return new AccountService(applicationService, emailDeliveryStore);
    }

    internal static VerificationCodeProtector LoadVerificationCodeProtector(string encodedSecret)
    {
        byte[] secret;
        try
        {
            secret = Convert.FromBase64String(encodedSecret);
        }
        catch (FormatException exception)
        {
            throw new ServerConfigurationException(
                VerificationSecretVariable, "A Base64-encoded verification key is required.",
                exception);
        }
        try
        {
            return new VerificationCodeProtector(secret);
        }
        catch (ArgumentException exception)
        {
            throw new ServerConfigurationException(
                VerificationSecretVariable, "The decoded verification key is too short.", exception);
        }
        finally
        {
            Array.Clear(secret, 0, secret.Length);
        }
    }

    private static PlayerProfileService CreatePlayerProfileService(
        SessionStore sessions,
        ILogger<PlayerProfileApplicationService> logger)
    {
        PlayerProfileRepository profiles = new PlayerProfileRepository(
            failure => StoredMatchExclusionLog.Write(logger, failure));
        PlayerImageRepository images = new PlayerImageRepository(GetProfileImageDirectory());
        PlayerProfileApplicationService applicationService =
            new PlayerProfileApplicationService(
            sessions,
            profiles,
            images,
            logger);
        return new PlayerProfileService(applicationService);
    }

    private static PlayerPreferencesService CreatePlayerPreferencesService(
        ILoggerFactory loggerFactory, SessionStore sessions)
    {
        string directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            ServerDataDirectoryName, BoardBackgroundDirectoryName);
        PreferencesRepository preferences = new PreferencesRepository();
        PlayerImageRepository backgrounds = new PlayerImageRepository(
            directory, BoardBackgroundReferencePrefix);
        PreferencesApplicationService applicationService = new PreferencesApplicationService(
            sessions, preferences, backgrounds,
            loggerFactory.CreateLogger<PreferencesApplicationService>());
        return new PlayerPreferencesService(applicationService);
    }

    private static LeaderboardService CreateLeaderboardService(ILoggerFactory loggerFactory)
    {
        ILogger<LeaderboardRepository> logger = loggerFactory.CreateLogger<LeaderboardRepository>();
        LeaderboardRepository leaderboard = new LeaderboardRepository(
            failure => StoredMatchExclusionLog.Write(logger, failure));
        LeaderboardApplicationService applicationService =
            new LeaderboardApplicationService(leaderboard);
        return new LeaderboardService(applicationService);
    }

    private static string GetProfileImageDirectory()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            ServerDataDirectoryName, ProfileImageDirectoryName);
    }

    private static string GetLogDirectory()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            ServerDataDirectoryName,
            LogDirectoryName);
    }

    private static ServiceHost CreateServiceHost(
        object service,
        ILoggerFactory loggerFactory)
    {
        ServiceHost host = new ServiceHost(service);
        host.Description.Behaviors.Add(new ServiceErrorBehavior(
            loggerFactory.CreateLogger<ServiceErrorBehavior>()));
        return host;
    }

    internal static void PublishPresenceChange(
        long accountId,
        bool isOnline,
        FriendshipApplicationService applicationService,
        FriendshipSubscriptions subscriptions,
        Microsoft.Extensions.Logging.ILogger logger)
    {
        try
        {
            long[] friendIds = applicationService.ReadConfirmedFriendIds(accountId);
            if (friendIds.Length == 0)
            {
                return;
            }

            HashSet<long> targets = new HashSet<long>(friendIds);
            FriendChange change = isOnline ? FriendChange.Connected : FriendChange.Disconnected;
            subscriptions.PublishToAccounts(
                targets,
                callback => callback.OnFriendChanged(accountId, change));
        }
        catch (Exception exception) when (!ServiceErrorBehavior.IsFatalException(exception))
        {
            LogLevel level = ServiceErrorBehavior.IsCriticalFailure(exception)
                ? LogLevel.Critical
                : LogLevel.Error;
            logger.Log(
                level,
                exception,
                "The {Operation} operation failed while publishing presence. "
                + "AccountId: {AccountId}. IsOnline: {IsOnline}. CorrelationId: {CorrelationId}",
                nameof(PublishPresenceChange), accountId, isOnline,
                CorrelationContext.GetOrCreate());
        }
    }

    private static void SweepExpiredLobbies(
        MatchApplicationService applicationService,
        MatchCallbackSubscriptions<IMatchLobbyServiceCallback> subscriptions)
    {
        foreach (long matchId in applicationService.CancelExpiredWaitingSessions())
        {
            PublishLobbyClosed(matchId, applicationService, subscriptions);
        }
    }

    private static void CancelWaitingLobbiesForSession(
        string sessionToken,
        MatchApplicationService applicationService,
        MatchCallbackSubscriptions<IMatchLobbyServiceCallback> subscriptions)
    {
        PublishCancelledLobbies(
            applicationService.CancelWaitingForSession(sessionToken),
            applicationService,
            subscriptions);
    }

    private static void CancelWaitingLobbiesForDisconnectedSession(
        string sessionToken,
        MatchApplicationService applicationService,
        MatchCallbackSubscriptions<IMatchLobbyServiceCallback> subscriptions)
    {
        PublishCancelledLobbies(
            applicationService.CancelWaitingForDisconnectedSession(sessionToken),
            applicationService,
            subscriptions);
    }

    private static void PublishCancelledLobbies(
        long[] matchIds,
        MatchApplicationService applicationService,
        MatchCallbackSubscriptions<IMatchLobbyServiceCallback> subscriptions)
    {
        for (int index = 0; index < matchIds.Length; index++)
        {
            PublishLobbyClosed(matchIds[index], applicationService, subscriptions);
        }
    }

    private static void PublishLobbyClosed(
        long matchId,
        MatchApplicationService applicationService,
        MatchCallbackSubscriptions<IMatchLobbyServiceCallback> subscriptions)
    {
        subscriptions.Publish(matchId, (token, callback) =>
        {
            MatchResult<Match> result = applicationService.GetParticipantMatch(token, matchId);
            if (result.Status == MatchStatus.Success)
            {
                callback.OnLobbyClosed(matchId);
            }
        });
    }

    private static bool IsGameplayChannelAuthorized(
        string token,
        long matchId,
        GameplayMatchApplicationService applicationService)
    {
        MatchResult<Match> result = applicationService.GetMatchState(token, matchId);
        if (result.Status != MatchStatus.Success || result.Value == null)
        {
            return false;
        }

        return string.Equals(result.Value.State, ActiveMatchState, StringComparison.Ordinal)
            || string.Equals(result.Value.State, FinishedMatchState, StringComparison.Ordinal);
    }

    private static void HandleGameplaySubscriptionRemoved(
        string sessionToken,
        long matchId,
        GameplayMatchPresence presence,
        MatchCallbackSubscriptions<IGameplayMatchServiceCallback> subscriptions)
    {
        KeyValuePair<int, bool>[] snapshot = presence.RemoveConnection(
            sessionToken,
            matchId,
            subscriptions.HasSubscription);
        if (snapshot.Length == 0)
        {
            return;
        }

        subscriptions.Publish(matchId, (token, callback) =>
        {
            for (int index = 0; index < snapshot.Length; index++)
            {
                callback.OnParticipantConnectionChanged(
                    matchId,
                    snapshot[index].Key,
                    snapshot[index].Value);
            }
        });
    }

    private static void ProcessGameplayTimeouts(
        GameplayMatchApplicationService applicationService,
        GameplayMatchPresence presence,
        MatchCallbackSubscriptions<IGameplayMatchServiceCallback> subscriptions)
    {
        foreach ((long MatchId, int SeatNumber) key in presence.CollectExpiredReconnections())
        {
            MatchResult<Match> result = applicationService.ForfeitDisconnectedParticipant(
                key.MatchId,
                key.SeatNumber);
            if (!applicationService.IsTrackedMatchInProgress(key.MatchId))
            {
                presence.RemoveProcessedReconnection(key.MatchId, key.SeatNumber);
            }

            if (result.Status == MatchStatus.Success && result.Value != null)
            {
                MatchStateSnapshot snapshot = MatchContractMapper.MapState(result.Value);
                subscriptions.Publish(
                    result.Value.Id,
                    (token, callback) => callback.OnMatchStateChanged(snapshot));
            }
        }

        Match[] transitionedMatches = applicationService.ProcessTurnTimeouts();
        for (int index = 0; index < transitionedMatches.Length; index++)
        {
            Match match = transitionedMatches[index];
            MatchStateSnapshot snapshot = MatchContractMapper.MapState(match);
            subscriptions.Publish(
                match.Id,
                (token, callback) => callback.OnMatchStateChanged(snapshot));
        }
    }

    private static int Run(
        ServiceHost[] hosts,
        PeriodicTaskRunner[] runners,
        Microsoft.Extensions.Logging.ILogger logger)
    {
        try
        {
            foreach (ServiceHost host in hosts)
            {
                host.Open();
            }

            foreach (PeriodicTaskRunner runner in runners)
            {
                runner.Start();
            }

            logger.LogInformation(
                "The Reversi server is listening. Press Enter to stop it.");
            Console.ReadLine();

            foreach (PeriodicTaskRunner runner in runners)
            {
                runner.Dispose();
            }

            for (int index = hosts.Length - 1; index >= 0; index--)
            {
                hosts[index].Close();
            }

            return SuccessfulExitCode;
        }
        catch (Exception exception)
        {
            logger.LogCritical(exception, "The Reversi server stopped unexpectedly.");
            return FailedExitCode;
        }
        finally
        {
            foreach (PeriodicTaskRunner runner in runners)
            {
                runner.Dispose();
            }

            foreach (ServiceHost host in hosts)
            {
                host.Abort();
            }
        }
    }
}
