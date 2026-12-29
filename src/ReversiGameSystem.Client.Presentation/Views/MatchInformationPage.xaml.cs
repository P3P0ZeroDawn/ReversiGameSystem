using System;
using System.ComponentModel;
using System.IO;
using System.ServiceModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Game;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Profiles;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Views;

public partial class MatchInformationPage : Page
{
    private const int BlackSeatNumber = 1;
    private const int WhiteSeatNumber = 2;
    private const int ReplayFrameIntervalMilliseconds = 900;
    private readonly MatchReplayViewModel? _replay;
    private readonly DialogService _dialogService =
        new DialogService(LocalizationManager.Instance);
    private readonly DispatcherTimer _replayTimer;
    private readonly MatchObservationViewModel? _spectator;
    private bool _spectatorQueryFailureShown;

    internal MatchInformationPage(MatchRecording recording)
    {
        InitializeComponent();
        _replay = new MatchReplayViewModel(recording);
        _replayTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(ReplayFrameIntervalMilliseconds)
        };
        _replayTimer.Tick += OnReplayTimerTick;
        Loaded += OnReplayLoaded;
        Unloaded += OnPageUnloaded;
        replayControlsPanel.Visibility = Visibility.Visible;
        ShowLocalizedInformation();
        ShowFrame();
    }

    internal MatchInformationPage(GameplayClient gameplay, long matchId)
    {
        InitializeComponent();
        _replayTimer = new DispatcherTimer();
        _spectator = new MatchObservationViewModel(gameplay, ClientRuntime.CurrentSession, matchId);
        replayControlsPanel.Visibility = Visibility.Collapsed;
        movementDetailsButton.Visibility = Visibility.Collapsed;
        _spectator.PropertyChanged += OnSpectatorChanged;
        _spectator.QueryFailed += OnSpectatorQueryFailed;
        _spectator.QueryRejected += OnSpectatorQueryRejected;
        _spectator.RecoveryFailed += OnSpectatorRecoveryFailed;
        Loaded += OnSpectatorLoaded;
        Unloaded += OnPageUnloaded;
    }

    private MatchReplayViewModel Replay
    {
        get
        {
            return _replay ?? throw new InvalidOperationException(
                "Replay information is unavailable in spectator mode.");
        }
    }

    private async void OnReplayLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            ProfileStatus status = await Replay.PlayerPictures.LoadPlayerPictures(
                ClientRuntime.ProfileService, ClientRuntime.CurrentSession);
            if (!IsLoaded || status == ProfileStatus.InvalidSession)
            {
                return;
            }
            ShowFrame();
            if (status != ProfileStatus.Success)
            {
                _dialogService.ShowWarning(this,
                    "Game_PlayerPicturesUnavailableTitle", "Game_PlayerPicturesUnavailableMessage");
            }
        }
        catch (Exception exception) when (RemoteCall.IsDeclaredFault(exception)
            || exception is IOException or NotSupportedException or FormatException)
        {
            if (IsLoaded)
            {
                ClientRuntime.Errors.RecordFailure(exception, nameof(OnReplayLoaded),
                    LogLevel.Warning);
                _dialogService.ShowWarning(this, "Game_PlayerPicturesUnavailableTitle",
                    "Game_PlayerPicturesUnavailableMessage");
            }
            else
            {
                ClientRuntime.Errors.RecordFailure(
                    exception, nameof(OnReplayLoaded), LogLevel.Error);
            }
        }
    }

    private async void OnSpectatorLoaded(object sender, RoutedEventArgs e)
    {
        if (_spectator == null)
        {
            return;
        }
        try
        {
            MatchStatus status = await _spectator.StartObservingMatch();
            if (!_spectator.IsCurrentSession() || status == MatchStatus.InvalidSession)
            {
                return;
            }
            if (status != MatchStatus.Success)
            {
                string key = status == MatchStatus.ServiceUnavailable
                    ? "Spectator_LoadConnectionMessage"
                    : RemoteMatchMessages.GetMessageResourceKey(status, false);
                _dialogService.ShowError(this, "Spectator_FailureTitle", key);
                NavigationService?.Navigate(new AvailableMatchesPage());
                return;
            }
            ShowSpectator();
        }
        catch (OperationCanceledException) when (!_spectator.IsCurrentSession())
        {
            _spectator.StopObservingMatch();
        }
        catch (FaultException<ReversiGameSystem.ServerProxy.ServiceFault> exception)
        {
            ReportSpectatorFailure(exception, nameof(MatchObservationViewModel.StartObservingMatch),
                "Spectator_LoadServerMessage");
            _spectator.StopObservingMatch();
            NavigationService?.Navigate(new AvailableMatchesPage());
        }
    }

    private async void OnSpectatorChanged(object? sender, PropertyChangedEventArgs e)
    {
        ShowSpectator();
        if (_spectator == null || !_spectator.IsCurrentSession())
        {
            return;
        }
        if (e.PropertyName == nameof(MatchObservationViewModel.State))
        {
            await _spectator.RefreshMoveHistory();
        }
    }

    private void ShowSpectator()
    {
        if (_spectator?.IsReady != true || !_spectator.IsCurrentSession())
        {
            return;
        }
        LocalizationManager localization = LocalizationManager.Instance;
        MatchStateSnapshot state = _spectator.State;
        if (!_spectator.HasMoveHistoryFailure)
        {
            _spectatorQueryFailureShown = false;
        }
        modeTextBlock.Text = localization["MatchInformation_SpectatorMode"];
        blackPlayerTextBlock.Text = string.Format(
            localization["MatchInformation_BlackPlayerFormat"],
            _spectator.GetPlayerName(BlackSeatNumber));
        whitePlayerTextBlock.Text = string.Format(
            localization["MatchInformation_WhitePlayerFormat"],
            _spectator.GetPlayerName(WhiteSeatNumber));
        string stateKey = "MatchInformation_InProgressState";
        if (state.State == ConfirmedMatchState.Finished)
        {
            stateKey = "MatchInformation_FinishedState";
        }
        else if (state.State == ConfirmedMatchState.Inconclusive)
        {
            stateKey = "MatchHistory_InconclusiveState";
        }

        stateTextBlock.Text = string.Format(localization["MatchInformation_StateFormat"],
            localization[stateKey]);
        turnTimeTextBlock.Text = string.Format(localization["MatchInformation_TurnTimeFormat"],
            _spectator.Information.TurnDurationSeconds);
        scoreTextBlock.Text = string.Format(localization["MatchInformation_ScoreFormat"],
            state.BlackPieceCount, state.WhitePieceCount);
        string resultText;
        if (state.State == ConfirmedMatchState.Inconclusive)
        {
            resultText = localization["MatchHistory_InconclusiveResult"];
        }
        else if (state.Conclusion == null)
        {
            resultText = localization["MatchInformation_NoFinalResult"];
        }
        else if (state.Conclusion.WinnerSeatNumber.HasValue)
        {
            resultText = string.Format(localization["MatchInformation_WinnerFormat"],
                _spectator.GetPlayerName(state.Conclusion.WinnerSeatNumber.Value));
        }
        else
        {
            resultText = localization["MatchInformation_DrawResult"];
        }
        resultTextBlock.Text = FormatSpectatorConclusion(resultText, state.Conclusion);
        boardCaptionTextBlock.Text = localization["MatchInformation_CurrentBoardTitle"];
        framePositionTextBlock.Text = _spectator.ConnectionMessage;
        movesListBox.ItemsSource = _spectator.ReadMoveDescriptions();
        ShowSpectatorBoard(_spectator);
    }

    private void ShowSpectatorBoard(MatchObservationViewModel spectator)
    {
        matchBoardControl.SystemPlayerColor = DiscColor.Empty;
        foreach (MatchParticipant participant in spectator.Information.Participants)
        {
            if (participant.IsSystem)
            {
                matchBoardControl.SystemPlayerColor = participant.SeatNumber == BlackSeatNumber
                    ? DiscColor.Black : DiscColor.White;
            }
        }
        matchBoardControl.ShowBoard(spectator.ReadBoard(), DiscColor.Empty);
    }

    private void ShowLocalizedInformation()
    {
        LocalizationManager localization = LocalizationManager.Instance;
        modeTextBlock.Text = localization["MatchInformation_ReplayMode"];
        blackPlayerTextBlock.Text = string.Format(
            localization["MatchInformation_BlackPlayerFormat"],
            Replay.GetPlayerName(BlackSeatNumber));
        whitePlayerTextBlock.Text = string.Format(
            localization["MatchInformation_WhitePlayerFormat"],
            Replay.GetPlayerName(WhiteSeatNumber));
        stateTextBlock.Text = string.Format(localization["MatchInformation_StateFormat"],
            localization[Replay.IsFinished ? "MatchInformation_FinishedState"
                : "MatchInformation_InProgressState"]);
        turnTimeTextBlock.Text = string.Format(localization["MatchInformation_TurnTimeFormat"],
            Replay.TurnDurationSeconds);
        resultTextBlock.Text = Replay.FinalResult;
        endReasonTextBlock.Text = Replay.EndReasonText;
        endReasonTextBlock.Visibility = string.IsNullOrEmpty(Replay.EndReasonText)
            ? Visibility.Collapsed : Visibility.Visible;
        boardCaptionTextBlock.Text = localization["MatchInformation_ReplayBoardTitle"];
        movesListBox.ItemsSource = Replay.ReadMoveDescriptions();
        UpdatePlayButton();
    }

    private void ShowFrame()
    {
        ReversiBoard board = Replay.ReadBoard();
        matchBoardControl.SystemPlayerColor = Replay.PlayerPictures.SystemPlayerColor;
        matchBoardControl.BlackPlayerPicture = Replay.PlayerPictures.BlackPlayerPicture;
        matchBoardControl.WhitePlayerPicture = Replay.PlayerPictures.WhitePlayerPicture;
        matchBoardControl.ShowBoard(board);
        LocalizationManager localization = LocalizationManager.Instance;
        scoreTextBlock.Text = string.Format(localization["MatchInformation_ScoreFormat"],
            board.Count(DiscColor.Black), board.Count(DiscColor.White));
        framePositionTextBlock.Text = string.Format(localization["MatchInformation_FrameFormat"],
            Replay.FrameIndex, Replay.MoveCount);
        movesListBox.SelectedIndex = Replay.FrameIndex - 1;
        if (movesListBox.SelectedItem != null)
        {
            movesListBox.ScrollIntoView(movesListBox.SelectedItem);
        }
    }

    private void OnPreviousClick(object sender, RoutedEventArgs e)
    {
        Replay.PreviousFrame();
        _replayTimer.Stop();
        ShowFrame();
        UpdatePlayButton();
    }

    private void OnNextClick(object sender, RoutedEventArgs e)
    {
        StopReplay();
        Replay.NextFrame();
        ShowFrame();
    }

    private void OnPlayPauseClick(object sender, RoutedEventArgs e)
    {
        Replay.TogglePlayback();
        ShowFrame();
        if (Replay.IsPlaying)
        {
            _replayTimer.Start();
        }
        else
        {
            _replayTimer.Stop();
        }
        UpdatePlayButton();
    }

    private void OnReplayTimerTick(object? sender, EventArgs e)
    {
        Replay.NextFrame();
        ShowFrame();
        if (!Replay.IsPlaying)
        {
            StopReplay();
        }
    }

    private void StopReplay()
    {
        _replayTimer.Stop();
        _replay?.PausePlayback();
        UpdatePlayButton();
    }

    private void UpdatePlayButton()
    {
        playPauseButton.Content = LocalizationManager.Instance[_replay?.IsPlaying == true
            ? "MatchInformation_PauseButton" : "MatchInformation_PlayButton"];
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        StopReplay();
        if (_replay != null)
        {
            NavigationService?.Navigate(new MatchHistoryPage());
        }
        else
        {
            NavigationService?.Navigate(new AvailableMatchesPage());
        }
    }

    private void OnViewMovementHistoryClick(object sender, RoutedEventArgs e)
    {
        MovementHistoryDialogWindow dialog = new MovementHistoryDialogWindow(
            LocalizationManager.Instance, Replay.ReadMovementDetails());
        Window? owner = Window.GetWindow(this);
        if (owner != null)
        {
            dialog.Owner = owner;
        }
        dialog.ShowDialog();
    }

    private async void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        string previousCulture = LocalizationManager.Instance.CultureName;
        await LanguageChangeService.ConfirmSelection((ComboBox)sender);
        if (LocalizationManager.Instance.CultureName != previousCulture)
        {
            if (_spectator != null)
            {
                ShowSpectator();
            }
            else
            {
                ShowLocalizedInformation();
                ShowFrame();
            }
        }
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        _replayTimer.Stop();
        _replay?.PlayerPictures.StopLoadingPlayerPictures();
        if (_spectator != null)
        {
            _spectator.PropertyChanged -= OnSpectatorChanged;
            _spectator.QueryFailed -= OnSpectatorQueryFailed;
            _spectator.QueryRejected -= OnSpectatorQueryRejected;
            _spectator.RecoveryFailed -= OnSpectatorRecoveryFailed;
            _spectator.StopObservingMatch();
        }
    }
}
