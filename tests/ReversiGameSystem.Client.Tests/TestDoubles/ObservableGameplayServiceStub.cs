using System;
using System.Net;
using System.Net.Sockets;
using System.ServiceModel;
using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests.TestDoubles;

[ServiceContract(Name = "IGameplayMatchService", Namespace = "urn:reversi:services:v1",
    CallbackContract = typeof(Proxy.IGameplayMatchServiceCallback))]
internal interface IObservableGameplayTestService
{
    [OperationContract]
    [FaultContract(typeof(Proxy.MatchFault))]
    [FaultContract(typeof(Proxy.ServiceFault))]
    public Proxy.MatchHistoryResult GetMatchHistory(string sessionToken);
    [OperationContract]
    [FaultContract(typeof(Proxy.MatchFault))]
    [FaultContract(typeof(Proxy.ServiceFault))]
    public Proxy.MatchDetails GetMatchDetails(string sessionToken, long matchId);
    [OperationContract]
    public void OpenMatchChannel(string sessionToken, long matchId);
    [OperationContract]
    public Proxy.MatchInformation[] GetObservableMatches(string sessionToken);
    [OperationContract]
    [FaultContract(typeof(Proxy.MatchFault))]
    public Proxy.MatchStateSnapshot ObserveMatch(string sessionToken, long matchId);
    [OperationContract]
    public Proxy.MatchInformation GetMatchInformation(string sessionToken, long matchId);
    [OperationContract]
    public Proxy.MatchStateSnapshot GetMatchState(string sessionToken, long matchId);
    [OperationContract]
    [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
    public Proxy.MoveRecord[] GetMoveHistory(string sessionToken, long matchId);
}

[ServiceContract(Name = "IMatchCatalogService", Namespace = "urn:reversi:services:v1",
    CallbackContract = typeof(Proxy.IMatchCatalogServiceCallback))]
internal interface IObservableCatalogTestService
{
    [OperationContract]
    public void OpenCatalogChannel(string sessionToken);
    [OperationContract]
    public void CloseCatalogChannel(string sessionToken);
    [OperationContract]
    public Proxy.AvailableMatch[] GetAvailableMatches(string sessionToken);
    [OperationContract]
    [FaultContract(typeof(Proxy.ServiceFault))]
    public Proxy.MatchInformation[] GetObservableMatches(string sessionToken);
}

[ServiceBehavior(InstanceContextMode = InstanceContextMode.Single,
    ConcurrencyMode = ConcurrencyMode.Multiple, UseSynchronizationContext = false)]
internal sealed class ObservableGameplayServiceStub
    : IObservableGameplayTestService, IObservableCatalogTestService, IDisposable
{
    private const int BoardCellCount = 64;
    private readonly ServiceHost _host;
    private Proxy.IGameplayMatchServiceCallback? _observerCallback;
    private Proxy.IMatchCatalogServiceCallback? _catalogCallback;
    private ICommunicationObject? _catalogConnection;
    internal ObservableGameplayServiceStub()
    {
        TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        string address = "net.tcp://localhost:" + port + "/ObservableGameplayTest";
        string catalogAddress = "net.tcp://localhost:" + port + "/ObservableCatalogTest";
        _host = new ServiceHost(this);
        _host.AddServiceEndpoint(typeof(IObservableGameplayTestService),
            new NetTcpBinding(SecurityMode.None), address);
        _host.AddServiceEndpoint(typeof(IObservableCatalogTestService),
            new NetTcpBinding(SecurityMode.None), catalogAddress);
        _host.Open();
        Gameplay = new GameplayClient("observer-test-session", address,
            NullLogger<GameplayClient>.Instance);
        Catalog = new MatchCatalogClient("observer-test-session", catalogAddress,
            NullLogger<MatchCatalogClient>.Instance);
    }

    internal GameplayClient Gameplay { get; }

    internal MatchCatalogClient Catalog { get; }

    public void OpenCatalogChannel(string sessionToken)
    {
        CatalogOpenCalls++;
        Volatile.Write(ref _catalogCallback,
            OperationContext.Current.GetCallbackChannel<Proxy.IMatchCatalogServiceCallback>());
        Volatile.Write(ref _catalogConnection, OperationContext.Current.Channel);
        BeforeCatalogOpenResponse?.Invoke();
    }

    public void CloseCatalogChannel(string sessionToken)
    {
        CatalogCloseCalls++;
    }

    public Proxy.AvailableMatch[] GetAvailableMatches(string sessionToken)
    {
        AvailableListCalls++;
        BeforeAvailableListResponse?.Invoke();
        return AvailableMatches;
    }
    internal int CatalogOpenCalls { get; private set; }
    internal int CatalogCloseCalls { get; private set; }
    internal int AvailableListCalls { get; private set; }
    internal Action? BeforeAvailableListResponse { get; set; }
    internal Action? BeforeCatalogOpenResponse { get; set; }
    internal bool IsCatalogChannelOpen
    {
        get
        {
            ICommunicationObject connection = Volatile.Read(ref _catalogConnection)
                ?? throw new InvalidOperationException("The catalog channel is unavailable.");
            return connection.State == CommunicationState.Opened;
        }
    }
    internal Proxy.AvailableMatch[] AvailableMatches { get; set; } =
        Array.Empty<Proxy.AvailableMatch>();
    internal int HistoryCalls { get; private set; }
    internal bool HasExcludedMatches { get; set; }
    internal bool HasInconclusiveMatches { get; set; }
    internal int DetailsCalls { get; private set; }
    internal int OpenCalls { get; private set; }
    internal int MoveHistoryCalls { get; private set; }
    internal bool FailMoveHistory { get; set; }
    internal long StateVersion { get; set; } = 1;
    internal Proxy.MatchState MatchState { get; set; } = Proxy.MatchState.InProgress;
    internal Proxy.MatchConclusion? Conclusion { get; set; }
    internal Proxy.BoardCellState[] Board { get; set; } = new Proxy.BoardCellState[BoardCellCount];
    internal int BlackPieceCount { get; set; } = 2;
    internal int WhitePieceCount { get; set; } = 2;
    internal Proxy.MoveRecord[] Moves { get; set; } = Array.Empty<Proxy.MoveRecord>();
    internal bool DisconnectNextStateRead { get; set; }
    internal Proxy.MatchFailure? ObservationFailure { get; set; }
    internal Action? BeforeMoveHistoryResponse { get; set; }
    internal bool IsObserverChannelOpen
    {
        get { return IsCallbackChannelOpen(Volatile.Read(ref _observerCallback)); }
    }

    internal void DisconnectObserverChannel()
    {
        Proxy.IGameplayMatchServiceCallback? callback = Volatile.Read(ref _observerCallback);
        if (callback is ICommunicationObject channel)
        {
            channel.Abort();
        }
    }
    internal Proxy.MatchFailure? HistoryFailure { get; set; }
    internal bool DetailsTechnicalFailure { get; set; }
    internal Action? BeforeHistoryResponse { get; set; }
    internal Action? BeforeDetailsResponse { get; set; }
    internal Proxy.MatchSummary[] History { get; set; } = new[]
    {
        new Proxy.MatchSummary
        {
            MatchId = 19,
            AssignedSeatNumber = 1,
            Participants = CreateInformation(19).Participants,
            State = Proxy.MatchState.Finished,
            RecordedAtUtc = DateTime.UtcNow,
            BlackPieceCount = 35,
            WhitePieceCount = 29,
            Conclusion = new Proxy.MatchConclusion { WinnerSeatNumber = 1 }
        }
    };
    internal Proxy.MatchDetails Recording { get; set; } = CreateRecording();
    internal int ListCalls { get; private set; }
    internal int ObserveCalls { get; private set; }
    internal Action? BeforeListResponse { get; set; }
    internal Proxy.MatchInformation[] Matches { get; set; } =
        new[] { CreateInformation(19), CreateInformation(20) };

    internal static ClientSession CreateSession()
    {
        ClientSession session = new ClientSession();
        session.StartAuthenticated(new AuthenticatedAccountSession("observer-test-session",
            1, "Observer", "observer@example.test", "en-US", DateTime.UtcNow.AddHours(1)));
        return session;
    }

    private static Proxy.MatchInformation CreateInformation(long matchId)
    {
        return new Proxy.MatchInformation
        {
            MatchId = matchId,
            AssignedSeatNumber = 1,
            TurnDurationSeconds = 40,
            Participants = new[]
            {
                new Proxy.MatchParticipantSummary { SeatNumber = 1, DisplayName = "Creator" },
                new Proxy.MatchParticipantSummary { SeatNumber = 2, DisplayName = "Opponent" }
            }
        };
    }

    private static Proxy.MatchDetails CreateRecording()
    {
        const int RecordedCellIndex = 7;
        Proxy.BoardCellState[] first = new Proxy.BoardCellState[BoardCellCount];
        Proxy.BoardCellState[] final = new Proxy.BoardCellState[BoardCellCount];
        final[RecordedCellIndex] = Proxy.BoardCellState.White;
        return new Proxy.MatchDetails
        {
            MatchId = 19,
            Participants = CreateInformation(19).Participants,
            State = Proxy.MatchState.Finished,
            TurnDurationSeconds = 40,
            RecordedAtUtc = DateTime.UtcNow,
            Conclusion = new Proxy.MatchConclusion { WinnerSeatNumber = 2 },
            BoardFrames = new[] { first, final },
            Moves = new[]
            {
                new Proxy.MoveRecord
                {
                    MoveNumber = 1, SeatNumber = 2, Row = 0, Column = RecordedCellIndex,
                    PlayedAtUtc = DateTime.UtcNow, FlippedPieceCount = 1,
                    Origin = Proxy.MoveOrigin.Timeout
                }
            }
        };
    }

    public void OpenMatchChannel(string sessionToken, long matchId)
    {
        OpenCalls++;
    }

    public Proxy.MatchHistoryResult GetMatchHistory(string sessionToken)
    {
        HistoryCalls++;
        if (HistoryFailure.HasValue)
        {
            throw new FaultException<Proxy.MatchFault>(
                new Proxy.MatchFault { Reason = HistoryFailure.Value });
        }
        BeforeHistoryResponse?.Invoke();
        return new Proxy.MatchHistoryResult
        {
            Matches = History,
            HasExcludedMatches = HasExcludedMatches,
            HasInconclusiveMatches = HasInconclusiveMatches
        };
    }

    public Proxy.MatchDetails GetMatchDetails(string sessionToken, long matchId)
    {
        DetailsCalls++;
        if (DetailsTechnicalFailure)
        {
            throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
        }
        BeforeDetailsResponse?.Invoke();
        return Recording;
    }

    public Proxy.MatchInformation[] GetObservableMatches(string sessionToken)
    {
        ListCalls++;
        BeforeListResponse?.Invoke();
        return Matches;
    }

    internal void PublishCatalogChanges()
    {
        Proxy.IMatchCatalogServiceCallback callback = Volatile.Read(ref _catalogCallback)
            ?? throw new InvalidOperationException("No catalog channel has been registered.");
        callback.OnAvailableMatchesChanged();
        callback.OnObservableMatchesChanged();
    }

    public Proxy.MatchStateSnapshot ObserveMatch(string sessionToken, long matchId)
    {
        ObserveCalls++;
        if (ObservationFailure.HasValue)
        {
            throw new FaultException<Proxy.MatchFault>(
                new Proxy.MatchFault { Reason = ObservationFailure.Value });
        }

        Volatile.Write(ref _observerCallback,
            OperationContext.Current.GetCallbackChannel<Proxy.IGameplayMatchServiceCallback>());
        return GetMatchState(sessionToken, matchId);
    }

    internal void PublishMatchState(long matchId)
    {
        Proxy.IGameplayMatchServiceCallback callback = Volatile.Read(ref _observerCallback)
            ?? throw new InvalidOperationException("No observer channel has been registered.");
        callback.OnMatchStateChanged(GetMatchState(string.Empty, matchId));
    }

    public Proxy.MatchInformation GetMatchInformation(string sessionToken, long matchId)
    {
        return CreateInformation(matchId);
    }

    public Proxy.MatchStateSnapshot GetMatchState(string sessionToken, long matchId)
    {
        if (DisconnectNextStateRead)
        {
            DisconnectNextStateRead = false;
            OperationContext.Current.Channel.Abort();
        }
        return new Proxy.MatchStateSnapshot
        {
            MatchId = matchId,
            MatchStateVersion = StateVersion,
            State = MatchState,
            Board = Board,
            BlackPieceCount = BlackPieceCount,
            WhitePieceCount = WhitePieceCount,
            Conclusion = Conclusion,
            CurrentTurnSeatNumber = 1
        };
    }

    public Proxy.MoveRecord[] GetMoveHistory(string sessionToken, long matchId)
    {
        MoveHistoryCalls++;
        if (FailMoveHistory)
        {
            throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
        }
        BeforeMoveHistoryResponse?.Invoke();
        return Moves;
    }

    private static bool IsCallbackChannelOpen(object? callback)
    {
        if (callback is not ICommunicationObject channel)
        {
            throw new InvalidOperationException("The callback channel is unavailable.");
        }

        return channel.State == CommunicationState.Opened;
    }

    public void Dispose()
    {
        Gameplay.Dispose();
        Catalog.Dispose();
        _host.Abort();
    }
}
