using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Game;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Profiles;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Features.Matches;

internal sealed class MatchJoiningViewModel : INotifyPropertyChanged
{
    private const int PlayerPictureSize = 96;
    private readonly MatchCatalogClient _catalog;
    private readonly MatchLobbyClient _lobby;
    private readonly ClientSession _session;
    private readonly string? _sessionToken;
    private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
    private readonly CancellationToken _cancellationToken;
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
        Matches = _catalog.ReadAvailableMatches().Select(match => new JoinableMatchItem(match))
            .ToArray();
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
                Matches = _catalog.ReadAvailableMatches()
                    .Select(match => new JoinableMatchItem(match)).ToArray();
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Matches)));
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

    internal async Task LoadCreatorPictures(PlayerProfileClient profiles, ClientErrorHandler errors)
    {
        JoinableMatchItem[] rows = Matches;
        foreach (JoinableMatchItem row in rows.Where(item => item.Match.CreatorAccountId.HasValue))
        {
            if (!CanApplyCreatorPicture(rows))
            {
                return;
            }
            try
            {
                long accountId = row.Match.CreatorAccountId!.Value;
                ProfileStatus status = await profiles.LoadProfileImage(accountId);
                if (!CanApplyCreatorPicture(rows)
                    || status is ProfileStatus.InvalidSession or ProfileStatus.ServiceUnavailable)
                {
                    return;
                }
                if (status == ProfileStatus.Success)
                {
                    row.Picture = PlayerImageService.CreatePreview(
                        profiles.ReadProfileImage(accountId), PlayerPictureSize);
                }
            }
            catch (Exception exception) when (IsRecoverablePictureFailure(exception))
            {
                errors.RecordFailure(exception, nameof(LoadCreatorPictures), LogLevel.Warning);
            }
        }
    }

    private static bool IsRecoverablePictureFailure(Exception exception)
    {
        return RemoteCall.IsDeclaredFault(exception)
            || exception is IOException or NotSupportedException or FormatException;
    }

    private bool CanApplyCreatorPicture(JoinableMatchItem[] rows)
    {
        return IsCurrentSession() && !_session.IsGuest && ReferenceEquals(rows, Matches);
    }

    internal void RefreshLanguage()
    {
        foreach (JoinableMatchItem row in Matches)
        {
            row.RefreshLanguage();
        }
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
        Matches = Array.Empty<JoinableMatchItem>();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Matches)));
    }
}

internal sealed class JoinableMatchItem : INotifyPropertyChanged
{
    private BitmapSource? _picture;

    internal JoinableMatchItem(AvailableMatch match)
    {
        Match = match;
    }

    public AvailableMatch Match { get; }
    public string TurnDurationText
    {
        get
        {
            return string.Format(
                CultureInfo.GetCultureInfo(LocalizationManager.Instance.CultureName),
                LocalizationManager.Instance["AvailableMatches_TurnTimeFormat"],
                Match.TurnDurationSeconds);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public BitmapSource? Picture
    {
        get
        {
            return _picture;
        }
        internal set
        {
            _picture = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Picture)));
        }
    }

    internal void RefreshLanguage()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TurnDurationText)));
    }
}
