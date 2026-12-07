namespace Bugsee.Playground.Core;

/// <summary>Warns when the run-time token differs from the one the build uploaded symbols for. Only 8-character prefixes are shown.</summary>
public static class TokenMismatch
{
    private const int PrefixLength = 8;
    private const string PlaceholderPrefix = "00000000";

    public static string Prefix(string? token)
    {
        var t = (token ?? string.Empty).Trim().ToLowerInvariant();
        return t.Length <= PrefixLength ? t : t.Substring(0, PrefixLength);
    }

    /// <summary>The warning text, or null when there is nothing to compare, the build had only the all-zero placeholder, or the prefixes match.</summary>
    public static string? Warning(string? buildTimePrefix, string? runtimeToken)
    {
        var built = Prefix(buildTimePrefix);
        var runtime = Prefix(runtimeToken);
        if (built.Length == 0 || runtime.Length == 0 || built == PlaceholderPrefix || built == runtime)
        {
            return null;
        }
        return $"Symbols were uploaded for app {built}…. You're launching with {runtime}…, so crashes won't be symbolicated.";
    }
}
