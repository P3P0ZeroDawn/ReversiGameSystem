using System;
using System.Threading.Tasks;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Validation;
using ReversiGameSystem.Verification;

namespace ReversiGameSystem.Features.Authentication;

internal sealed class SessionViewModel
{
    private const string SavedLanguageUnavailableMessage =
        "The saved language could not be applied.";
    private readonly ISessionClient _sessions;
    private readonly ClientSession _session;
    private bool _active = true;
    private int _viewVersion;

    internal SessionViewModel(ISessionClient sessions, ClientSession session)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _session = session ?? throw new ArgumentNullException(nameof(session));
    }

    internal bool IsSubmitting { get; private set; }

    internal IssuedVerificationCode? IssuedCode { get; private set; }

    internal void StartSessionOperations()
    {
        _active = true;
        _viewVersion++;
    }

    internal void StopSessionOperations()
    {
        _active = false;
        IssuedCode = null;
        _viewVersion++;
        if (IsSubmitting)
        {
            _sessions.DiscardSession();
        }
    }

    internal async Task<SessionStatus> RequestLoginCode(string loginIdentifier, string password)
    {
        SessionStatus availability = EvaluateSessionOperation();
        if (availability != SessionStatus.Success)
        {
            return availability;
        }
        if (string.IsNullOrWhiteSpace(loginIdentifier) || string.IsNullOrWhiteSpace(password))
        {
            return SessionStatus.MissingCredentials;
        }
        string identifier = loginIdentifier.Trim();
        if (UsernamePolicy.Validate(identifier) != UsernameValidationError.None
            && EmailPolicy.Validate(identifier) != EmailValidationError.None)
        {
            return SessionStatus.InvalidCredentials;
        }
        int version = _viewVersion;
        string? previousToken = _session.SessionToken;
        IssuedCode = null;
        IsSubmitting = true;
        try
        {
            SessionStatus status = await _sessions.RequestLoginCode(identifier, password);
            if (status == SessionStatus.Success
                && IsSessionOperationCurrent(version, previousToken))
            {
                IssuedCode = _sessions.ReadIssuedCode();
            }
            return IsSessionOperationCurrent(version, previousToken)
                ? status : SessionStatus.InvalidSession;
        }
        finally
        {
            IsSubmitting = false;
        }
    }

    internal async Task<SessionStatus> CompleteLogin(
        string loginIdentifier, string verificationCode)
    {
        SessionStatus availability = EvaluateSessionOperation();
        if (availability != SessionStatus.Success)
        {
            return availability;
        }
        string code = verificationCode.Trim();
        if (!VerificationCodePolicy.IsValid(code))
        {
            return SessionStatus.InvalidVerificationCode;
        }
        int version = _viewVersion;
        string? previousToken = _session.SessionToken;
        IsSubmitting = true;
        try
        {
            SessionStatus status = await _sessions.CompleteLogin(loginIdentifier.Trim(), code);
            if (!IsSessionOperationCurrent(version, previousToken))
            {
                return SessionStatus.InvalidSession;
            }
            if (status == SessionStatus.Success)
            {
                AuthenticatedAccountSession confirmed = _sessions.ReadAuthenticatedSession();
                LanguageChangeResult language = LocalizationManager.Instance.TrySetCulture(
                    confirmed.PreferredLocaleCode);
                if (language != LanguageChangeResult.Success)
                {
                    throw new InvalidOperationException(SavedLanguageUnavailableMessage);
                }
                _session.StartAuthenticated(confirmed);
            }
            return status;
        }
        finally
        {
            IsSubmitting = false;
        }
    }

    internal async Task<SessionStatus> OpenGuestSession(string displayName)
    {
        SessionStatus availability = EvaluateSessionOperation();
        if (availability != SessionStatus.Success)
        {
            return availability;
        }
        string normalizedName = GuestUsernamePolicy.Normalize(displayName);
        if (GuestUsernamePolicy.Validate(normalizedName) != UsernameValidationError.None)
        {
            return SessionStatus.InvalidGuestName;
        }
        int version = _viewVersion;
        string? previousToken = _session.SessionToken;
        IsSubmitting = true;
        try
        {
            SessionStatus status = await _sessions.OpenGuestSession(normalizedName);
            if (!IsSessionOperationCurrent(version, previousToken))
            {
                return SessionStatus.InvalidSession;
            }
            if (status == SessionStatus.Success)
            {
                _session.StartGuest(_sessions.ReadGuestSession());
            }
            return status;
        }
        finally
        {
            IsSubmitting = false;
        }
    }

    internal async Task<SessionStatus> CloseCurrentSession()
    {
        SessionStatus availability = EvaluateSessionOperation();
        if (availability != SessionStatus.Success)
        {
            return availability;
        }
        int version = _viewVersion;
        string? sessionToken = _session.SessionToken;
        IsSubmitting = true;
        try
        {
            SessionStatus status = SessionStatus.Success;
            if (sessionToken != null && !string.IsNullOrWhiteSpace(sessionToken))
            {
                status = await _sessions.CloseSession(sessionToken);
            }
            if (!IsSessionOperationCurrent(version, sessionToken))
            {
                return SessionStatus.InvalidSession;
            }
            if (status != SessionStatus.ServiceUnavailable)
            {
                _sessions.DiscardSession();
                _session.Clear();
            }
            return status;
        }
        finally
        {
            IsSubmitting = false;
        }
    }

    private SessionStatus EvaluateSessionOperation()
    {
        SessionStatus status = SessionStatus.Success;
        if (!_active)
        {
            status = SessionStatus.InvalidSession;
        }
        else if (IsSubmitting)
        {
            status = SessionStatus.SubmissionInProgress;
        }
        return status;
    }

    private bool IsSessionOperationCurrent(int version, string? sessionToken)
    {
        return _active && version == _viewVersion && _session.SessionToken == sessionToken;
    }
}
