namespace Bugsee.Playground.Core;

/// <summary>Warns when the run-time token differs from the one the build uploaded symbols for. Only 8-character prefixes are shown.</summary>
public static class TokenMismatch
{
    public static string Prefix(string? token) => throw new NotImplementedException();

    public static string? Warning(string? buildTimePrefix, string? runtimeToken) => throw new NotImplementedException();
}
