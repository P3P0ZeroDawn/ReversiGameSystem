using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Verification;

namespace ReversiGameSystem.Views;

public partial class WaitingForOpponentPage
{
    private const int InvitationCheckSeconds = 12;
    private const int InvitationCheckIntervalSeconds = 2;
    private CancellationTokenSource? _invitationTracking;
    private string? _invitationStatusKey;
    private bool _invitationCheckFinished;

    private async Task TrackInvitationEmail()
    {
        string? correlationId = _lobbyClient.InvitationEmailCorrelationId;
        if (correlationId == null || _invitationCheckFinished || !CanShowLobbyFeedback)
        {
            return;
        }
        using CancellationTokenSource cancellation = new CancellationTokenSource(
            TimeSpan.FromSeconds(InvitationCheckSeconds));
        _invitationTracking = cancellation;
        _invitationStatusKey = "InviteMatch_CheckingEmailMessage";
        RenderInvitationStatus();
        lobbyProgressIndicator.Content = LocalizationManager.Instance["Common_Checking"];
        lobbyProgressIndicator.Tag = true;
        try
        {
            await ReadInvitationEmail(correlationId, cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            ShowInvitationNotice("InviteMatch_EmailUnknownMessage");
        }
        catch (Exception exception) when (RemoteCall.IsConnectionFailure(exception)
            || RemoteCall.IsDeclaredFault(exception))
        {
            ClientRuntime.Errors.RecordFailure(exception, nameof(TrackInvitationEmail),
                LogLevel.Warning);
            string key = RemoteCall.IsConnectionFailure(exception)
                ? "InviteMatch_EmailConnectionMessage" : "InviteMatch_EmailServerMessage";
            ShowInvitationNotice(key);
        }
        finally
        {
            _invitationTracking = null;
            _invitationCheckFinished = true;
            if (!_viewModel.IsBusy)
            {
                lobbyProgressIndicator.Tag = false;
            }
        }
    }

    private async Task ReadInvitationEmail(string correlationId, CancellationToken cancellation)
    {
        while (CanShowLobbyFeedback)
        {
            EmailDeliveryStatus status = await _accounts.GetEmailDeliveryStatus(
                correlationId, cancellation);
            cancellation.ThrowIfCancellationRequested();
            if (!CanShowLobbyFeedback)
            {
                return;
            }
            if (status == EmailDeliveryStatus.Failed)
            {
                ShowInvitationNotice("InviteMatch_DeliveryFailedMessage");
                return;
            }
            if (status == EmailDeliveryStatus.Unknown)
            {
                ShowInvitationNotice("InviteMatch_EmailUnknownMessage");
                return;
            }
            _invitationStatusKey = status == EmailDeliveryStatus.Sent
                ? "InviteMatch_EmailSentMessage" : "InviteMatch_EmailPendingMessage";
            RenderInvitationStatus();
            if (status == EmailDeliveryStatus.Sent)
            {
                return;
            }
            await Task.Delay(TimeSpan.FromSeconds(InvitationCheckIntervalSeconds), cancellation);
        }
    }

    private void ShowInvitationNotice(string messageKey)
    {
        if (!CanShowLobbyFeedback)
        {
            return;
        }
        _invitationStatusKey = "InviteMatch_ReadyMessage";
        RenderInvitationStatus();
        if (!_viewModel.IsBusy)
        {
            lobbyProgressIndicator.Tag = false;
        }
        _dialogs.ShowWarning(this, "InviteMatch_EmailNoticeTitle", messageKey);
    }

    private void RenderInvitationStatus()
    {
        if (_invitationStatusKey != null)
        {
            lobbyDescriptionTextBlock.Text = LocalizationManager.Instance[_invitationStatusKey];
        }
    }
}
