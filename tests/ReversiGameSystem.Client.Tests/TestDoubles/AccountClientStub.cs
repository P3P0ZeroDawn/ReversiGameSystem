using System;
using System.Threading;
using System.Threading.Tasks;
using ReversiGameSystem.Accounts;
using ReversiGameSystem.Verification;

namespace ReversiGameSystem.Client.Tests.TestDoubles;

internal sealed class AccountClientStub : IAccountClient
{
    private const int CodeLifetimeMinutes = 5;
    private readonly TaskCompletionSource<AccountStatus> _request =
        new TaskCompletionSource<AccountStatus>();

    private readonly TaskCompletionSource<AccountStatus> _registrationResponse =
        new TaskCompletionSource<AccountStatus>();

    internal int RequestCalls { get; private set; }

    internal int RegistrationCalls { get; private set; }

    internal string Username { get; private set; } = string.Empty;

    internal string EmailAddress { get; private set; } = string.Empty;

    internal string RegisteredUsername { get; private set; } = string.Empty;

    internal string RegisteredEmail { get; private set; } = string.Empty;

    internal bool DelayRequest { get; set; }

    internal bool DelayRegistration { get; set; }

    internal Exception? RequestFailure { get; set; }

    internal Exception? RegistrationFailure { get; set; }

    internal Exception? RecoveryRequestFailure { get; set; }

    internal Exception? PasswordResetFailure { get; set; }

    internal Task<AccountStatus>? PendingRecoveryRequest { get; set; }

    internal Task<AccountStatus> PasswordChange { get; set; } =
        Task.FromResult(AccountStatus.Success);

    internal AccountStatus RecoveryRequestStatus { get; set; } = AccountStatus.Success;

    internal AccountStatus PasswordResetStatus { get; set; } = AccountStatus.Success;

    internal bool ThrowOnRegistration { get; set; }

    internal AccountStatus RequestStatus { get; set; } = AccountStatus.Success;

    internal AccountStatus RegistrationStatus { get; set; } = AccountStatus.Success;

    internal int DeliveryQueries { get; private set; }

    internal Func<string, CancellationToken, Task<EmailDeliveryStatus>>? ReadDeliveryStatus
    {
        get; set;
    }

    internal IssuedVerificationCode IssuedCode { get; set; } =
        new IssuedVerificationCode(DateTime.UtcNow.AddMinutes(CodeLifetimeMinutes), false, null);

    public IssuedVerificationCode ReadIssuedCode()
    {
        return IssuedCode;
    }

    public Task<EmailDeliveryStatus> GetEmailDeliveryStatus(
        string correlationId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DeliveryQueries++;
        return ReadDeliveryStatus?.Invoke(correlationId, cancellationToken)
            ?? Task.FromResult(EmailDeliveryStatus.Unknown);
    }

    public Task<AccountStatus> RequestRegistrationCode(string username, string emailAddress)
    {
        RequestCalls++;
        Username = username;
        EmailAddress = emailAddress;
        if (RequestFailure != null)
        {
            return Task.FromException<AccountStatus>(RequestFailure);
        }
        Task<AccountStatus> status = DelayRequest
            ? _request.Task : Task.FromResult(RequestStatus);
        return status;
    }

    public Task<AccountStatus> CompleteRegistration(NewAccount account)
    {
        RegistrationCalls++;
        if (ThrowOnRegistration)
        {
            throw new InvalidOperationException("Unexpected test failure.");
        }
        if (RegistrationFailure != null)
        {
            return Task.FromException<AccountStatus>(RegistrationFailure);
        }
        RegisteredUsername = account.Username;
        RegisteredEmail = account.EmailAddress;
        return DelayRegistration
            ? _registrationResponse.Task : Task.FromResult(RegistrationStatus);
    }

    public Task<AccountStatus> ChangePassword(
        string sessionToken, string currentPassword, string newPassword)
    {
        return PasswordChange;
    }

    public Task<AccountStatus> RequestPasswordResetCode(string emailAddress)
    {
        return RecoveryRequestFailure == null
            ? PendingRecoveryRequest ?? Task.FromResult(RecoveryRequestStatus)
            : Task.FromException<AccountStatus>(RecoveryRequestFailure);
    }

    public Task<AccountStatus> ResetPassword(
        string emailAddress, string verificationCode, string newPassword)
    {
        return PasswordResetFailure == null
            ? Task.FromResult(PasswordResetStatus)
            : Task.FromException<AccountStatus>(PasswordResetFailure);
    }

    public Task<AccountStatus> DeactivateAccount(string sessionToken, string currentPassword)
    {
        throw new NotSupportedException();
    }

    internal void CompleteDelayedRegistration(AccountStatus status)
    {
        _registrationResponse.SetResult(status);
    }

    internal void CompleteRequest(AccountStatus status)
    {
        _request.SetResult(status);
    }
}
