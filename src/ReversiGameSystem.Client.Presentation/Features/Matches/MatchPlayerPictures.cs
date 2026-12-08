using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using ReversiGameSystem.Game;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Profiles;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Features.Matches;

internal sealed class MatchPlayerPictures
{
    private const int BlackSeatNumber = 1;
    private const int WhiteSeatNumber = 2;
    private readonly MatchParticipant[] _participants;
    private bool _active = true;

    internal MatchPlayerPictures(MatchParticipant[] participants)
    {
        _participants = participants;
        foreach (MatchParticipant participant in participants)
        {
            if (participant.IsSystem)
            {
                SystemPlayerColor = participant.SeatNumber == BlackSeatNumber
                    ? DiscColor.Black : DiscColor.White;
            }
        }
    }

    internal BitmapSource? BlackPlayerPicture { get; private set; }
    internal BitmapSource? WhitePlayerPicture { get; private set; }
    internal DiscColor SystemPlayerColor { get; } = DiscColor.Empty;

    internal async Task<ProfileStatus> LoadPlayerPictures(
        PlayerProfileClient profiles, ClientSession session)
    {
        if (!IsPictureSessionCurrent(session, session.SessionToken))
        {
            return ProfileStatus.InvalidSession;
        }
        if (session.IsGuest || !UserPreferencesState.UseProfilePicturesOnPieces)
        {
            return ProfileStatus.Success;
        }
        foreach (MatchParticipant participant in _participants)
        {
            if (participant.IsSystem || !participant.AccountId.HasValue)
            {
                continue;
            }
            ProfileStatus status = await LoadParticipantPicture(participant, profiles, session);
            if (status != ProfileStatus.Success)
            {
                return status;
            }
        }
        return ProfileStatus.Success;
    }

    private async Task<ProfileStatus> LoadParticipantPicture(MatchParticipant participant,
        PlayerProfileClient profiles, ClientSession session)
    {
        string? sessionToken = session.SessionToken;
        BitmapSource? picture = participant.AccountId == session.AccountId
            ? session.ProfilePicture : null;
        if (picture == null)
        {
            ProfileStatus status = await profiles.LoadProfile(participant.AccountId);
            if (!IsPictureSessionCurrent(session, sessionToken))
            {
                return ProfileStatus.InvalidSession;
            }
            if (status != ProfileStatus.Success)
            {
                return status;
            }
            PlayerProfile player = profiles.ReadProfile(participant.AccountId);
            if (!player.Account.HasProfileImage)
            {
                return ProfileStatus.Success;
            }
            status = await profiles.LoadProfileImage(participant.AccountId);
            if (!IsPictureSessionCurrent(session, sessionToken))
            {
                return ProfileStatus.InvalidSession;
            }
            if (status != ProfileStatus.Success)
            {
                return status;
            }
            PlayerImageContent confirmedImage = profiles.ReadProfileImage(participant.AccountId);
            picture = PlayerImageService.CreatePreview(confirmedImage);
        }
        AssignParticipantPicture(participant, picture, session);
        return ProfileStatus.Success;
    }

    private void AssignParticipantPicture(MatchParticipant participant,
        BitmapSource? picture, ClientSession session)
    {
        switch (participant.SeatNumber)
        {
            case BlackSeatNumber:
                BlackPlayerPicture = picture;
                break;
            case WhiteSeatNumber:
                WhitePlayerPicture = picture;
                break;
        }
        if (participant.AccountId == session.AccountId && picture != null)
        {
            session.UpdateProfilePicture(picture);
        }
    }

    private bool IsPictureSessionCurrent(ClientSession session, string? sessionToken)
    {
        return _active && !string.IsNullOrWhiteSpace(sessionToken)
            && session.SessionToken == sessionToken;
    }

    internal void StopLoadingPlayerPictures()
    {
        _active = false;
        BlackPlayerPicture = null;
        WhitePlayerPicture = null;
    }
}
