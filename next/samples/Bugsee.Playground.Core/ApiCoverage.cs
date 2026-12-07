namespace Bugsee.Playground.Core;

/// <summary>The Playground screens. Every public API member of the Bugsee facade is reachable from one of them.</summary>
public enum PlaygroundScreen
{
    Setup,
    Home,
    Capture,
    Privacy,
    Errors,
    Reports,
    Data,
    Perf,
    Shop,
}

/// <summary>
/// One row of the coverage table. <see cref="Api"/> is <c>Type</c>, <c>Type.Member</c> or <c>Type.*</c> (every member of the type,
/// used for data carriers such as appearance colors and enums' owners); <see cref="ActionId"/> names the action or control that exercises it.
/// </summary>
public sealed record ApiCoverageEntry(string Api, PlaygroundScreen Screen, string ActionId);

public static class ApiCoverage
{
    public static IReadOnlyList<ApiCoverageEntry> Entries { get; } = Array.Empty<ApiCoverageEntry>();
}
