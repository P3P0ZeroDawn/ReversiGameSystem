using System;
using System.ServiceModel;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Matches;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class ServerConnectionFactoryTests
{
    internal static Action[] CreateTests()
    {
        ServerConnectionFactoryTests suite = new ServerConnectionFactoryTests();
        return new Action[]
        {
            suite.GetServerHost_VariableAbsent_ReturnsLocalhost,
            suite.GetServerHost_EnvironmentVariableProvided_ReturnsConfiguredHost,
            suite.CreateEndpointAddress_ValidHost_RewritesAddressPreservingPortAndPath,
            suite.CreateMatchClients_CustomHost_PreservesConfiguredPortsAndPaths,
            () => suite.GetServerHost_WhitespaceOrInvalidHost_ThrowsInvalidOperationException("   ")
        };
    }

    [TestMethod]
    public void GetServerHost_VariableAbsent_ReturnsLocalhost()
    {
        string? previousValue = Environment.GetEnvironmentVariable(
            ServerConnectionFactory.ServerHostVariable);
        try
        {
            Environment.SetEnvironmentVariable(
                ServerConnectionFactory.ServerHostVariable,
                null);

            string host = ServerConnectionFactory.GetServerHost(includeEnvironmentFile: false);

            Assert.AreEqual(ServerConnectionFactory.DefaultHost, host);
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                ServerConnectionFactory.ServerHostVariable,
                previousValue);
        }
    }

    [TestMethod]
    public void GetServerHost_EnvironmentVariableProvided_ReturnsConfiguredHost()
    {
        string? previousValue = Environment.GetEnvironmentVariable(
            ServerConnectionFactory.ServerHostVariable);
        string configuredHost = "192.168.137.1";
        try
        {
            Environment.SetEnvironmentVariable(
                ServerConnectionFactory.ServerHostVariable,
                configuredHost);

            string host = ServerConnectionFactory.GetServerHost(includeEnvironmentFile: false);

            Assert.AreEqual(configuredHost, host);
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                ServerConnectionFactory.ServerHostVariable,
                previousValue);
        }
    }

    [TestMethod]
    public void CreateEndpointAddress_ValidHost_RewritesAddressPreservingPortAndPath()
    {
        string? previousValue = Environment.GetEnvironmentVariable(
            ServerConnectionFactory.ServerHostVariable);
        string customHost = "192.168.1.50";
        try
        {
            Environment.SetEnvironmentVariable(
                ServerConnectionFactory.ServerHostVariable,
                customHost);

            EndpointAddress endpointAddress =
                ServerConnectionFactory.CreateEndpointAddress("SessionEndpoint");

            Assert.AreEqual(
                "net.tcp://192.168.1.50:8091/ReversiGameSystem/Session",
                endpointAddress.Uri.AbsoluteUri);
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                ServerConnectionFactory.ServerHostVariable,
                previousValue);
        }
    }

    [TestMethod]
    public void CreateMatchClients_CustomHost_PreservesConfiguredPortsAndPaths()
    {
        string? previousValue = Environment.GetEnvironmentVariable(
            ServerConnectionFactory.ServerHostVariable);
        string customHost = "10.0.0.5";
        try
        {
            Environment.SetEnvironmentVariable(
                ServerConnectionFactory.ServerHostVariable,
                customHost);

            using MatchLobbyClient lobbyCallback = new MatchLobbyClient(
                "test-session", NullLogger<MatchLobbyClient>.Instance);
            using GameplayClient gameplayCallback = new GameplayClient(
                "test-session", NullLogger<GameplayClient>.Instance);
            using MatchChatClient chatCallback = new MatchChatClient(
                "test-session", NullLogger<MatchChatClient>.Instance);
            using Proxy.MatchLobbyServiceClient lobby = ServerConnectionFactory.CreateLobbyClient(
                new InstanceContext(lobbyCallback));
            using Proxy.GameplayMatchServiceClient gameplay =
                ServerConnectionFactory.CreateGameplayClient(new InstanceContext(gameplayCallback));
            using Proxy.MatchChatServiceClient chat = ServerConnectionFactory.CreateChatClient(
                new InstanceContext(chatCallback));
            Assert.AreEqual(
                "net.tcp://10.0.0.5:8095/ReversiGameSystem/MatchLobby",
                lobby.Endpoint.Address.Uri.AbsoluteUri);
            Assert.AreEqual(
                "net.tcp://10.0.0.5:8096/ReversiGameSystem/GameplayMatch",
                gameplay.Endpoint.Address.Uri.AbsoluteUri);
            Assert.AreEqual(
                "net.tcp://10.0.0.5:8097/ReversiGameSystem/MatchChat",
                chat.Endpoint.Address.Uri.AbsoluteUri);
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                ServerConnectionFactory.ServerHostVariable,
                previousValue);
        }
    }

    [TestMethod]
    [DataRow("   ")]
    [DataRow("https://localhost")]
    [DataRow("localhost:8091")]
    [DataRow("localhost/path")]
    public void GetServerHost_WhitespaceOrInvalidHost_ThrowsInvalidOperationException(
        string invalidHost)
    {
        string? previousValue = Environment.GetEnvironmentVariable(
            ServerConnectionFactory.ServerHostVariable);
        try
        {
            Environment.SetEnvironmentVariable(
                ServerConnectionFactory.ServerHostVariable,
                invalidHost);

            Assert.Throws<InvalidOperationException>(
                () => ServerConnectionFactory.GetServerHost());
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                ServerConnectionFactory.ServerHostVariable,
                previousValue);
        }
    }
}
