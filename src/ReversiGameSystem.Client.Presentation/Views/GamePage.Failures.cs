using System;
using System.ServiceModel;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Features.Gameplay;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Views;

public partial class GamePage
{
    private async Task<bool> LoadInitialMatch()
    {
        try
        {
            await _viewModel.ActivateMatch();
            if (!IsLoaded)
            {
                return false;
            }
            if (_viewModel.IsReady)
            {
                return true;
            }
            if (_viewModel.LoadStatus == MatchStatus.InvalidSession)
            {
                return false;
            }
            string key = _viewModel.LoadStatus == MatchStatus.ServiceUnavailable
                ? "Game_LoadConnectionMessage"
                : RemoteMatchMessages.GetMessageResourceKey(_viewModel.LoadStatus);
            _dialogs.ShowError(this, GameTitleKey, key);
        }
        catch (FaultException<Proxy.ServiceFault> exception)
        {
            ReportGameplayFailure(exception, nameof(GameViewModel.ActivateMatch),
                "Game_LoadServerMessage");
        }
        if (IsLoaded)
        {
            NavigateToMenu();
        }
        return false;
    }

    private void ReportGameplayFailure(Exception exception, string operation, string messageKey)
    {
        ClientRuntime.Errors.RecordFailure(exception, operation, LogLevel.Error);
        if (CanShowGameplayFeedback)
        {
            _dialogs.ShowError(this, GameTitleKey, messageKey);
        }
    }

    private async Task RefreshUncertainMatch()
    {
        if (!CanShowGameplayFeedback)
        {
            return;
        }
        try
        {
            MatchStatus status = await _viewModel.RefreshAfterUncertainOperation();
            await ApplyPlacementResult(status);
        }
        catch (FaultException<Proxy.ServiceFault> exception)
        {
            ClientRuntime.Errors.RecordFailure(exception,
                nameof(GameViewModel.RefreshAfterUncertainOperation), LogLevel.Error);
        }
    }
}
