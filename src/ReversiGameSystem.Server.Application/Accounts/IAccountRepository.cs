namespace ReversiGameSystem.Server.Application.Accounts;

public interface IAccountRepository
{
    public AccountResult<LoginAccount> FindByLogin(string loginIdentifier);

    public AccountResult<LoginAccount> FindByEmail(string emailAddress);

    public AccountResult<LoginAccount> FindById(long accountId);

    public AccountStatus CheckRegistrationAvailability(string username, string emailAddress);

    public AccountResult<long> CreateAccount(AccountRegistrationData registration);

    public AccountStatus UpdatePasswordHash(long accountId, string newPasswordHash);

    public AccountStatus DeactivateAccount(long accountId);
}
