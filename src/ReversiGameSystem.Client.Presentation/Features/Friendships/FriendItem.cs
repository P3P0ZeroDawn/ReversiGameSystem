using System.Windows.Media;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Localization;

namespace ReversiGameSystem.Features.Friendships;

internal sealed class FriendItem
{
    private readonly bool _isPresenceKnown;

    internal FriendItem(FriendSummary friend, bool isPresenceKnown)
    {
        _isPresenceKnown = isPresenceKnown;
        AccountId = friend.AccountId;
        Username = friend.Username;
        IsOnline = friend.IsOnline;
        HasProfileImage = friend.HasProfileImage;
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
