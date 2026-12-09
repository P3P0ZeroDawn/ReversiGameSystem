using System.Linq;

namespace ReversiGameSystem.Validation;

public static class UsernamePolicy
{
    public const int MinimumLength = 3;
    public const int MaximumLength = 32;

    public static UsernameValidationError Validate(string username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return UsernameValidationError.Missing;
        }

        if (username.Length < MinimumLength || username.Length > MaximumLength)
        {
            return UsernameValidationError.InvalidLength;
        }

        if (!char.IsLetterOrDigit(username[0]))
        {
            return UsernameValidationError.InvalidCharacters;
        }

        bool hasInvalidCharacters = username.Any(
            character => !char.IsLetterOrDigit(character) && character != '_');
        return hasInvalidCharacters
            ? UsernameValidationError.InvalidCharacters : UsernameValidationError.None;
    }
}

public enum UsernameValidationError
{
    None,
    Missing,
    InvalidLength,
    InvalidCharacters,
    Unchanged
}
