namespace Bugsee.Playground.Core;

public enum KnownIssuePlatform
{
    Any,
    Ios,
    Android,
}

public sealed record KnownIssue(string Id, string Title, string Url, KnownIssuePlatform Platform);

/// <summary>Native SDK issues that make a Playground action misbehave. One file, updated with every SDK pin bump; an entry goes when a fixed SDK is pinned.</summary>
public static class KnownIssues
{
    public static IReadOnlyList<KnownIssue> All { get; } = Array.Empty<KnownIssue>();

    public static bool TryGet(string id, out KnownIssue? issue) => throw new NotImplementedException();

    public static KnownIssue Get(string id) => throw new NotImplementedException();

    public static IReadOnlyList<KnownIssue> ForPlatform(PlaygroundPlatform platform) => throw new NotImplementedException();
}
