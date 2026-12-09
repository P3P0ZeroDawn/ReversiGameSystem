using System;
using System.Threading.Tasks;
using ReversiGameSystem.Accounts;

namespace ReversiGameSystem.Client.Tests.TestDoubles;

internal sealed class AccountClientStub : IAccountClient
{
    private readonly TaskCompletionSource<AccountStatus> _request =
        new TaskCompletionSource<AccountStatus>();

    internal int RequestCalls { get; private set; }

    internal int RegistrationCalls { get; private set; }

    internal string Username { get; private set; } = string.Empty;

    internal string EmailAddress { get; private set; } = string.Empty;

    internal string RegisteredUsername { get; private set; } = string.Empty;

    internal string RegisteredEmail { get; private set; } = string.Empty;

    private readonly TaskCompletionSource<AccountStatus> _registrationResponse =
        new TaskCompletionSource<AccountStatus>();

    internal bool DelayRequest { get; set; }

    internal bool DelayRegistration { get; set; }

    internal bool ThrowOnRegistration { get; set; }

    internal AccountStatus RequestStatus { get; set; } = AccountStatus.Success;

    internal AccountStatus RegistrationStatus { get; set; } = AccountStatus.Success;

    public Task<AccountStatus> RequestRegistrationCode(string username, string emailAddress)
    {
        RequestCalls++;
        Username = username;
        EmailAddress = emailAddress;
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
        RegisteredUsername = account.Username;
        RegisteredEmail = account.EmailAddress;
        return DelayRegistration
            ? _registrationResponse.Task : Task.FromResult(RegistrationStatus);
    }

    public Task<AccountStatus> ChangePassword(
        string sessionToken, string currentPassword, string newPassword)
    {
        throw new NotSupportedException();
    }

    public Task<AccountStatus> RequestPasswordResetCode(string emailAddress)
    {
        throw new NotSupportedException();
    }

    public Task<AccountStatus> ResetPassword(
        string emailAddress, string verificationCode, string newPassword)
    {
        throw new NotSupportedException();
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
