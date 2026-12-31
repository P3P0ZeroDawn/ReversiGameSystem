using System;

namespace ReversiGameSystem.Server.Application.Common;

public static class FailureContext
{
    public const string MatchIdKey = "ReversiGameSystem.MatchId";
    public const string MatchDataFailureKey = "ReversiGameSystem.MatchDataFailure";
    public const string AffectedAccountIdKey = "ReversiGameSystem.AffectedAccountId";
    public const string ImageFailureReasonKey = "ReversiGameSystem.ImageFailureReason";
    public const string SmtpFailureStageKey = "ReversiGameSystem.SmtpFailureStage";

    public static void SetDiagnosticValueIfWritable(Exception error, string key, object value)
    {
        if (!error.Data.IsReadOnly && !error.Data.IsFixedSize)
        {
            error.Data[key] = value;
        }
    }
}
