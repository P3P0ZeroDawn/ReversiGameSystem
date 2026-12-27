using System;
using System.ComponentModel;
using System.Windows.Media.Imaging;
using ReversiGameSystem.Friendships;

namespace ReversiGameSystem.Features.Friendships;

internal sealed class PlayerSearchItem : INotifyPropertyChanged
{
    private BitmapSource? _picture;

    internal PlayerSearchItem(PlayerAccount account)
    {
        Account = account ?? throw new ArgumentNullException(nameof(account));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public PlayerAccount Account { get; }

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
}
