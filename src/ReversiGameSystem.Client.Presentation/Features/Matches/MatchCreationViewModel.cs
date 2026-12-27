using System;
using System.Globalization;
using System.Threading.Tasks;
using ReversiGameSystem.Game;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Features.Matches;

internal sealed class MatchCreationViewModel
{
    private readonly MatchLobbyClient _lobbyClient;
    private readonly ClientSession _session;
    private readonly string? _sessionToken;
    private LobbySnapshot? _createdLobby;
    private bool _active = true;

    internal MatchCreationViewModel(MatchLobbyClient lobbyClient, ClientSession session)
    {
        _lobbyClient = lobbyClient ?? throw new ArgumentNullException(nameof(lobbyClient));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _sessionToken = session.SessionToken;
    }

    internal bool IsBusy { get; private set; }

    internal bool IsCurrentSession
    {
        get
        {
            return _active && !string.IsNullOrEmpty(_sessionToken)
                && _session.SessionToken == _sessionToken;
        }
    }

    internal Task<MatchStatus> CreateMatch(string turnDuration)
    {
        return PrepareLobby(turnDuration, null);
    }

    internal Task<MatchStatus> InviteToMatch(long friendAccountId, string turnDuration)
    {
        return PrepareLobby(turnDuration, friendAccountId);
    }

    internal LobbySnapshot ReadCreatedLobby()
    {
        return _createdLobby
            ?? throw new InvalidOperationException("No lobby has been confirmed for this view.");
    }

    internal void StopPreparingLobby()
    {
        _active = false;
        _createdLobby = null;
    }

    private MatchStatus ValidateLobbyAccess(long? friendAccountId)
    {
        if (!IsCurrentSession)
        {
            return MatchStatus.InvalidSession;
        }
        if (friendAccountId.HasValue && (_session.IsGuest || friendAccountId.Value <= 0))
        {
            return MatchStatus.Unauthorized;
        }
        return MatchStatus.Success;
    }

    private async Task<MatchStatus> PrepareLobby(string turnDuration, long? friendAccountId)
    {
        MatchStatus access = ValidateLobbyAccess(friendAccountId);
        if (access != MatchStatus.Success)
        {
            return access;
        }
        if (IsBusy)
        {
            return MatchStatus.SubmissionInProgress;
        }
        if (!int.TryParse(turnDuration, NumberStyles.None, CultureInfo.InvariantCulture,
            out int seconds) || !TurnTimePolicy.IsValid(seconds))
        {
            return MatchStatus.InvalidTurnDuration;
        }
        IsBusy = true;
        try
        {
            MatchStatus status;
            if (friendAccountId.HasValue)
            {
                status = await _lobbyClient.InviteToMatch(friendAccountId.Value, seconds);
            }
            else
            {
                status = await _lobbyClient.CreateMatch(seconds);
            }
            if (!_active || _session.SessionToken != _sessionToken)
            {
                return MatchStatus.InvalidSession;
            }
            if (status == MatchStatus.Success)
            {
                _createdLobby = _lobbyClient.ReadCurrentLobby();
            }
            return status;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
