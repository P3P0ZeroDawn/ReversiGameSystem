using System.Threading;
using System.Threading.Tasks;
using ReversiGameSystem.Verification;

namespace ReversiGameSystem.Accounts;

internal interface IAccountClient
{
    public Task<AccountStatus> RequestRegistrationCode(string username, string emailAddress);

    public IssuedVerificationCode ReadIssuedCode();

    public Task<EmailDeliveryStatus> GetEmailDeliveryStatus(
        string correlationId, CancellationToken cancellationToken);

    public Task<AccountStatus> CompleteRegistration(NewAccount account);

    public Task<AccountStatus> ChangePassword(
        string sessionToken, string currentPassword, string newPassword);

    public Task<AccountStatus> RequestPasswordResetCode(string emailAddress);

    public Task<AccountStatus> ResetPassword(
        string emailAddress, string verificationCode, string newPassword);

    public Task<AccountStatus> DeactivateAccount(string sessionToken, string currentPassword);
}
