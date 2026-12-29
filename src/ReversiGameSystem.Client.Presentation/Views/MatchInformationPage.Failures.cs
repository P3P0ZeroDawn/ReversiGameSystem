using System;
using System.ServiceModel;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Features.Matches;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Views;

public partial class MatchInformationPage
{
    private void ReportSpectatorFailure(Exception exception, string operation, string messageKey)
    {
        ClientRuntime.Errors.RecordFailure(exception, operation, LogLevel.Error);
        ShowSpectatorQueryNotice(messageKey);
    }

    private void OnSpectatorQueryFailed(Exception exception, string operation)
    {
        ReportSpectatorFailure(exception, operation, "Spectator_HistoryServerMessage");
    }

    private void OnSpectatorQueryRejected(MatchStatus status)
    {
        string key = status == MatchStatus.ServiceUnavailable
            ? "Spectator_HistoryConnectionMessage"
            : RemoteMatchMessages.GetMessageResourceKey(status);
        ShowSpectatorQueryNotice(key);
    }

    private void ShowSpectatorQueryNotice(string messageKey)
    {
        if (!IsLoaded || _spectator?.IsCurrentSession() != true || _spectator.IsFinished
            || _spectatorQueryFailureShown || _spectator.ConnectionMessage.Length > 0)
        {
            return;
        }
        _spectatorQueryFailureShown = true;
        _dialogService.ShowError(this, "Spectator_FailureTitle", messageKey);
    }

    private void OnSpectatorRecoveryFailed(Exception exception)
    {
        ClientRuntime.Errors.RecordFailure(exception,
            nameof(MatchObservationViewModel.StartObservingMatch),
            RemoteCall.IsConnectionFailure(exception) ? LogLevel.Warning : LogLevel.Error);
        if (!IsLoaded || _spectator?.IsCurrentSession() != true || _spectator.IsFinished)
        {
            return;
        }
        string key = GetSpectatorRecoveryMessage(exception);
        if (key.Length == 0)
        {
            return;
        }
        _dialogService.ShowError(this, "Spectator_FailureTitle", key);
        _spectator.StopObservingMatch();
        NavigationService?.Navigate(new AvailableMatchesPage());
    }

    private static string GetSpectatorRecoveryMessage(Exception exception)
    {
        if (exception is CommunicationException failure
            && MatchContractMapper.CanMapFailure(failure))
        {
            MatchStatus status = MatchContractMapper.MapFailure(failure);
            return status == MatchStatus.InvalidSession ? string.Empty
                : RemoteMatchMessages.GetMessageResourceKey(status);
        }
        return RemoteCall.IsConnectionFailure(exception)
            ? "Spectator_RecoveryConnectionMessage" : "Spectator_RecoveryServerMessage";
    }

    private static string FormatSpectatorConclusion(
        string result, RemoteMatchConclusion? conclusion)
    {
        if (conclusion == null)
        {
            return result;
        }
        string text = result + Environment.NewLine
            + MatchHistoryItem.FormatEndReason(conclusion.Reason);
        if (conclusion.IsPersistencePending)
        {
            text += Environment.NewLine + LocalizationManager.Instance[
                "Game_PersistencePendingMessage"];
        }
        return text;
    }
}
