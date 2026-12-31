using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Leaderboards;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Profiles;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Features.Leaderboards;

internal sealed class LeaderboardViewModel : INotifyPropertyChanged
{
    private const int PlayerPictureSize = 96;

    private readonly LeaderboardClient _client;
    private readonly ClientErrorHandler _errors;
    private int _generation;
    private bool _active;

    internal LeaderboardViewModel(LeaderboardClient client, ClientErrorHandler errors)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _errors = errors ?? throw new ArgumentNullException(nameof(errors));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public LeaderboardItem[] Rows { get; private set; } = Array.Empty<LeaderboardItem>();
    public bool IsBusy { get; private set; }
    public bool IsLoaded { get; private set; }
    public bool HasExcludedMatches { get; private set; }
    public bool CanViewProfiles { get; private set; }

    internal void EnableLeaderboardLoading(bool canViewProfiles = true)
    {
        _active = true;
        CanViewProfiles = canViewProfiles;
        Rows = Array.ConvertAll(_client.ReadLeaderboard(), entry => new LeaderboardItem(entry));
        HasExcludedMatches = _client.HasExcludedMatches;
        IsLoaded = false;
        NotifyChanged();
    }

    internal void StopLoadingLeaderboard()
    {
        _active = false;
        _generation++;
        IsBusy = false;
        NotifyChanged();
    }

    internal async Task<LeaderboardStatus> LoadLeaderboard(int maximumEntries)
    {
        if (!_active)
        {
            return LeaderboardStatus.Inactive;
        }
        if (IsBusy)
        {
            return LeaderboardStatus.Busy;
        }
        int generation = ++_generation;
        IsBusy = true;
        NotifyChanged();
        try
        {
            LeaderboardStatus status = await _client.LoadLeaderboard(maximumEntries);
            if (!_active || generation != _generation)
            {
                return LeaderboardStatus.Inactive;
            }
            if (status == LeaderboardStatus.Success)
            {
                Rows = Array.ConvertAll(_client.ReadLeaderboard(),
                    entry => new LeaderboardItem(entry));
                IsLoaded = true;
                HasExcludedMatches = _client.HasExcludedMatches;
                RefreshLanguage();
            }
            return status;
        }
        finally
        {
            if (generation == _generation)
            {
                IsBusy = false;
                NotifyChanged();
            }
        }
    }

    internal async Task LoadPlayerPictures(PlayerProfileClient profiles, ClientSession session)
    {
        if (session.IsGuest || session.SessionToken == null)
        {
            return;
        }
        int generation = _generation;
        string sessionToken = session.SessionToken;
        LeaderboardItem[] rows = Rows;
        foreach (LeaderboardItem row in rows.Where(
            player => player.Entry.Account.HasProfileImage && player.Picture == null))
        {
            if (!IsPictureSessionCurrent(session, sessionToken, generation))
            {
                return;
            }
            try
            {
                ProfileStatus status = await profiles.LoadProfileImage(row.Entry.Account.AccountId);
                if (!IsPictureSessionCurrent(session, sessionToken, generation))
                {
                    return;
                }
                if (status is ProfileStatus.InvalidSession or ProfileStatus.ServiceUnavailable)
                {
                    return;
                }
                if (status == ProfileStatus.Success)
                {
                    PlayerImageContent image =
                        profiles.ReadProfileImage(row.Entry.Account.AccountId);
                    row.Picture = PlayerImageService.CreatePreview(image, PlayerPictureSize);
                }
            }
            catch (Exception exception) when (IsRecoverablePictureFailure(exception))
            {
                _errors.RecordFailure(exception, nameof(LoadPlayerPictures), LogLevel.Warning);
            }
        }
    }

    private static bool IsRecoverablePictureFailure(Exception exception)
    {
        return RemoteCall.IsDeclaredFault(exception)
            || exception is IOException or NotSupportedException or FormatException;
    }

    private bool IsPictureSessionCurrent(ClientSession session, string sessionToken, int generation)
    {
        return _active && generation == _generation
            && string.Equals(session.SessionToken, sessionToken, StringComparison.Ordinal);
    }

    internal void RefreshLanguage()
    {
        foreach (LeaderboardItem row in Rows)
        {
            row.RefreshLanguage();
        }
        NotifyChanged();
    }

    private void NotifyChanged()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}

internal sealed class LeaderboardItem : INotifyPropertyChanged
{
    private BitmapSource? _picture;

    internal LeaderboardItem(LeaderboardEntry entry)
    {
        Entry = entry ?? throw new ArgumentNullException(nameof(entry));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    internal LeaderboardEntry Entry { get; }

    public string Position
    {
        get
        {
            CultureInfo culture = CultureInfo.GetCultureInfo(
                LocalizationManager.Instance.CultureName);
            return "#" + Entry.Position.ToString("N0", culture);
        }
    }

    public string Username
    {
        get
        {
            return Entry.Account.Username;
        }
    }

    public string WinsText
    {
        get
        {
            CultureInfo culture = CultureInfo.GetCultureInfo(
                LocalizationManager.Instance.CultureName);
            return string.Format(culture,
                LocalizationManager.Instance["MainMenu_TopWinnersWinsFormat"], Entry.Wins);
        }
    }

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
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}
