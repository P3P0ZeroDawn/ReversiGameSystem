using System.ComponentModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Localization;

namespace ReversiGameSystem.Features.Friendships;

internal sealed class FriendItem : INotifyPropertyChanged
{
    private readonly bool _isPresenceKnown;
    private BitmapSource? _picture;

    internal FriendItem(FriendSummary friend, bool isPresenceKnown)
    {
        _isPresenceKnown = isPresenceKnown;
        AccountId = friend.AccountId;
        Username = friend.Username;
        IsOnline = friend.IsOnline;
        HasProfileImage = friend.HasProfileImage;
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

    public long AccountId { get; }
    public string Username { get; }
    public bool IsOnline { get; }
    public bool HasProfileImage { get; }
    public string PresenceText
    {
        get
        {
            if (!_isPresenceKnown)
            {
                return LocalizationManager.Instance["Friends_PresenceUnknown"];
            }
            return LocalizationManager.Instance[
                IsOnline ? "Friends_Online" : "Friends_Offline"];
        }
    }

    public Brush PresenceBrush
    {
        get
        {
            return _isPresenceKnown && IsOnline ? Brushes.ForestGreen : Brushes.Gray;
        }
    }
}
