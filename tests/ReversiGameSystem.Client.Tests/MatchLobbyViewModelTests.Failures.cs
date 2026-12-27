using System;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Matches;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class MatchLobbyViewModelTests
{
    [TestMethod]
    public async Task ChangeTurnDuration_ServerFailure_PreservesConfirmedDuration()
    {
        using LobbyHost host = new LobbyHost { FailSettingsChange = true };
        using GameplayClient gameplay = MatchClientsTests.CreateGameplay(SessionToken);
        MatchLobbyViewModel lobby = CreateLobby(host, gameplay);
        lobby.StartMonitoringLobby();
        try
        {
            bool failed = false;
            try
            {
                await lobby.ChangeTurnDuration(UpdatedTurnSeconds);
            }
            catch (FaultException<Proxy.ServiceFault>)
            {
                failed = true;
            }

            (bool Failed, int TurnDurationSeconds) expected = (true, InitialTurnSeconds);
            Assert.AreEqual(expected, (failed, lobby.Lobby.TurnDurationSeconds));
        }
        finally
        {
            lobby.StopMonitoringLobby();
        }
    }

    [TestMethod]
    public async Task CancelMatch_ServerFailure_KeepsLobbyOpen()
    {
        using LobbyHost host = new LobbyHost { FailCancellation = true };
        using GameplayClient gameplay = MatchClientsTests.CreateGameplay(SessionToken);
        MatchLobbyViewModel lobby = CreateLobby(host, gameplay);
        lobby.StartMonitoringLobby();
        try
        {
            bool failed = false;
            try
            {
                await lobby.CancelMatch();
            }
            catch (FaultException<Proxy.ServiceFault>)
            {
                failed = true;
            }

            (bool Failed, bool ShouldReturnToMenu) expected = (true, false);
            Assert.AreEqual(expected, (failed, lobby.ShouldReturnToMenu));
        }
        finally
        {
            lobby.StopMonitoringLobby();
        }
    }

    [TestMethod]
    public async Task StartSystemMatch_ServerFailure_DoesNotNavigateToGame()
    {
        using LobbyHost host = new LobbyHost { FailSystemMatch = true };
        using GameplayClient gameplay = MatchClientsTests.CreateGameplay(SessionToken);
        MatchLobbyViewModel lobby = CreateLobby(host, gameplay);
        bool started = false;
        lobby.MatchStarted += ObserveStartedMatch;
        lobby.StartMonitoringLobby();
        try
        {
            bool failed = false;
            try
            {
                await lobby.StartSystemMatch();
            }
            catch (FaultException<Proxy.ServiceFault>)
            {
                failed = true;
            }

            (bool Failed, bool Started) expected = (true, false);
            Assert.AreEqual(expected, (failed, started));
        }
        finally
        {
            lobby.StopMonitoringLobby();
            lobby.MatchStarted -= ObserveStartedMatch;
        }

        void ObserveStartedMatch()
        {
            started = true;
        }
    }

    [TestMethod]
    public async Task RestoreLobbySubscription_ConfirmedSettings_UpdatesViewModelDuration()
    {
        using LobbyHost host = new LobbyHost { RestoredTurnSeconds = UpdatedTurnSeconds };
        using GameplayClient gameplay = MatchClientsTests.CreateGameplay(SessionToken);
        await host.Client.CreateMatch(InitialTurnSeconds, TestContext.CancellationToken);
        MatchLobbyViewModel lobby = new MatchLobbyViewModel(host.Client, gameplay,
            CreateSession(), host.Client.ReadCurrentLobby());
        using ManualResetEventSlim restored = new ManualResetEventSlim();
        lobby.ConnectionStatusChanged += ObserveRestoredLobby;
        lobby.StartMonitoringLobby();
        try
        {
            host.Client.NotifyNetworkLost();
            host.Client.NotifyNetworkRecovered();
            const int MaximumWaitSeconds = 5;
            bool received = restored.Wait(TimeSpan.FromSeconds(MaximumWaitSeconds),
                TestContext.CancellationToken);

            Assert.IsTrue(received);
        }
        finally
        {
            lobby.StopMonitoringLobby();
            lobby.ConnectionStatusChanged -= ObserveRestoredLobby;
        }

        void ObserveRestoredLobby()
        {
            if (lobby.Lobby.TurnDurationSeconds == UpdatedTurnSeconds)
            {
                restored.Set();
            }
        }
    }
}
