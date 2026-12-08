using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ReversiGameSystem.Game;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Features.Matches;

internal sealed class MatchJoiningViewModel : INotifyPropertyChanged
{
    private readonly MatchCatalogClient _catalog;
    private readonly MatchLobbyClient _lobby;
    private readonly ClientSession _session;
    private readonly string? _sessionToken;
    private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
    private readonly CancellationToken _cancellationToken;
    private AvailableMatch[] _availableMatches = Array.Empty<AvailableMatch>();
    private LobbySnapshot? _joinedLobby;
    private bool _closed;

    internal MatchJoiningViewModel(
        MatchCatalogClient catalog,
        MatchLobbyClient lobby,
        ClientSession session)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _lobby = lobby ?? throw new ArgumentNullException(nameof(lobby));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _sessionToken = session.SessionToken;
        _cancellationToken = _lifetime.Token;
        _session.SessionChanged += StopJoiningMatches;
        _availableMatches = _catalog.ReadAvailableMatches();
        RefreshLanguage();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public JoinableMatchItem[] Matches { get; private set; } = Array.Empty<JoinableMatchItem>();
    public bool IsBusy { get; private set; }

    internal bool IsCurrentSession()
    {
        return !_closed && !string.IsNullOrEmpty(_sessionToken)
            && _session.SessionToken == _sessionToken;
    }

    internal async Task<MatchStatus> LoadAvailableMatches()
    {
        if (!IsCurrentSession())
        {
            return MatchStatus.InvalidSession;
        }
        if (IsBusy)
        {
            return MatchStatus.SubmissionInProgress;
        }
        IsBusy = true;
        try
        {
            MatchStatus status = await _catalog.LoadAvailableMatches(_cancellationToken);
            if (!IsCurrentSession())
            {
                return MatchStatus.InvalidSession;
            }
            if (status == MatchStatus.Success)
            {
                _availableMatches = _catalog.ReadAvailableMatches();
                RefreshLanguage();
            }
            return status;
        }
        catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
        {
            return MatchStatus.InvalidSession;
        }
        finally
        {
            IsBusy = false;
        }
    }

    internal async Task<MatchStatus> JoinMatch(string enteredCode)
    {
        if (!IsCurrentSession())
        {
            return MatchStatus.InvalidSession;
        }
        if (IsBusy)
        {
            return MatchStatus.SubmissionInProgress;
        }
        string code = MatchCodePolicy.Normalize(enteredCode);
        if (!MatchCodePolicy.IsValid(code))
        {
            return MatchStatus.InvalidMatchCode;
        }
        IsBusy = true;
        try
        {
            MatchStatus status = await _lobby.JoinMatch(code, _cancellationToken);
            if (!IsCurrentSession())
            {
                return MatchStatus.InvalidSession;
            }
            if (status == MatchStatus.Success)
            {
                _joinedLobby = _lobby.ReadCurrentLobby();
            }
            return status;
        }
        catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
        {
            return MatchStatus.InvalidSession;
        }
        finally
        {
            IsBusy = false;
        }
    }

    internal LobbySnapshot ReadJoinedLobby()
    {
        return _joinedLobby ?? throw new InvalidOperationException(
            "No joined lobby has been confirmed for this view.");
    }

    internal void RefreshLanguage()
    {
        Matches = _availableMatches.Select(match => new JoinableMatchItem(match)).ToArray();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Matches)));
    }

    internal void StopJoiningMatches()
    {
        if (_closed)
        {
            return;
        }
        _closed = true;
        _session.SessionChanged -= StopJoiningMatches;
        _lifetime.Cancel();
        _lifetime.Dispose();
        _joinedLobby = null;
        _availableMatches = Array.Empty<AvailableMatch>();
        RefreshLanguage();
    }
}

internal sealed class JoinableMatchItem
{
    internal JoinableMatchItem(AvailableMatch match)
    {
        Match = match;
        TurnDurationText = string.Format(
            CultureInfo.GetCultureInfo(LocalizationManager.Instance.CultureName),
            LocalizationManager.Instance["AvailableMatches_TurnTimeFormat"],
            match.TurnDurationSeconds);
    }

    public AvailableMatch Match { get; }
    public string TurnDurationText { get; }
}
