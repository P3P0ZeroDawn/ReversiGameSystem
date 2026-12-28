using System;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Verification;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Accounts;

internal sealed class AccountClient : IAccountClient
{
    private readonly ILogger<AccountClient> _logger;
    private readonly Func<Proxy.AccountServiceClient> _createClient;
    private readonly object _registrationCodeLock = new object();
    private IssuedVerificationCode? _issuedCode;
    private int _codeRequestVersion;

    internal AccountClient(ILogger<AccountClient> logger)
        : this(logger, ServerConnectionFactory.CreateAccountClient)
    {
    }

    internal AccountClient(ILogger<AccountClient> logger,
        Func<Proxy.AccountServiceClient> createClient)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _createClient = createClient ?? throw new ArgumentNullException(nameof(createClient));
    }

    public async Task<AccountStatus> RequestRegistrationCode(string username, string emailAddress)
    {
        int version;
        lock (_registrationCodeLock)
        {
            version = ++_codeRequestVersion;
            _issuedCode = null;
        }
        async Task RequestCode(Proxy.AccountServiceClient client)
        {
            Proxy.IssuedVerificationCode issued = await client.RequestRegistrationCodeAsync(
                username, emailAddress).ConfigureAwait(false);
            IssuedVerificationCode confirmed = new IssuedVerificationCode(issued.ExpiresAtUtc,
                issued.IsReused, issued.EmailCorrelationId);
            lock (_registrationCodeLock)
            {
                if (version == _codeRequestVersion)
                {
                    _issuedCode = confirmed;
                }
            }
        }
        AccountStatus status = await SendAccountOperation(RequestCode, CanMapRegistrationFailure,
            operationName: nameof(RequestRegistrationCode)).ConfigureAwait(false);
        lock (_registrationCodeLock)
        {
            return version == _codeRequestVersion ? status : AccountStatus.OperationDiscarded;
        }
    }

    public IssuedVerificationCode ReadIssuedCode()
    {
        lock (_registrationCodeLock)
        {
            return _issuedCode ?? throw new InvalidOperationException(
                "No registration code has been issued.");
        }
    }

    public async Task<EmailDeliveryStatus> GetEmailDeliveryStatus(
        string correlationId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Proxy.AccountServiceClient client = _createClient();
        using CancellationTokenRegistration cancellation = cancellationToken.Register(client.Abort);
        try
        {
            Proxy.EmailDeliveryStatus status = await RemoteCall.SendServiceCall(client,
                () => client.GetEmailDeliveryStatusAsync(correlationId), _logger,
                nameof(GetEmailDeliveryStatus), cancellationToken)
                .ConfigureAwait(false);
            if (status == Proxy.EmailDeliveryStatus.Failed)
            {
                _logger.LogWarning("The verification email could not be sent. "
                    + "EmailCorrelationId: {EmailCorrelationId}", correlationId);
            }
            return MapEmailDeliveryStatus(status);
        }
        catch (Exception exception) when (cancellationToken.IsCancellationRequested
            && (RemoteCall.IsConnectionFailure(exception)
                || exception is ObjectDisposedException))
        {
            throw new OperationCanceledException("Email delivery tracking was cancelled.",
                exception, cancellationToken);
        }
    }

    private static EmailDeliveryStatus MapEmailDeliveryStatus(
        Proxy.EmailDeliveryStatus remoteStatus)
    {
        EmailDeliveryStatus status = remoteStatus switch
        {
            Proxy.EmailDeliveryStatus.Unknown => EmailDeliveryStatus.Unknown,
            Proxy.EmailDeliveryStatus.Pending => EmailDeliveryStatus.Pending,
            Proxy.EmailDeliveryStatus.Sent => EmailDeliveryStatus.Sent,
            Proxy.EmailDeliveryStatus.Failed => EmailDeliveryStatus.Failed,
            _ => throw new InvalidOperationException("The email delivery status is invalid.")
        };
        return status;
    }

    public Task<AccountStatus> CompleteRegistration(NewAccount account)
    {
        if (account == null)
        {
            throw new ArgumentNullException(nameof(account));
        }
        Proxy.NewAccount registration = new Proxy.NewAccount
        {
            VerificationCode = account.VerificationCode,
            Username = account.Username,
            EmailAddress = account.EmailAddress,
            Password = account.Password,
            PreferredLocaleCode = account.PreferredLocaleCode,
            ProfileImage = account.ProfileImage == null ? null : new Proxy.ImageContent
            {
                Content = account.ProfileImage.Content,
                MediaType = account.ProfileImage.MediaType
            }
        };
        async Task RegisterAccount(Proxy.AccountServiceClient client)
        {
            Proxy.AccountReference created = await client.CompleteRegistrationAsync(registration)
                .ConfigureAwait(false);
            if (created == null || created.AccountId <= 0)
            {
                throw new InvalidOperationException("The service returned no registered account.");
            }
        }
        return SendAccountOperation(RegisterAccount, CanMapRegistrationFailure);
    }

    public Task<AccountStatus> ChangePassword(
        string sessionToken, string currentPassword, string newPassword)
    {
        return SendAccountOperation(client => client.ChangePasswordAsync(
            sessionToken, currentPassword, newPassword),
            failure => failure is Proxy.AccountFailure.InvalidPassword
                or Proxy.AccountFailure.IncorrectCurrentPassword
                or Proxy.AccountFailure.InactiveAccount,
            sessionToken, nameof(ChangePassword));
    }

    public Task<AccountStatus> RequestPasswordResetCode(string emailAddress)
    {
        return SendAccountOperation(client => client.RequestPasswordResetCodeAsync(emailAddress),
            failure => failure == Proxy.AccountFailure.InvalidEmailAddress);
    }

    public Task<AccountStatus> ResetPassword(
        string emailAddress, string verificationCode, string newPassword)
    {
        return SendAccountOperation(client => client.ResetPasswordAsync(
            emailAddress, verificationCode, newPassword),
            failure => failure is Proxy.AccountFailure.InvalidEmailAddress
                or Proxy.AccountFailure.InvalidVerificationCode
                or Proxy.AccountFailure.ExpiredVerificationCode
                or Proxy.AccountFailure.InvalidPassword);
    }

    public Task<AccountStatus> DeactivateAccount(string sessionToken, string currentPassword)
    {
        return SendAccountOperation(client => client.DeactivateAccountAsync(
            sessionToken, currentPassword),
            failure => failure is Proxy.AccountFailure.IncorrectCurrentPassword
                or Proxy.AccountFailure.InactiveAccount
                or Proxy.AccountFailure.ActiveMatchInProgress,
            sessionToken, nameof(DeactivateAccount));
    }

    private async Task<AccountStatus> SendAccountOperation(
        Func<Proxy.AccountServiceClient, Task> operation,
        Func<Proxy.AccountFailure, bool> canMapFailure,
        string? sessionToken = null, string? operationName = null)
    {
        AccountStatus status;
        try
        {
            Proxy.AccountServiceClient client = _createClient();
            await RemoteCall.SendServiceCall(
                client, () => operation(client), _logger, operationName)
                .ConfigureAwait(false);
            status = AccountStatus.Success;
        }
        catch (FaultException<Proxy.AccountFault> fault) when (canMapFailure(fault.Detail.Reason))
        {
            status = MapFailure(fault.Detail.Reason);
        }
        catch (FaultException<Proxy.SessionFault> fault) when (
            sessionToken != null && fault.Detail.Reason is Proxy.SessionFailure.MissingSessionToken
                or Proxy.SessionFailure.InvalidSession or Proxy.SessionFailure.InactiveAccount)
        {
            RemoteCall.ReportSessionRejection(fault, sessionToken);
            status = MapSessionFailure(fault.Detail.Reason);
        }
        catch (Exception exception) when (RemoteCall.IsConnectionFailure(exception))
        {
            status = AccountStatus.ServiceUnavailable;
        }
        return status;
    }

    private static AccountStatus MapSessionFailure(Proxy.SessionFailure failure)
    {
        AccountStatus status = failure switch
        {
            Proxy.SessionFailure.MissingSessionToken => AccountStatus.MissingSessionToken,
            Proxy.SessionFailure.InvalidSession => AccountStatus.InvalidSession,
            Proxy.SessionFailure.InactiveAccount => AccountStatus.InactiveAccount,
            _ => throw new InvalidOperationException(
                "The account service returned an unsupported session failure.")
        };
        return status;
    }

    private static bool CanMapRegistrationFailure(Proxy.AccountFailure failure)
    {
        return failure is Proxy.AccountFailure.MissingRegistrationData
            or Proxy.AccountFailure.InvalidUsername or Proxy.AccountFailure.InvalidEmailAddress
            or Proxy.AccountFailure.InvalidPassword or Proxy.AccountFailure.InvalidLocale
            or Proxy.AccountFailure.InvalidImage or Proxy.AccountFailure.UsernameUnavailable
            or Proxy.AccountFailure.EmailUnavailable or Proxy.AccountFailure.InvalidVerificationCode
            or Proxy.AccountFailure.ExpiredVerificationCode;
    }

    private static AccountStatus MapFailure(Proxy.AccountFailure failure)
    {
        AccountStatus status = failure switch
        {
            Proxy.AccountFailure.MissingRegistrationData =>
                AccountStatus.MissingRequiredInformation,
            Proxy.AccountFailure.InvalidUsername => AccountStatus.InvalidUsername,
            Proxy.AccountFailure.InvalidEmailAddress => AccountStatus.InvalidEmailFormat,
            Proxy.AccountFailure.InvalidPassword => AccountStatus.InvalidPassword,
            Proxy.AccountFailure.InvalidLocale => AccountStatus.InvalidLocale,
            Proxy.AccountFailure.InvalidImage => AccountStatus.InvalidProfileImage,
            Proxy.AccountFailure.UsernameUnavailable => AccountStatus.UsernameUnavailable,
            Proxy.AccountFailure.EmailUnavailable => AccountStatus.EmailUnavailable,
            Proxy.AccountFailure.InvalidVerificationCode => AccountStatus.InvalidVerificationCode,
            Proxy.AccountFailure.ExpiredVerificationCode => AccountStatus.ExpiredVerificationCode,
            Proxy.AccountFailure.IncorrectCurrentPassword => AccountStatus.IncorrectCurrentPassword,
            Proxy.AccountFailure.InactiveAccount => AccountStatus.InactiveAccount,
            Proxy.AccountFailure.ActiveMatchInProgress => AccountStatus.ActiveMatchInProgress,
            _ => throw new ArgumentOutOfRangeException(nameof(failure))
        };
        return status;
    }
}
