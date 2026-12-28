using System;
using System.Runtime.Serialization;
using System.ServiceModel;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Verification;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Authentication;

internal sealed class SessionClient : ISessionClient
{
    private readonly object _sessionDataLock = new object();
    private readonly ILogger<SessionClient> _logger;
    private readonly Func<Proxy.SessionServiceClient> _createClient;
    private readonly Func<Proxy.SessionServiceClient> _createHeartbeatClient;
    private AuthenticatedAccountSession? _authenticatedSession;
    private GuestAccountSession? _guestSession;
    private int _openingVersion;
    private IssuedVerificationCode? _issuedCode;
    private int _codeRequestVersion;

    internal SessionClient(ILogger<SessionClient> logger)
        : this(
            logger,
            ServerConnectionFactory.CreateSessionClient,
            ServerConnectionFactory.CreateSessionHeartbeatClient)
    {
    }

    internal SessionClient(
        ILogger<SessionClient> logger,
        Func<Proxy.SessionServiceClient> createClient)
        : this(logger, createClient, createClient)
    {
    }

    internal SessionClient(
        ILogger<SessionClient> logger,
        Func<Proxy.SessionServiceClient> createClient,
        Func<Proxy.SessionServiceClient> createHeartbeatClient)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _createClient = createClient ?? throw new ArgumentNullException(nameof(createClient));
        _createHeartbeatClient = createHeartbeatClient
            ?? throw new ArgumentNullException(nameof(createHeartbeatClient));
    }

    public async Task<SessionStatus> RequestLoginCode(string loginIdentifier, string password)
    {
        int version;
        lock (_sessionDataLock)
        {
            version = ++_codeRequestVersion;
            _issuedCode = null;
        }
        async Task RequestCode(Proxy.SessionServiceClient client)
        {
            Proxy.IssuedVerificationCode issued = await client.RequestLoginCodeAsync(
                loginIdentifier, password).ConfigureAwait(false);
            IssuedVerificationCode confirmed = new IssuedVerificationCode(issued.ExpiresAtUtc,
                issued.IsReused, issued.EmailCorrelationId);
            lock (_sessionDataLock)
            {
                if (version == _codeRequestVersion)
                {
                    _issuedCode = confirmed;
                }
            }
        }
        SessionStatus status = await SendSessionOperation(RequestCode, nameof(RequestLoginCode))
            .ConfigureAwait(false);
        lock (_sessionDataLock)
        {
            return version == _codeRequestVersion ? status : SessionStatus.InvalidSession;
        }
    }

    public IssuedVerificationCode ReadIssuedCode()
    {
        lock (_sessionDataLock)
        {
            return _issuedCode ?? throw new InvalidOperationException(
                "No login code has been issued.");
        }
    }

    public async Task<SessionStatus> CompleteLogin(string loginIdentifier, string verificationCode)
    {
        int openingVersion = ResetConfirmedSession();
        async Task ConfirmAuthenticatedSession(Proxy.SessionServiceClient client)
        {
            Proxy.AuthenticatedSession remote = await client.CompleteLoginAsync(
                loginIdentifier, verificationCode).ConfigureAwait(false);
            AuthenticatedAccountSession confirmed = CreateAuthenticatedSession(remote);
            lock (_sessionDataLock)
            {
                if (_openingVersion == openingVersion)
                {
                    _authenticatedSession = confirmed;
                }
            }
        }
        SessionStatus status = await SendSessionOperation(ConfirmAuthenticatedSession)
            .ConfigureAwait(false);
        lock (_sessionDataLock)
        {
            return _openingVersion == openingVersion ? status : SessionStatus.InvalidSession;
        }
    }

    public async Task<SessionStatus> OpenGuestSession(string displayName)
    {
        int openingVersion = ResetConfirmedSession();
        async Task ConfirmGuestSession(Proxy.SessionServiceClient client)
        {
            Proxy.GuestSession remote = await client.OpenGuestSessionAsync(displayName)
                .ConfigureAwait(false);
            GuestAccountSession confirmed = CreateGuestSession(remote);
            lock (_sessionDataLock)
            {
                if (_openingVersion == openingVersion)
                {
                    _guestSession = confirmed;
                }
            }
        }
        SessionStatus status = await SendSessionOperation(ConfirmGuestSession)
            .ConfigureAwait(false);
        lock (_sessionDataLock)
        {
            return _openingVersion == openingVersion ? status : SessionStatus.InvalidSession;
        }
    }

    public async Task<SessionStatus> CloseSession(string sessionToken)
    {
        SessionStatus status = await SendSessionOperation(
            client => client.CloseSessionAsync(sessionToken)).ConfigureAwait(false);
        if (status is SessionStatus.Success or SessionStatus.InvalidSession
            or SessionStatus.MissingSessionToken)
        {
            lock (_sessionDataLock)
            {
                if (_authenticatedSession?.SessionToken == sessionToken)
                {
                    _authenticatedSession = null;
                }
                if (_guestSession?.SessionToken == sessionToken)
                {
                    _guestSession = null;
                }
            }
        }
        return status;
    }

    public Task<SessionStatus> ReportSessionHeartbeat(string sessionToken)
    {
        return SendSessionOperation(
            _createHeartbeatClient,
            async client =>
            {
                await RemoteCall.EnsureChannelOpen(client).ConfigureAwait(false);
                await client.ReportSessionHeartbeatAsync(sessionToken).ConfigureAwait(false);
            });
    }

    public AuthenticatedAccountSession ReadAuthenticatedSession()
    {
        lock (_sessionDataLock)
        {
            return _authenticatedSession ?? throw new InvalidOperationException(
                "No authenticated session has been confirmed.");
        }
    }

    public GuestAccountSession ReadGuestSession()
    {
        lock (_sessionDataLock)
        {
            return _guestSession ?? throw new InvalidOperationException(
                "No guest session has been confirmed.");
        }
    }

    public void DiscardSession()
    {
        ResetConfirmedSession();
    }

    private int ResetConfirmedSession()
    {
        lock (_sessionDataLock)
        {
            _authenticatedSession = null;
            _guestSession = null;
            _issuedCode = null;
            _codeRequestVersion++;
            _openingVersion++;
            return _openingVersion;
        }
    }

    private Task<SessionStatus> SendSessionOperation(
        Func<Proxy.SessionServiceClient, Task> operation, string? operationName = null)
    {
        return SendSessionOperation(_createClient, operation, operationName);
    }

    private async Task<SessionStatus> SendSessionOperation(
        Func<Proxy.SessionServiceClient> createClient,
        Func<Proxy.SessionServiceClient, Task> operation, string? operationName = null)
    {
        Proxy.SessionServiceClient client = createClient();
        try
        {
            await RemoteCall.SendServiceCall(
                client, () => operation(client), _logger, operationName)
                .ConfigureAwait(false);
            return SessionStatus.Success;
        }
        catch (FaultException<Proxy.SessionFault> fault)
            when (Enum.IsDefined(typeof(Proxy.SessionFailure), fault.Detail.Reason))
        {
            return MapSessionStatus(fault.Detail.Reason);
        }
        catch (Exception exception) when (RemoteCall.IsConnectionFailure(exception))
        {
            return SessionStatus.ServiceUnavailable;
        }
    }

    private static AuthenticatedAccountSession CreateAuthenticatedSession(
        Proxy.AuthenticatedSession remoteSession)
    {
        if (remoteSession?.Account == null
            || remoteSession.Account.AccountId <= 0
            || string.IsNullOrWhiteSpace(remoteSession.SessionToken)
            || string.IsNullOrWhiteSpace(remoteSession.Account.Username)
            || string.IsNullOrWhiteSpace(remoteSession.EmailAddress)
            || remoteSession.ExpiresAtUtc <= DateTime.UtcNow)
        {
            throw new SerializationException("The session service returned an invalid session.");
        }

        return new AuthenticatedAccountSession(
            remoteSession.SessionToken,
            remoteSession.Account.AccountId,
            remoteSession.Account.Username,
            remoteSession.EmailAddress,
            remoteSession.PreferredLocaleCode ?? string.Empty,
            remoteSession.ExpiresAtUtc);
    }

    private static GuestAccountSession CreateGuestSession(Proxy.GuestSession remoteSession)
    {
        if (remoteSession == null
            || string.IsNullOrWhiteSpace(remoteSession.SessionToken)
            || string.IsNullOrWhiteSpace(remoteSession.DisplayName)
            || remoteSession.ExpiresAtUtc <= DateTime.UtcNow)
        {
            throw new SerializationException(
                "The session service returned an invalid guest session.");
        }

        return new GuestAccountSession(
            remoteSession.SessionToken,
            remoteSession.DisplayName,
            remoteSession.ExpiresAtUtc);
    }

    private static SessionStatus MapSessionStatus(Proxy.SessionFailure failure)
    {
        SessionStatus status = failure switch
        {
            Proxy.SessionFailure.InvalidCredentials => SessionStatus.InvalidCredentials,
            Proxy.SessionFailure.InactiveAccount => SessionStatus.InactiveAccount,
            Proxy.SessionFailure.InvalidVerificationCode => SessionStatus.InvalidVerificationCode,
            Proxy.SessionFailure.ExpiredVerificationCode => SessionStatus.ExpiredVerificationCode,
            Proxy.SessionFailure.InvalidGuestName => SessionStatus.InvalidGuestName,
            Proxy.SessionFailure.GuestNameUnavailable => SessionStatus.GuestNameUnavailable,
            Proxy.SessionFailure.MissingSessionToken => SessionStatus.MissingSessionToken,
            Proxy.SessionFailure.InvalidSession => SessionStatus.InvalidSession,
            Proxy.SessionFailure.RateLimitExceeded => SessionStatus.RateLimitExceeded,
            _ =>
                throw new SerializationException("The session service returned an unknown failure.")
        };

        return status;
    }
}
