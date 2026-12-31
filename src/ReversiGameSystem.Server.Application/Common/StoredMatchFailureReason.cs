namespace ReversiGameSystem.Server.Application.Common;

public enum StoredMatchFailureReason
{
    InvalidParticipants,
    InvalidDates,
    NonConsecutiveMoveNumber,
    InvalidTurn,
    IllegalMove,
    InvalidMoveSource,
    InvalidConclusion,
    InvalidResults,
    InvalidPieceCounts,
    InvalidInactivity,
    InvalidStatisticsEligibility
}
