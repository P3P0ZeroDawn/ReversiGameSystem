using Microsoft.Extensions.Logging.Abstractions;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.FriendshipApplicationService;

public abstract class FriendshipApplicationServiceTestBase
{
    private protected UtcClockStub Clock { get; }

    private protected SessionStore Sessions { get; }

    private protected FriendshipRepositoryStub Friendships { get; }

    private protected RecordingLogger<
        Server.Application.Friendships.FriendshipApplicationService> Logger
    { get; } =
        new RecordingLogger<Server.Application.Friendships.FriendshipApplicationService>();

    protected Server.Application.Friendships.FriendshipApplicationService Service { get; }

    protected FriendshipApplicationServiceTestBase()
    {
        Clock = new UtcClockStub();
        Sessions = new SessionStore(Clock, NullLogger<SessionStore>.Instance);
        Friendships = new FriendshipRepositoryStub();
        Service = new Server.Application.Friendships.FriendshipApplicationService(
            Sessions,
            Friendships,
            Logger);
    }

    protected string AddAuthenticatedSession(
        long accountId,
        string username,
        string localeCode = "en-US")
    {
        return TestSessionHelper.CreateSession(
            Sessions,
            accountId,
            username,
            localeCode).SessionToken;
    }
}
