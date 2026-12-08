using System.Threading.Tasks;

namespace ReversiGameSystem.Authentication;

internal interface ISessionClient
{
    Task<SessionStatus> RequestLoginCode(string loginIdentifier, string password);

    Task<SessionStatus> CompleteLogin(
        string loginIdentifier,
        string verificationCode);

    Task<SessionStatus> OpenGuestSession(string displayName);

    Task<SessionStatus> CloseSession(string sessionToken);

    Task<SessionStatus> ReportSessionHeartbeat(string sessionToken);

    AuthenticatedAccountSession ReadAuthenticatedSession();

    GuestAccountSession ReadGuestSession();

    void DiscardSession();
}
