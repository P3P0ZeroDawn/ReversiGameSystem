using System.Net;
using System.Net.Sockets;
using System.ServiceModel;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Matches;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Integration")]
public sealed class ClientServiceUnavailabilityTests
{
    private const string SessionToken = "unavailability-test-session";
    private const string GuestName = "TestGuest";
    private const string MessageContent = "Test message";
    private const long MatchId = 7;
    private const int DynamicPort = 0;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task LoadAvailableMatches_UnavailableServer_ReturnsServiceUnavailable()
    {
        using MatchCatalogClient client = new MatchCatalogClient(
            SessionToken, CreateUnavailableEndpoint(), NullLogger<MatchCatalogClient>.Instance);
        MatchStatus expectedStatus = MatchStatus.ServiceUnavailable;

        MatchStatus actualStatus = await client.LoadAvailableMatches(TestContext.CancellationToken);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public async Task LoadMatchHistory_UnavailableServer_ReturnsServiceUnavailable()
    {
        using GameplayClient client = new GameplayClient(
            SessionToken, CreateUnavailableEndpoint(), NullLogger<GameplayClient>.Instance);
        MatchStatus expectedStatus = MatchStatus.ServiceUnavailable;

        MatchStatus actualStatus = await client.LoadMatchHistory(TestContext.CancellationToken);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public async Task SendChatMessage_UnavailableServer_ReturnsServiceUnavailable()
    {
        using MatchChatClient client = new MatchChatClient(
            SessionToken, CreateUnavailableEndpoint(), NullLogger<MatchChatClient>.Instance);
        ChatStatus expectedStatus = ChatStatus.ServiceUnavailable;

        ChatStatus actualStatus = await client.SendChatMessage(MatchId, MessageContent,
            TestContext.CancellationToken);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public async Task LoadChatHistory_UnavailableServer_ReturnsServiceUnavailable()
    {
        using MatchChatClient client = new MatchChatClient(
            SessionToken, CreateUnavailableEndpoint(), NullLogger<MatchChatClient>.Instance);
        ChatStatus expectedStatus = ChatStatus.ServiceUnavailable;

        ChatStatus actualStatus = await client.LoadChatHistory(MatchId,
            TestContext.CancellationToken);

        Assert.AreEqual(expectedStatus, actualStatus);
    }

    [TestMethod]
    public async Task OpenGuestSession_UnavailableServer_ReturnsServiceUnavailable()
    {
        EndpointAddress endpoint = new EndpointAddress(CreateUnavailableEndpoint());
        SessionClient client = new SessionClient(NullLogger<SessionClient>.Instance, CreateClient);
        SessionStatus expectedStatus = SessionStatus.ServiceUnavailable;

        SessionStatus actualStatus = await client.OpenGuestSession(GuestName);

        Assert.AreEqual(expectedStatus, actualStatus);

        Proxy.SessionServiceClient CreateClient()
        {
            return new Proxy.SessionServiceClient(new NetTcpBinding(SecurityMode.None), endpoint);
        }
    }

    private static string CreateUnavailableEndpoint()
    {
        TcpListener listener = new TcpListener(IPAddress.Loopback, DynamicPort);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return "net.tcp://localhost:" + port + "/UnavailableTest/";
    }
}
