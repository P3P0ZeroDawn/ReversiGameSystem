using System;
using System.IO;
using Microsoft.Extensions.Logging;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Domain.Accounts;

namespace ReversiGameSystem.Server.Application.Players;

public sealed class PlayerProfileApplicationService
{
    private readonly object _imageReplacementLock = new object();
    private readonly SessionStore _sessions;
    private readonly IPlayerProfileRepository _profiles;
    private readonly IPlayerImageRepository _images;
    private readonly ILogger<PlayerProfileApplicationService> _logger;

    public PlayerProfileApplicationService(
        SessionStore sessions,
        IPlayerProfileRepository profiles,
        IPlayerImageRepository images,
        ILogger<PlayerProfileApplicationService> logger)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _images = images ?? throw new ArgumentNullException(nameof(images));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public ProfileResult<PlayerProfile> GetProfile(
        string sessionToken,
        long? targetAccountId)
    {
        SessionResult<AuthenticatedSession> sessionResult =
            _sessions.FindAuthenticated(sessionToken);
        if (sessionResult.Status != SessionStatus.Success || sessionResult.Value == null)
        {
            return new ProfileResult<PlayerProfile>(MapSessionStatus(sessionResult.Status));
        }
        if (targetAccountId.HasValue && targetAccountId.Value <= 0)
        {
            return new ProfileResult<PlayerProfile>(ProfileStatus.InvalidAccountId);
        }

        long callerAccountId = sessionResult.Value.AccountId;
        if (!targetAccountId.HasValue || targetAccountId.Value == callerAccountId)
        {
            ProfileResult<PlayerProfile> callerLookup = _profiles.GetProfile(callerAccountId);
            if (callerLookup.Value == null)
            {
                return new ProfileResult<PlayerProfile>(ProfileStatus.InactiveAccount);
            }

            return callerLookup;
        }

        if (!_profiles.IsActive(callerAccountId))
        {
            return new ProfileResult<PlayerProfile>(ProfileStatus.InactiveAccount);
        }

        return _profiles.GetProfile(targetAccountId.Value);
    }

    public GetProfileImageResult GetImage(
        string sessionToken,
        long? targetAccountId)
    {
        SessionResult<AuthenticatedSession> sessionResult =
            _sessions.FindAuthenticated(sessionToken);
        if (sessionResult.Status != SessionStatus.Success || sessionResult.Value == null)
        {
            return new GetProfileImageResult(MapSessionStatus(sessionResult.Status));
        }
        if (targetAccountId.HasValue && targetAccountId.Value <= 0)
        {
            return new GetProfileImageResult(ProfileStatus.InvalidAccountId);
        }

        long callerAccountId = sessionResult.Value.AccountId;
        lock (_imageReplacementLock)
        {
            ProfileResult<string> referenceResult = ResolveProfileImageReference(
                callerAccountId,
                targetAccountId);
            if (referenceResult.Value == null)
            {
                return new GetProfileImageResult(referenceResult.Status);
            }

            if (string.IsNullOrWhiteSpace(referenceResult.Value))
            {
                return new GetProfileImageResult();
            }

            try
            {
                ProfileImageData image = _images.ReadImage(referenceResult.Value);
                return new GetProfileImageResult(image);
            }
            catch (IOException error)
            {
                FailureContext.SetDiagnosticValueIfWritable(error,
                    FailureContext.AffectedAccountIdKey, targetAccountId ?? callerAccountId);
                throw;
            }
            catch (UnauthorizedAccessException error)
            {
                FailureContext.SetDiagnosticValueIfWritable(error,
                    FailureContext.AffectedAccountIdKey, targetAccountId ?? callerAccountId);
                throw;
            }
        }
    }

