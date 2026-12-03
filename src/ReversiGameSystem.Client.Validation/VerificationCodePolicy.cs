using System.Linq;

namespace ReversiGameSystem.Validation;

public static class VerificationCodePolicy
{
    public const int Length = 6;

    public static bool IsAllowedCharacter(char character)
    {
        return character >= '0' && character <= '9';
    }

    public static bool IsValid(string? code)
    {
        if (code == null || code.Length != Length)
        {
            return false;
        }
        return code.All(IsAllowedCharacter);
    }
}
