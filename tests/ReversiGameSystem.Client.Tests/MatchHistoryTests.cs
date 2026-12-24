using System;
using System.ServiceModel;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Client.Tests.TestDoubles;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Game;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class MatchHistoryTests
{
    private const long MatchId = 19;
    private const int RecordedColumn = 7;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ReopenHistory_ConfirmedSnapshot_RestoresEntriesBeforeQuery()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        ClientSession session = ObservableGameplayServiceStub.CreateSession();
        MatchHistoryViewModel previous = new MatchHistoryViewModel(session, service.Gameplay);
        await previous.LoadHistory();
        int confirmedCount = previous.Matches.Length;
        previous.StopLoadingHistory();

        MatchHistoryViewModel reopened = new MatchHistoryViewModel(session, service.Gameplay);
        int restoredCount = reopened.Matches.Length;
        reopened.StopLoadingHistory();

        Assert.AreEqual(confirmedCount, restoredCount);
    }

    [TestMethod]
    public async Task LoadHistory_RejectedRefresh_PreservesConfirmedEntries()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        MatchHistoryViewModel model = new MatchHistoryViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Gameplay);
        await model.LoadHistory();
        MatchHistoryItem[] confirmedEntries = model.Matches;
        service.HistoryFailure = Proxy.MatchFailure.InactiveAccount;

        await model.LoadHistory();
        MatchHistoryItem[] retainedEntries = model.Matches;
        model.StopLoadingHistory();

        Assert.AreSequenceEqual(confirmedEntries, retainedEntries);
    }

    [TestMethod]
    public async Task LoadHistory_RejectedQuery_DoesNotConfirmEmptyHistory()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.HistoryFailure = Proxy.MatchFailure.InactiveAccount;
        MatchHistoryViewModel model = new MatchHistoryViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Gameplay);

        await model.LoadHistory();
        bool historyAvailable = model.IsHistoryAvailable;
        model.StopLoadingHistory();

        Assert.IsFalse(historyAvailable);
    }

    [TestMethod]
    public async Task LoadHistory_ConfirmedEmptyResponse_MarksHistoryAvailable()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.History = Array.Empty<Proxy.MatchSummary>();
        MatchHistoryViewModel model = new MatchHistoryViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Gameplay);

        await model.LoadHistory();
        bool historyAvailable = model.IsHistoryAvailable;
        model.StopLoadingHistory();

        Assert.IsTrue(historyAvailable);
    }

    [TestMethod]
    public async Task LoadHistory_AndRecording_DoNotSubscribeToGameplay()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();

        await service.Gameplay.LoadMatchHistory(TestContext.CancellationToken);
        await service.Gameplay.LoadMatchDetails(MatchId, TestContext.CancellationToken);

        Assert.AreEqual(0, service.OpenCalls + service.ObserveCalls);
    }

    [TestMethod]
    public async Task LoadMatchHistory_ExpectedFault_ReturnsDomainStatus()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.HistoryFailure = Proxy.MatchFailure.InactiveAccount;

        MatchStatus status = await service.Gameplay.LoadMatchHistory(TestContext.CancellationToken);

        Assert.AreEqual(MatchStatus.InactiveAccount, status);
    }

    [TestMethod]
    public async Task LoadMatchDetails_TechnicalFault_PropagatesToErrorBoundary()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.DetailsTechnicalFailure = true;

        await Assert.ThrowsExactlyAsync<FaultException<Proxy.ServiceFault>>(
            () => service.Gameplay.LoadMatchDetails(MatchId, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task LoadMatchDetails_IncompleteFrames_DoesNotInventBoards()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.Recording.BoardFrames = Array.Empty<Proxy.BoardCellState[]>();

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => service.Gameplay.LoadMatchDetails(MatchId, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task LoadHistory_Guest_DoesNotQueryServer()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        ClientSession session = new ClientSession();
        session.StartGuest(new GuestAccountSession("guest-session", "Guest",
            DateTime.UtcNow.AddHours(1)));
        MatchHistoryViewModel model = new MatchHistoryViewModel(session, service.Gameplay);

        await model.LoadHistory();

        Assert.AreEqual(0, service.HistoryCalls);
        model.StopLoadingHistory();
    }

    [TestMethod]
    public async Task LoadHistory_SessionChangesDuringRequest_CancelsQuery()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        ClientSession session = ObservableGameplayServiceStub.CreateSession();
        service.BeforeHistoryResponse = session.Clear;
        MatchHistoryViewModel model = new MatchHistoryViewModel(session, service.Gameplay);

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => model.LoadHistory());
        model.StopLoadingHistory();
    }

    [TestMethod]
    public async Task LoadRecording_SessionChangesDuringRequest_RejectsNavigation()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        ClientSession session = ObservableGameplayServiceStub.CreateSession();
        MatchHistoryViewModel model = new MatchHistoryViewModel(session, service.Gameplay);
        await model.LoadHistory();
        service.BeforeDetailsResponse = session.Clear;

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            () => model.LoadRecording(MatchId));
        model.StopLoadingHistory();
    }

    [TestMethod]
    public async Task History_SessionEnds_RemovesConfirmedRows()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        ClientSession session = ObservableGameplayServiceStub.CreateSession();
        MatchHistoryViewModel model = new MatchHistoryViewModel(session, service.Gameplay);
        await model.LoadHistory();

        session.Clear();

        Assert.IsEmpty(model.Matches);
    }

    [TestMethod]
    public async Task Replay_NextFrame_UsesServerBoardWithoutRecalculatingMove()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        await service.Gameplay.LoadMatchDetails(MatchId, TestContext.CancellationToken);
        MatchReplayViewModel model = new MatchReplayViewModel(
            service.Gameplay.ReadMatchDetails(MatchId));

        model.NextFrame();

        Assert.AreEqual(DiscColor.White, model.ReadBoard()[0, RecordedColumn]);
    }

    [TestMethod]
    public async Task Replay_PreviousFrame_DoesNotPassInitialBoard()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        await service.Gameplay.LoadMatchDetails(MatchId, TestContext.CancellationToken);
        MatchReplayViewModel model = new MatchReplayViewModel(
            service.Gameplay.ReadMatchDetails(MatchId));

        model.PreviousFrame();

        Assert.AreEqual(0, model.FrameIndex);
    }

    [TestMethod]
    public async Task Replay_FinalFrame_StopsAutomaticPlayback()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        await service.Gameplay.LoadMatchDetails(MatchId, TestContext.CancellationToken);
        MatchReplayViewModel model = new MatchReplayViewModel(
            service.Gameplay.ReadMatchDetails(MatchId));
        model.TogglePlayback();

        model.NextFrame();

        Assert.IsFalse(model.IsPlaying);
    }

    [TestMethod]
    public async Task Replay_NoMoves_DoesNotStartAutomaticPlayback()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.Recording.Moves = Array.Empty<Proxy.MoveRecord>();
        service.Recording.BoardFrames = new[] { service.Recording.BoardFrames[0] };
        await service.Gameplay.LoadMatchDetails(MatchId, TestContext.CancellationToken);
        MatchReplayViewModel model = new MatchReplayViewModel(
            service.Gameplay.ReadMatchDetails(MatchId));

        model.TogglePlayback();

        Assert.IsFalse(model.IsPlaying);
    }

    [TestMethod]
    public async Task History_EmptyResponse_ShowsNoPrototypeMatches()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.History = Array.Empty<Proxy.MatchSummary>();
        MatchHistoryViewModel model = new MatchHistoryViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Gameplay);

        await model.LoadHistory();

        Assert.IsEmpty(model.Matches);
        model.StopLoadingHistory();
    }

    [TestMethod]
    public async Task Replay_PlayAfterFinalFrame_StartsFromInitialBoard()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        await service.Gameplay.LoadMatchDetails(MatchId, TestContext.CancellationToken);
        MatchReplayViewModel model = new MatchReplayViewModel(
            service.Gameplay.ReadMatchDetails(MatchId));
        model.NextFrame();

        model.TogglePlayback();

        Assert.AreEqual(0, model.FrameIndex);
    }

    [TestMethod]
    public async Task Replay_SystemParticipant_UsesSelectedLanguage()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.Recording.Participants[1].Kind = Proxy.ParticipantKind.System;
        await service.Gameplay.LoadMatchDetails(MatchId, TestContext.CancellationToken);
        MatchReplayViewModel model = new MatchReplayViewModel(
            service.Gameplay.ReadMatchDetails(MatchId));

        string name = model.GetPlayerName(2);

        Assert.AreEqual(LocalizationManager.Instance["Game_SystemPlayerName"], name);
    }

    [TestMethod]
    public async Task History_WinnerUsesSeat_InsteadOfDisplayName()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.History[0].Participants[1].DisplayName =
            service.History[0].Participants[0].DisplayName;
        service.History[0].Conclusion!.WinnerSeatNumber = 2;
        MatchHistoryViewModel model = new MatchHistoryViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Gameplay);

        await model.LoadHistory();

        Assert.AreEqual(LocalizationManager.Instance["MatchHistory_DefeatResult"],
            model.Matches[0].ResultText);
        model.StopLoadingHistory();
    }

    [TestMethod]
    public async Task History_InconclusiveConnectionLost_ShowsInconclusiveResultAndReason()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.History[0].State = Proxy.MatchState.Inconclusive;
        service.History[0].Conclusion!.Reason = Proxy.MatchEndReason.ConnectionLost;
        service.History[0].Conclusion!.WinnerSeatNumber = null;
        MatchHistoryViewModel model = new MatchHistoryViewModel(
            ObservableGameplayServiceStub.CreateSession(), service.Gameplay);
        LocalizationManager localization = LocalizationManager.Instance;

        await model.LoadHistory();

        MatchHistoryItem item = model.Matches[0];
        Assert.AreEqual(localization["MatchHistory_InconclusiveResult"], item.ResultText);
        Assert.Contains(localization["MatchHistory_InconclusiveState"], item.StateText);
        Assert.Contains(localization["MatchHistory_ConnectionLostReason"], item.EndReasonText);
        model.StopLoadingHistory();
    }

    [TestMethod]
    [DataRow((int)Proxy.MatchEndReason.Abandonment, "MatchHistory_AbandonmentReason")]
    [DataRow((int)Proxy.MatchEndReason.Inactivity, "MatchHistory_InactivityReason")]
    [DataRow((int)Proxy.MatchEndReason.NoLegalMoves, "MatchHistory_BoardCompletedReason")]
    [DataRow((int)Proxy.MatchEndReason.ConnectionLost, "MatchHistory_ConnectionLostReason")]
    public async Task Replay_FinalConclusion_ShowsHistoryEndReason(int reason, string messageKey)
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.Recording.Conclusion!.Reason = (Proxy.MatchEndReason)reason;
        await service.Gameplay.LoadMatchDetails(MatchId, TestContext.CancellationToken);
        MatchReplayViewModel model = new MatchReplayViewModel(
            service.Gameplay.ReadMatchDetails(MatchId));
        LocalizationManager localization = LocalizationManager.Instance;

        string description = model.EndReasonText;

        Assert.AreEqual(string.Format(localization["MatchHistory_EndReasonFormat"],
            localization[messageKey]), description);
    }

    [TestMethod]
    public async Task Replay_InconclusiveConnectionLost_MarksFinishedAndShowsInconclusiveResult()
    {
        using ObservableGameplayServiceStub service = new ObservableGameplayServiceStub();
        service.Recording.State = Proxy.MatchState.Inconclusive;
        service.Recording.Conclusion!.Reason = Proxy.MatchEndReason.ConnectionLost;
        service.Recording.Conclusion!.WinnerSeatNumber = null;
        await service.Gameplay.LoadMatchDetails(MatchId, TestContext.CancellationToken);
        MatchReplayViewModel model = new MatchReplayViewModel(
            service.Gameplay.ReadMatchDetails(MatchId));

        Assert.IsTrue(model.IsFinished);
        Assert.AreEqual(
            LocalizationManager.Instance["MatchHistory_InconclusiveResult"],
            model.FinalResult);
    }
}
