using System;
using System.Globalization;
using System.Linq;
using System.Windows.Media;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;

namespace ReversiGameSystem.Features.Matches;

internal sealed class MatchHistoryItem
{
    private const int BlackSeatNumber = 1;

    internal MatchHistoryItem(MatchRecord match)
    {
        LocalizationManager localization = LocalizationManager.Instance;
        CultureInfo culture = CultureInfo.GetCultureInfo(localization.CultureName);
        MatchId = match.MatchId;
        bool finished = match.State == ConfirmedMatchState.Finished;
        bool inconclusive = match.State == ConfirmedMatchState.Inconclusive;
        (string Key, string Symbol, Brush Background) appearance = SelectResultAppearance(match);
        ResultSymbol = appearance.Symbol;
        ResultBackground = appearance.Background;
        ResultForeground = ResultBackground;
        ResultText = localization[appearance.Key];
        OpponentText = string.Format(localization["MatchHistory_OpponentFormat"],
            ReadOpponentName(match));
        DateText = string.Format(localization["MatchHistory_DateFormat"],
            LocalDateTimeFormatter.Format(match.RecordedAtUtc, culture));
        string stateKey = "MatchHistory_InProgressState";
        if (finished)
        {
            stateKey = "MatchHistory_FinishedState";
        }
        else if (inconclusive)
        {
            stateKey = "MatchHistory_InconclusiveState";
        }

        StateText = string.Format(localization["MatchHistory_StateFormat"],
            localization[stateKey]);
        bool black = match.AssignedSeatNumber == BlackSeatNumber;
        ScoreText = string.Format(localization[(finished || inconclusive)
            ? "MatchHistory_FinalScoreFormat"
            : "MatchHistory_CurrentScoreFormat"],
            black ? match.BlackPieceCount : match.WhitePieceCount,
            black ? match.WhitePieceCount : match.BlackPieceCount);
        EndReasonText = string.Empty;
        if (match.Conclusion != null)
        {
            EndReasonText = FormatEndReason(match.Conclusion.Reason);
        }
    }

    public long MatchId { get; }
    public string ResultText { get; }
    public string ResultSymbol { get; }
    public Brush ResultBackground { get; }
    public Brush ResultForeground { get; }
    public string OpponentText { get; }
    public string DateText { get; }
    public string StateText { get; }
    public string ScoreText { get; }
    public string EndReasonText { get; }

    internal static string FormatEndReason(RemoteMatchEndReason reason)
    {
        string reasonKey = reason switch
        {
            RemoteMatchEndReason.Abandonment => "MatchHistory_AbandonmentReason",
            RemoteMatchEndReason.Inactivity => "MatchHistory_InactivityReason",
            RemoteMatchEndReason.NoLegalMoves => "MatchHistory_BoardCompletedReason",
            RemoteMatchEndReason.ConnectionLost => "MatchHistory_ConnectionLostReason",
            _ => throw new ArgumentOutOfRangeException(nameof(reason))
        };
        LocalizationManager localization = LocalizationManager.Instance;
        return string.Format(localization["MatchHistory_EndReasonFormat"], localization[reasonKey]);
    }

    private static (string Key, string Symbol, Brush Background) SelectResultAppearance(
        MatchRecord match)
    {
        bool finished = match.State == ConfirmedMatchState.Finished;
        bool inconclusive = match.State == ConfirmedMatchState.Inconclusive;
        int? winner = match.Conclusion?.WinnerSeatNumber;
        string resultKey = "MatchHistory_InProgressResult";
        string symbol = "…";
        Brush background = Brushes.SteelBlue;
        if (inconclusive)
        {
            resultKey = "MatchHistory_InconclusiveResult";
            symbol = "—";
            background = Brushes.SlateGray;
        }
        else if (finished)
        {
            resultKey = "MatchHistory_DrawResult";
            symbol = "=";
            background = Brushes.SlateGray;
            if (winner.HasValue)
            {
                bool victory = winner == match.AssignedSeatNumber;
                resultKey = victory ? "MatchHistory_VictoryResult" : "MatchHistory_DefeatResult";
                symbol = victory ? "✓" : "×";
                background = victory ? Brushes.SeaGreen : Brushes.Firebrick;
            }
        }
        return (resultKey, symbol, background);
    }

    private static string ReadOpponentName(MatchRecord match)
    {
        LocalizationManager localization = LocalizationManager.Instance;
        MatchParticipant? opponent = match.Participants.FirstOrDefault(
            participant => participant.SeatNumber != match.AssignedSeatNumber);
        string opponentName = opponent?.DisplayName ?? string.Empty;
        if (opponent?.IsSystem == true)
        {
            opponentName = localization["Game_SystemPlayerName"];
        }
        if (opponent?.IsGuest == true)
        {
            opponentName = GuestNameFormatter.Format(opponent.DisplayName);
        }
        return opponentName;
    }
}
