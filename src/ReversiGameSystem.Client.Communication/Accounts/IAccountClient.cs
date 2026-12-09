using System.Threading.Tasks;

namespace ReversiGameSystem.Accounts;

internal interface IAccountClient
{
    public Task<AccountStatus> RequestRegistrationCode(string username, string emailAddress);

    public Task<AccountStatus> CompleteRegistration(NewAccount account);

    public Task<AccountStatus> ChangePassword(
        string sessionToken, string currentPassword, string newPassword);

    public Task<AccountStatus> RequestPasswordResetCode(string emailAddress);

    public Task<AccountStatus> ResetPassword(
        string emailAddress, string verificationCode, string newPassword);

    public Task<AccountStatus> DeactivateAccount(string sessionToken, string currentPassword);
}