    public ProfileStatus ChangeUsername(
        string sessionToken,
        string username)
    {
        SessionResult<AuthenticatedSession> sessionResult =
            _sessions.FindAuthenticated(sessionToken);
        if (sessionResult.Status != SessionStatus.Success || sessionResult.Value == null)
        {
            return MapSessionStatus(sessionResult.Status);
        }

        long accountId = sessionResult.Value.AccountId;
        string normalized = username == null ? string.Empty : username.Trim();
        if (UsernamePolicy.Validate(normalized) != UsernameValidationStatus.Success)
        {
            return ProfileStatus.InvalidUsername;
        }

        ProfileStatus status = _profiles.ChangeUsername(accountId, normalized);
        if (status == ProfileStatus.Success)
        {
            _logger.LogInformation(
                "Username changed for account {AccountId} to {Username}.",
                accountId,
                LogSanitizer.SanitizeText(normalized));
        }
        else
        {
            _logger.LogWarning(
                "Username change rejected for account {AccountId}: {Reason}.",
                accountId,
                status);
        }

        return status;
    }
    public ProfileStatus UpdateImage(
        string sessionToken,
        ProfileImageData? image)
    {
        SessionResult<AuthenticatedSession> sessionResult =
            _sessions.FindAuthenticated(sessionToken);
        if (sessionResult.Status != SessionStatus.Success || sessionResult.Value == null)
        {
            return MapSessionStatus(sessionResult.Status);
        }

        long accountId = sessionResult.Value.AccountId;
        if (image == null)
        {
            return ProfileStatus.InvalidImage;
        }

        lock (_imageReplacementLock)
        {
            ProfileResult<string> current = _profiles.GetProfileImageReference(accountId);
            if (current.Status != ProfileStatus.Success)
            {
                return ProfileStatus.InactiveAccount;
            }
            string previousReference = current.Value
                ?? throw new InvalidOperationException(
                    "The current image reference is unavailable.");
            ProfileResult<string> saved = _images.SaveImage(image, PlayerImageKind.Profile);
            if (saved.Status != ProfileStatus.Success)
            {
                return saved.Status;
            }
            string newReference = saved.Value
                ?? throw new InvalidOperationException(
                    "The stored image reference is unavailable.");
            return AssociateProfileImage(accountId, newReference, previousReference);
        }
    }

    private ProfileStatus AssociateProfileImage(
        long accountId,
        string imageReference,
        string previousReference)
    {
        ProfileStatus updateStatus;
        try
        {
            updateStatus = _profiles.SetProfileImage(accountId, imageReference);
        }
        catch (Exception failure)
        {
            DeleteImageOnFailure(imageReference, failure);
            throw;
        }

        if (updateStatus != ProfileStatus.Success)
        {
            _images.DeleteImage(imageReference);
        }
        else if (!string.IsNullOrWhiteSpace(previousReference)
            && previousReference != imageReference)
        {
            _images.DeleteImage(previousReference);
        }

        return updateStatus;
    }

    private void DeleteImageOnFailure(string imageReference, Exception originalFailure)
    {
        try
        {
            _images.DeleteImage(imageReference);
        }
        catch (Exception cleanupFailure)
        {
            throw new AggregateException(
                "The profile image cleanup failed after an operation failure.",
                originalFailure,
                cleanupFailure);
        }
    }

    private ProfileResult<string> ResolveProfileImageReference(
        long callerAccountId,
        long? targetAccountId)
    {
        if (!targetAccountId.HasValue || targetAccountId.Value == callerAccountId)
        {
            ProfileResult<string> callerReference =
                _profiles.GetProfileImageReference(callerAccountId);
            if (callerReference.Value == null)
            {
                return new ProfileResult<string>(ProfileStatus.InactiveAccount);
            }

            return callerReference;
        }

        if (!_profiles.IsActive(callerAccountId))
        {
            return new ProfileResult<string>(ProfileStatus.InactiveAccount);
        }

        return _profiles.GetProfileImageReference(targetAccountId.Value);
    }

    private static ProfileStatus MapSessionStatus(SessionStatus status)
    {
        ProfileStatus mapped;
        switch (status)
        {
            case SessionStatus.MissingSessionToken:
                mapped = ProfileStatus.MissingSessionToken;
                break;
            case SessionStatus.InvalidSession:
                mapped = ProfileStatus.InvalidSession;
                break;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(status),
                    "Unsupported session status.");
        }

        return mapped;
    }
}
