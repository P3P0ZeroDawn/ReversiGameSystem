using System.Threading.Tasks;
using ReversiGameSystem.Verification;

namespace ReversiGameSystem.Authentication;

internal interface ISessionClient
{
    public Task<SessionStatus> RequestLoginCode(string loginIdentifier, string password);

    public IssuedVerificationCode ReadIssuedCode();

    public Task<SessionStatus> CompleteLogin(
        string loginIdentifier,
        string verificationCode);

    public Task<SessionStatus> OpenGuestSession(string displayName);

    public Task<SessionStatus> CloseSession(string sessionToken);

    public Task<SessionStatus> ReportSessionHeartbeat(string sessionToken);

    public AuthenticatedAccountSession ReadAuthenticatedSession();

    public GuestAccountSession ReadGuestSession();

    public void DiscardSession();
}
