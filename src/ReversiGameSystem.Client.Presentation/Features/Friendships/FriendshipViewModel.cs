using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Friendships;
using ReversiGameSystem.Infrastructure;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Profiles;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Features.Friendships;

internal sealed class FriendshipViewModel : INotifyPropertyChanged
{
    private const int PlayerPictureSize = 96;

    private readonly Dictionary<long, BitmapSource?> _friendPictures
        = new Dictionary<long, BitmapSource?>();

    private static readonly TimeSpan SearchTypingDelay = TimeSpan.FromMilliseconds(300);

    private readonly IFriendshipClient _friendships;
    private readonly ClientSession _session;
    private readonly string _sessionToken;
    private readonly long? _accountId;
    private CancellationTokenSource? _playerSearchCancellation;
    private int _friendPictureGeneration;
    private bool _active;
    private bool _loadingRequests;
    private bool _reloadRequests;
    private bool _loadingFriends;
    private bool _reloadFriends;

    internal FriendshipViewModel(IFriendshipClient friendships, ClientSession session)
    {
        _friendships = friendships ?? throw new ArgumentNullException(nameof(friendships));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _sessionToken = session.SessionToken ?? string.Empty;
        _accountId = session.AccountId;
        IsActive = true;
        RefreshConfirmedFriends();
        RefreshConfirmedRequests();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public bool IsSearching { get; private set; }
    public PlayerSearchItem[] Players { get; private set; } = Array.Empty<PlayerSearchItem>();
    public FriendItem[] Friends { get; private set; } = Array.Empty<FriendItem>();
    public FriendRequestItem[] IncomingRequests { get; private set; }
        = Array.Empty<FriendRequestItem>();
    internal bool IsActive
    {
        get
        {
            return _active;
        }
        set
        {
            if (_active == value)
            {
                return;
            }
            _active = value;
            if (value)
            {
                _session.SessionChanged += OnSessionChanged;
            }
            else
            {
                _session.SessionChanged -= OnSessionChanged;
                ClearSessionData();
            }
        }
    }
    internal bool IsSubmitting { get; private set; }
    internal bool IsConnected
    {
        get
        {
            return IsCurrentSession() && _friendships.IsConnected;
        }
    }

    internal bool IsLoadingFriends
    {
        get
        {
            return _loadingFriends;
        }
    }

    internal bool IsLoadingRequests
    {
        get
        {
            return _loadingRequests;
        }
    }

    private void OnSessionChanged()
    {
        if (!IsCurrentSession())
        {
            ClearSessionData();
        }
    }

    private void ClearSessionData()
    {
        StopPlayerSearch();
        Players = Array.Empty<PlayerSearchItem>();
        Friends = Array.Empty<FriendItem>();
        _friendPictures.Clear();
        _friendPictureGeneration++;
        IncomingRequests = Array.Empty<FriendRequestItem>();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Players)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Friends)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IncomingRequests)));
    }

    internal bool IsCurrentSession()
    {
        return IsActive && !_session.IsGuest && _accountId.HasValue
            && !string.IsNullOrEmpty(_sessionToken) && _session.SessionToken == _sessionToken
            && _session.AccountId == _accountId;
    }

    internal async Task<FriendshipStatus> FindPlayers(string searchText)
    {
        if (!IsCurrentSession())
        {
            return FriendshipStatus.InvalidSession;
        }
        StopPlayerSearch();
        _playerSearchCancellation = new CancellationTokenSource();
        CancellationTokenSource searchCancellation = _playerSearchCancellation;
        CancellationToken cancellationToken = _playerSearchCancellation.Token;
        string submittedSearch = searchText.Trim();
        try
        {
            if (submittedSearch.Length == 0)
            {
                Players = Array.Empty<PlayerSearchItem>();
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Players)));
                return FriendshipStatus.Success;
            }
            await Task.Delay(SearchTypingDelay, cancellationToken);
            IsSearching = true;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSearching)));
            return await ReadMatchingPlayers(submittedSearch, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return IsCurrentSession()
                ? FriendshipStatus.SubmissionInProgress : FriendshipStatus.InvalidSession;
        }
        finally
        {
            if (ReferenceEquals(_playerSearchCancellation, searchCancellation))
            {
                IsSearching = false;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSearching)));
            }
        }
    }

    private async Task<FriendshipStatus> ReadMatchingPlayers(
        string searchText, CancellationToken cancellationToken)
    {
        FriendshipStatus status =
            await _friendships.FindPlayers(_sessionToken, searchText);
        if (!IsCurrentSession())
        {
            return FriendshipStatus.InvalidSession;
        }
        if (cancellationToken.IsCancellationRequested)
        {
            return FriendshipStatus.SubmissionInProgress;
        }
        if (status == FriendshipStatus.Success)
        {
            Players = _friendships.ReadPlayers().Select(player => new PlayerSearchItem(player))
                .ToArray();
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Players)));
        }
        return status;
    }

    private void StopPlayerSearch()
    {
        _playerSearchCancellation?.Cancel();
        _playerSearchCancellation?.Dispose();
        _playerSearchCancellation = null;
        IsSearching = false;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSearching)));
    }

    internal async Task<FriendshipStatus> LoadPendingRequests()
    {
        if (!IsCurrentSession())
        {
            return FriendshipStatus.InvalidSession;
        }
        if (_loadingRequests)
        {
            _reloadRequests = true;
            return FriendshipStatus.SubmissionInProgress;
        }
        _loadingRequests = true;
        FriendshipStatus status;
        try
        {
            do
            {
                _reloadRequests = false;
                status = await _friendships.LoadPendingRequests(_sessionToken);
                if (!IsCurrentSession())
                {
                    return FriendshipStatus.InvalidSession;
                }
                if (status == FriendshipStatus.Success)
                {
                    RefreshConfirmedRequests();
                }
            }
            while (_reloadRequests && status == FriendshipStatus.Success);
        }
        finally
        {
            _loadingRequests = false;
        }
        return status;
    }

    internal void RefreshConfirmedRequests()
    {
        if (!IsCurrentSession())
        {
            return;
        }
        IncomingRequests = _friendships.ReadPendingRequests()
            .Where(request => request.Recipient.AccountId == _accountId)
            .Select(request => new FriendRequestItem(request)).ToArray();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IncomingRequests)));
    }

    internal async Task<FriendshipStatus> LoadFriends()
    {
        if (!IsCurrentSession())
        {
            return FriendshipStatus.InvalidSession;
        }
        if (_loadingFriends)
        {
            _reloadFriends = true;
            return FriendshipStatus.SubmissionInProgress;
        }
        _loadingFriends = true;
        FriendshipStatus status;
        try
        {
            do
            {
                _reloadFriends = false;
                status = await _friendships.LoadFriends(_sessionToken);
                if (!IsCurrentSession())
                {
                    return FriendshipStatus.InvalidSession;
                }
                if (status == FriendshipStatus.Success)
                {
                    _friendPictures.Clear();
                    _friendPictureGeneration++;
                    RefreshConfirmedFriends();
                }
            }
            while (_reloadFriends && status == FriendshipStatus.Success);
        }
        finally
        {
            _loadingFriends = false;
        }
        return status;
    }

    internal void RefreshConfirmedFriends()
    {
        if (!IsCurrentSession())
        {
            return;
        }
        Friends = _friendships.ReadFriends()
            .Select(friend => new FriendItem(friend, IsConnected)).ToArray();
        foreach (FriendItem friend in Friends)
        {
            if (friend.HasProfileImage && _friendPictures.ContainsKey(friend.AccountId))
            {
                friend.Picture = _friendPictures[friend.AccountId];
            }
        }
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Friends)));
    }

    internal async Task LoadSearchPictures(PlayerProfileClient profiles, ClientErrorHandler errors)
    {
        PlayerSearchItem[] results = Players;
        foreach (PlayerSearchItem player in results.Where(item => item.Account.HasProfileImage))
        {
            if (!IsCurrentSession() || !ReferenceEquals(results, Players))
            {
                return;
            }
            try
            {
                ProfileStatus status = await profiles.LoadProfileImage(player.Account.AccountId);
                if (!CanApplySearchPicture(results, status))
                {
                    return;
                }
                if (status == ProfileStatus.Success)
                {
                    player.Picture = PlayerImageService.CreatePreview(
                        profiles.ReadProfileImage(player.Account.AccountId), PlayerPictureSize);
                }
            }
            catch (Exception exception) when (RemoteCall.IsDeclaredFault(exception)
                || exception is IOException or NotSupportedException or FormatException)
            {
                errors.RecordFailure(exception, nameof(LoadSearchPictures), LogLevel.Warning);
            }
        }
    }

    private bool CanApplySearchPicture(PlayerSearchItem[] results, ProfileStatus status)
    {
        return IsCurrentSession() && ReferenceEquals(results, Players)
            && status is not (ProfileStatus.InvalidSession or ProfileStatus.ServiceUnavailable);
    }

    internal async Task LoadRequestPictures(PlayerProfileClient profiles, ClientErrorHandler errors)
    {
        FriendRequestItem[] requests = IncomingRequests;
        foreach (FriendRequestItem item in requests)
        {
            if (!IsCurrentSession() || !ReferenceEquals(requests, IncomingRequests))
            {
                return;
            }
            try
            {
                long accountId = item.Request.Sender.AccountId;
                ProfileStatus status = await profiles.LoadProfileImage(accountId);
                if (!CanApplyRequestPicture(requests, status))
                {
                    return;
                }
                if (status == ProfileStatus.Success)
                {
                    item.Picture = PlayerImageService.CreatePreview(
                        profiles.ReadProfileImage(accountId), PlayerPictureSize);
                }
            }
            catch (Exception exception) when (RemoteCall.IsDeclaredFault(exception)
                || exception is IOException or NotSupportedException or FormatException)
            {
                errors.RecordFailure(exception, nameof(LoadRequestPictures), LogLevel.Warning);
            }
        }
    }

    private bool CanApplyRequestPicture(FriendRequestItem[] requests, ProfileStatus status)
    {
        return IsCurrentSession() && ReferenceEquals(requests, IncomingRequests)
            && status is not (ProfileStatus.InvalidSession or ProfileStatus.ServiceUnavailable);
    }

    internal async Task LoadFriendPictures(PlayerProfileClient profiles, ClientErrorHandler errors)
    {
        int generation = _friendPictureGeneration;
        long[] accountIds = Friends.Where(friend => friend.HasProfileImage
            && !_friendPictures.ContainsKey(friend.AccountId))
            .Select(friend => friend.AccountId).ToArray();
        foreach (long accountId in accountIds)
        {
            if (!IsCurrentSession())
            {
                return;
            }
            try
            {
                ProfileStatus status = await profiles.LoadProfileImage(accountId);
                if (!CanApplyFriendPicture(generation, status))
                {
                    return;
                }
                if (status == ProfileStatus.Success)
                {
                    ApplyFriendPicture(accountId, profiles.ReadProfileImage(accountId));
                }
            }
            catch (Exception exception) when (RemoteCall.IsDeclaredFault(exception)
                || exception is IOException or NotSupportedException or FormatException)
            {
                errors.RecordFailure(exception, nameof(LoadFriendPictures), LogLevel.Warning);
            }
        }
    }

    private bool CanApplyFriendPicture(int generation, ProfileStatus status)
    {
        return IsCurrentSession() && generation == _friendPictureGeneration
            && status is not (ProfileStatus.InvalidSession or ProfileStatus.ServiceUnavailable);
    }

    private void ApplyFriendPicture(long accountId, PlayerImageContent image)
    {
        BitmapSource? picture = PlayerImageService.CreatePreview(image, PlayerPictureSize);
        _friendPictures[accountId] = picture;
        foreach (FriendItem friend in Friends.Where(
            item => item.AccountId == accountId && item.HasProfileImage))
        {
            friend.Picture = picture;
        }
    }

    internal async Task<FriendshipStatus> SendFriendRequest(long recipientAccountId)
    {
        if (!IsCurrentSession())
        {
            return FriendshipStatus.InvalidSession;
        }
        if (IsSubmitting)
        {
            return FriendshipStatus.SubmissionInProgress;
        }
        if (recipientAccountId <= 0)
        {
            return FriendshipStatus.InvalidAccountId;
        }
        if (recipientAccountId == _accountId)
        {
            return FriendshipStatus.CannotSendRequestToSelf;
        }
        IsSubmitting = true;
        FriendshipStatus status;
        try
        {
            status = await _friendships.SendFriendRequest(_sessionToken, recipientAccountId);
            if (!IsCurrentSession())
            {
                status = FriendshipStatus.InvalidSession;
            }
        }
        finally
        {
            IsSubmitting = false;
        }
        return status;
    }

    internal async Task<FriendshipStatus> RespondToFriendRequest(
        PendingFriendRequest request, bool accept)
    {
        if (!IsCurrentSession())
        {
            return FriendshipStatus.InvalidSession;
        }
        if (IsSubmitting)
        {
            return FriendshipStatus.SubmissionInProgress;
        }
        if (request.Recipient.AccountId != _accountId)
        {
            return FriendshipStatus.UnauthorizedRequest;
        }
        IsSubmitting = true;
        FriendshipStatus status;
        try
        {
            status = await _friendships.RespondToFriendRequest(
                _sessionToken, request.RequestId, accept);
            if (!IsCurrentSession())
            {
                status = FriendshipStatus.InvalidSession;
            }
        }
        finally
        {
            IsSubmitting = false;
        }
        return status;
    }

    internal async Task<FriendshipStatus> RemoveFriend(long friendAccountId)
    {
        if (!IsCurrentSession())
        {
            return FriendshipStatus.InvalidSession;
        }
        if (IsSubmitting)
        {
            return FriendshipStatus.SubmissionInProgress;
        }
        if (friendAccountId <= 0 || friendAccountId == _accountId)
        {
            return FriendshipStatus.InvalidAccountId;
        }
        IsSubmitting = true;
        FriendshipStatus status;
        try
        {
            status = await _friendships.RemoveFriend(_sessionToken, friendAccountId);
            if (!IsCurrentSession())
            {
                status = FriendshipStatus.InvalidSession;
            }
            else if (status == FriendshipStatus.Success)
            {
                RefreshConfirmedFriends();
            }
        }
        finally
        {
            IsSubmitting = false;
        }
        return status;
    }
}

internal sealed class FriendRequestItem : INotifyPropertyChanged
{
    private BitmapSource? _picture;

    internal FriendRequestItem(PendingFriendRequest request)
    {
        Request = request;
        CultureInfo culture = CultureInfo.GetCultureInfo(LocalizationManager.Instance.CultureName);
        ReceivedAtText = LocalDateTimeFormatter.Format(request.CreatedAtUtc, culture);
        DateText = string.Format(culture,
            LocalizationManager.Instance["FriendRequests_DateFormat"], ReceivedAtText);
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

    public PendingFriendRequest Request { get; }
    public string ReceivedAtText { get; }
    public string DateText { get; }
}
