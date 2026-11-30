using System.Linq;

namespace ReversiGameSystem.Game;

internal static class MatchCodePolicy
{
    internal const int Length = 6;
    internal const string AllowedCharacters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    internal static string Normalize(string? text)
    {
        return (text ?? string.Empty).Trim().ToUpperInvariant();
    }

    internal static bool IsValid(string code)
    {
        return code.Length == Length
            && code.All(character => AllowedCharacters.IndexOf(character) >= 0);
    }
}
