namespace ReversiGameSystem.Game;

internal static class TurnTimePolicy
{
    internal const int DefaultSeconds = 40;
    internal const int MinimumSeconds = 10;
    internal const int MaximumSeconds = 120;

    internal static bool IsValid(int seconds)
    {
        return seconds >= MinimumSeconds && seconds <= MaximumSeconds;
    }
}
