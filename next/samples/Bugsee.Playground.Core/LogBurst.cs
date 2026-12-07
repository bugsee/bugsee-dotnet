namespace Bugsee.Playground.Core;

/// <summary>The "burst of 500 lines" action: ordered, gap-free, uniquely numbered lines.</summary>
public static class LogBurst
{
    public const int DefaultCount = 500;

    public static string Line(int index) => $"pg-burst-{index}";

    public static IEnumerable<string> Lines(int count = DefaultCount) => Enumerable.Range(0, count).Select(Line);
}
